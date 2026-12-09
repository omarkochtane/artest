# Details: high-res mesh, per-vertex skin fields, procedural skin + nail materials, nails geometry.
import bpy, bmesh, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

# expects build_hand namespace symbols injected: FING, FNAMES, finger_frame, joints, CMC, DIR_M, DIR_P, DIR_D,
# L_M, L_P, L_D, MCP_T, IP_T, TIP_T, N_NAIL, S, get_coll

def make_hi(level=3):
    lo = bpy.data.objects["Hand"]
    old = bpy.data.objects.get("HandHi")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    lo.modifiers["Subsurf"].levels = level
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(lo.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.name = "HandHiMesh"
    lo.modifiers["Subsurf"].levels = 2
    hi = bpy.data.objects.new("HandHi", me)
    get_coll("HandModel").objects.link(hi)
    lo.hide_render = True
    lo.hide_set(True)
    return hi

def _smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)

def _poly_sd(P, pts):
    """signed distance (N,) and arc param (N,) of 2D points P to polyline pts, plus total length."""
    pts = np.asarray(pts, dtype=np.float64)
    best = np.full(len(P), 1e9); sgn = np.ones(len(P)); tpar = np.zeros(len(P))
    acc = 0.0
    for a, b in zip(pts[:-1], pts[1:]):
        ab = b - a; L = np.linalg.norm(ab)
        t = np.clip(((P - a) @ ab) / (L * L), 0, 1)
        q = a + t[:, None] * ab
        dvec = P - q
        dist = np.linalg.norm(dvec, axis=1)
        cross = ab[0] * (P[:, 1] - a[1]) - ab[1] * (P[:, 0] - a[0])
        m = dist < best
        best[m] = dist[m]; sgn[m] = np.where(cross[m] >= 0, 1.0, -1.0); tpar[m] = acc + t[m] * L
        acc += L
    return best * sgn, tpar, acc

def _poly_sd_ext(P, pts):
    """signed distance to polyline whose end segments are extended to infinity (continuous sign), arc param, length."""
    pts = np.asarray(pts, dtype=np.float64)
    nseg = len(pts) - 1
    best = np.full(len(P), 1e9); sgn = np.ones(len(P)); tpar = np.zeros(len(P))
    acc = 0.0
    for si, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
        ab = b - a; L = np.linalg.norm(ab)
        t = ((P - a) @ ab) / (L * L)
        lo = -1e9 if si == 0 else 0.0
        hi = 1e9 if si == nseg - 1 else 1.0
        t = np.clip(t, lo, hi)
        q = a + t[:, None] * ab
        dist = np.linalg.norm(P - q, axis=1)
        cross = ab[0] * (P[:, 1] - a[1]) - ab[1] * (P[:, 0] - a[0])
        m = dist < best
        best[m] = dist[m]; sgn[m] = np.where(cross[m] >= 0, 1.0, -1.0); tpar[m] = acc + t[m] * L
        acc += L
    return best * sgn, tpar, acc

def compute_fields(ob):
    me = ob.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32); me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3).astype(np.float64) / (S * 0.01)      # back to cm (pre-scale)
    nr = np.empty(n * 3, dtype=np.float32); me.vertices.foreach_get("normal", nr)
    nr = nr.reshape(-1, 3).astype(np.float64)

    J = joints()
    digits = []
    for k, nm in enumerate(FNAMES):
        B, d, l, u = finger_frame(k)
        L1, L2, L3 = FING[k][3]
        pts = [B, B + d * L1, B + d * (L1 + L2), B + d * (L1 + L2 + L3)]
        digits.append(dict(name=nm, pts=[np.array(p) for p in pts], u=[np.array(u)] * 3, l=[np.array(l)] * 3,
                           creases=[1.95, L1 - 0.06, L1 + 0.12, L1 + L2 - 0.02],
                           knuckles=[L1, L1 + L2], tip=L1 + L2 + L3,
                           nail=(L1 + L2 + 0.36 * L3, L1 + L2 + L3 - 0.12), wstart=(0.5, 1.6)))
    tu0 = Vector((0, 1, 0)).slerp(N_NAIL, 0.4)
    tus, tls = [], []
    for dvec, uu in ((DIR_M, tu0), (DIR_P, N_NAIL), (DIR_D, N_NAIL)):
        uo = (uu - dvec * uu.dot(dvec)).normalized()
        tus.append(np.array(uo)); tls.append(np.array(dvec.cross(uo).normalized()))
    digits.append(dict(name="thumb", pts=[np.array(CMC), np.array(MCP_T), np.array(IP_T), np.array(TIP_T)],
                       u=tus, l=tls, creases=[L_M + 0.05, L_M + L_P - 0.02], knuckles=[L_M, L_M + L_P],
                       tip=L_M + L_P + L_D, nail=(L_M + L_P + 0.36 * L_D, L_M + L_P + L_D - 0.10),
                       wstart=(L_M - 1.6, L_M - 0.4)))

    best_r = np.full(n, 1e9)
    F = {k: np.zeros(n) for k in ("s", "cosd", "phi", "rad", "w", "id")}
    F["id"][:] = -1
    for di, dg in enumerate(digits):
        pts = dg["pts"]
        cum = 0.0
        r_d = np.full(n, 1e9); s_d = np.zeros(n); cos_d = np.zeros(n); phi_d = np.zeros(n)
        for si, (a, b) in enumerate(zip(pts[:-1], pts[1:])):
            ab = b - a; L = np.linalg.norm(ab)
            t = ((co - a) @ ab) / (L * L)
            t = np.clip(t, -0.6 if si == 0 else 0.0, 1.0 if si < 2 else 1.15)
            q = a + t[:, None] * ab
            rv = co - q
            dist = np.linalg.norm(rv, axis=1)
            m = dist < r_d
            rn = rv / np.maximum(dist[:, None], 1e-6)
            cu = rn @ dg["u"][si]; cl = rn @ dg["l"][si]
            r_d[m] = dist[m]; s_d[m] = cum + t[m] * L; cos_d[m] = cu[m]; phi_d[m] = np.arctan2(cl[m], cu[m])
            cum += L
        w_d = _smooth(dg["wstart"][0], dg["wstart"][1], s_d)
        m = r_d < best_r
        best_r[m] = r_d[m]
        F["s"][m] = s_d[m]; F["cosd"][m] = cos_d[m]; F["phi"][m] = phi_d[m]; F["rad"][m] = r_d[m]
        F["w"][m] = w_d[m]; F["id"][m] = di

    # dorsal/palmar
    w = F["w"] * (best_r < 2.2)
    dors = np.clip(nr[:, 1] * 1.3, -1, 1)   # continuous dorsal(+1)/palmar(-1) from normals

    C = [np.full(n, -99.0) for _ in range(4)]
    K = [np.full(n, -99.0) for _ in range(2)]
    tipd = np.full(n, 99.0); nail = np.full(n, 99.0)
    s = F["s"]
    for di, dg in enumerate(digits):
        m = (F["id"] == di)
        if not m.any():
            continue
        mm = m & (w > 0.15)
        for ci, cpos in enumerate(dg["creases"]):
            C[ci][m] = (s - cpos)[m]
        for ki, kpos in enumerate(dg["knuckles"]):
            K[ki][m] = (s - kpos)[m]
        tipd[mm] = (dg["tip"] - s)[mm]
        s0, s1 = dg["nail"]
        th = 0.95
        a = F["phi"] / th
        sp = s0 + (s1 - s0) * 0.14 * (1 - np.sqrt(np.clip(1 - a * a, 0, 1)))
        sd_side = (np.abs(a) - 1) * th * F["rad"]
        sd_prox = sp - s
        sd = np.maximum(sd_side, sd_prox)
        mn = m & (s > s0 - 1.2) & (s < dg["tip"] + 0.3) & (np.abs(F["phi"]) < 2.2)
        nail[mn] = sd[mn]

    kmcp = np.full(n, 99.0)
    for k in range(4):
        kp = np.array((FING[k][0], 1.42, FING[k][1] + 0.1))
        dk = np.linalg.norm(co - kp, axis=1)
        kmcp = np.minimum(kmcp, dk)
    P2 = co[:, [0, 2]]
    palmar = dors < -0.25
    dorsal = dors > 0.25
    def line2(pts, fade=0.9):
        d, t, L = _poly_sd_ext(P2, pts)
        f = _smooth(0, fade, t) * _smooth(0, fade, L - t)
        return d, f
    pl1, f1 = line2([(-4.2, 6.7), (-2.6, 7.1), (-0.9, 7.6), (0.5, 8.2), (1.7, 8.9)])
    pl2, f2 = line2([(4.1, 7.0), (2.7, 6.5), (1.0, 6.0), (-0.8, 5.5), (-2.5, 5.1)])
    pl3, f3 = line2([(4.0, 6.9), (3.0, 6.0), (2.1, 4.8), (1.5, 3.4), (1.1, 2.0), (0.9, 0.7)])
    plw, fw = line2([(-2.6, 0.25), (2.9, 0.40)], fade=1.6)
    back = dorsal & (w < 0.5)
    zc = co[:, 2]
    tend = np.full(n, 99.0)
    for k in range(4):
        xk, zk = FING[k][0], FING[k][1]
        d, t, L = _poly_sd(P2, [(xk, zk - 0.6), (xk * 0.62 + 0.2, 4.5), (0.3 + xk * 0.33, 0.6)])
        tend = np.minimum(tend, np.abs(d))
    vein = np.full(n, 99.0)
    for pts in ([(2.2, 7.8), (2.6, 6.0), (2.3, 4.0), (1.5, 2.0), (1.0, 0.0), (0.8, -3.0), (0.9, -7.5)],
                [(-1.9, 7.6), (-1.6, 5.8), (-1.0, 4.2), (-0.2, 2.6), (0.6, 1.2), (1.0, 0.0), (0.9, -1.0)],
                [(-3.0, 6.6), (-3.0, 4.5), (-2.6, 2.0), (-2.2, 0.0), (-1.9, -3.5), (-1.8, -7.5)]):
        d, t, L = _poly_sd(P2, pts)
        vein = np.minimum(vein, np.abs(d))

    packs = {
        "fA": (C[0], C[1], C[2]),
        "fB": (C[3], K[0], K[1]),
        "fC": (pl1, pl2, pl3),
        "fD": (plw, tend, vein),
        "fE": (dors, tipd, nail),
        "fF": (kmcp, best_r, fw),
        "fG": (f1, f2, f3),
    }
    for name in list(me.attributes.keys()):
        if name in ("dors", "cr", "kn", "tipd", "nail", "pl1", "pl2", "pl3", "plw", "tend", "vein", "digw", "kmcp",
                    "c0", "c1", "c2", "c3", "k1", "k2") or name in packs:
            me.attributes.remove(me.attributes[name])
    for name, (a, b, c) in packs.items():
        at = me.attributes.new(name, 'FLOAT_VECTOR', 'POINT')
        at.data.foreach_set("vector", np.stack([a, b, c], axis=1).astype(np.float32).ravel())
    return {"verts": n, "digit_counts": [int((F["id"] == i).sum()) for i in range(5)]}

# ---------------- node helpers ----------------
class G:
    def __init__(self, nt):
        self.nt = nt
    def node(self, typ, **kw):
        n = self.nt.nodes.new(typ)
        for k, v in kw.items():
            setattr(n, k, v)
        return n
    def inp(self, node, key, v):
        sock = node.inputs[key]
        if isinstance(v, (int, float)):
            sock.default_value = v
        elif isinstance(v, tuple):
            sock.default_value = v
        else:
            self.nt.links.new(v, sock)
    def m(self, op, a, b=0.0, clamp=False):
        n = self.node('ShaderNodeMath'); n.operation = op; n.use_clamp = clamp
        self.inp(n, 0, a); self.inp(n, 1, b)
        return n.outputs[0]
    def add(self, *xs):
        r = xs[0]
        for x in xs[1:]:
            r = self.m('ADD', r, x)
        return r
    def mul(self, a, b): return self.m('MULTIPLY', a, b)
    def sub(self, a, b): return self.m('SUBTRACT', a, b)
    def gauss(self, x, w):
        t = self.m('DIVIDE', x, w); t = self.mul(t, t); t = self.mul(t, -1.0)
        return self.m('EXPONENT', t)
    def smooth(self, e0, e1, x):
        n = self.node('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'; n.clamp = True
        self.inp(n, 'Value', x); n.inputs['From Min'].default_value = e0; n.inputs['From Max'].default_value = e1
        n.inputs['To Min'].default_value = 0.0; n.inputs['To Max'].default_value = 1.0
        return n.outputs['Result']
    def attr(self, name):
        a = self.node('ShaderNodeAttribute'); a.attribute_name = name; a.attribute_type = 'GEOMETRY'
        return a.outputs['Fac']
    def vattr(self, name):
        if not hasattr(self, "_va"):
            self._va = {}
        if name not in self._va:
            a = self.node('ShaderNodeAttribute'); a.attribute_name = name; a.attribute_type = 'GEOMETRY'
            sp = self.node('ShaderNodeSeparateXYZ'); self.nt.links.new(a.outputs['Vector'], sp.inputs[0])
            self._va[name] = sp
        return self._va[name]
    def noise(self, vec, scale, detail=2.0, rough=0.5, dist=0.0):
        n = self.node('ShaderNodeTexNoise')
        self.inp(n, 'Vector', vec); n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough
        n.inputs['Distortion'].default_value = dist
        return n.outputs['Fac']
    def voronoi(self, vec, scale, rnd=1.0):
        n = self.node('ShaderNodeTexVoronoi'); self.inp(n, 'Vector', vec)
        n.inputs['Scale'].default_value = scale; n.inputs['Randomness'].default_value = rnd
        return n.outputs['Distance']
    def wave(self, vec, scale, direction='X', dist=0.0, detail=0.0):
        n = self.node('ShaderNodeTexWave'); n.wave_type = 'BANDS'; n.bands_direction = direction
        self.inp(n, 'Vector', vec); n.inputs['Scale'].default_value = scale
        n.inputs['Distortion'].default_value = dist; n.inputs['Detail'].default_value = detail
        return n.outputs['Fac']
    def mix(self, fac, a, b):
        n = self.node('ShaderNodeMix'); n.data_type = 'RGBA'; n.clamp_factor = True
        self.inp(n, 0, fac)
        cs = [s for s in n.inputs if s.type == 'RGBA']
        for sock, v in ((cs[0], a), (cs[1], b)):
            if isinstance(v, tuple):
                sock.default_value = v
            else:
                self.nt.links.new(v, sock)
        return [s for s in n.outputs if s.type == 'RGBA'][0]
    def cmul(self, col, f):
        n = self.node('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = 'MULTIPLY'; n.clamp_factor = True
        n.inputs[0].default_value = 1.0
        cs = [s for s in n.inputs if s.type == 'RGBA']
        self.nt.links.new(col, cs[0])
        comb = self.node('ShaderNodeCombineColor')
        for i in range(3):
            self.inp(comb, i, f)
        self.nt.links.new(comb.outputs[0], cs[1])
        return [s for s in n.outputs if s.type == 'RGBA'][0]

def set_in(bsdf, name, v):
    try:
        bsdf.inputs[name].default_value = v
    except Exception:
        pass

def skin_material():
    m = bpy.data.materials.get("Skin") or bpy.data.materials.new("Skin")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    g = G(nt)
    out = g.node('ShaderNodeOutputMaterial')
    bsdf = g.node('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    obj = g.node('ShaderNodeTexCoord').outputs['Object']
    PACK = {"c0": ("fA", 0), "c1": ("fA", 1), "c2": ("fA", 2), "c3": ("fB", 0), "k1": ("fB", 1), "k2": ("fB", 2),
            "pl1": ("fC", 0), "pl2": ("fC", 1), "pl3": ("fC", 2), "plw": ("fD", 0), "tend": ("fD", 1), "vein": ("fD", 2),
            "dors": ("fE", 0), "tipd": ("fE", 1), "nail": ("fE", 2), "kmcp": ("fF", 0), "rad": ("fF", 1),
            "fw": ("fF", 2), "f1": ("fG", 0), "f2": ("fG", 1), "f3": ("fG", 2)}
    def A(name):
        pk, ix = PACK[name]
        return g.vattr(pk).outputs[ix]
    dors, tipd, nail = A('dors'), A('tipd'), A('nail')
    c0, c1, c2, c3, k1, k2 = A('c0'), A('c1'), A('c2'), A('c3'), A('k1'), A('k2')
    pl1, pl2, pl3, plw, tend, vein = A('pl1'), A('pl2'), A('pl3'), A('plw'), A('tend'), A('vein')
    palm = g.smooth(0.10, -0.55, dors)
    dorsal = g.smooth(-0.05, 0.55, dors)
    kmcp = A('kmcp')
    n_big = g.noise(obj, 16.0, 4.0, 0.55)
    n_mid = g.noise(obj, 85.0, 3.0, 0.5)
    n_fine = g.noise(obj, 900.0, 2.0, 0.6)
    n_line = g.noise(obj, 140.0, 2.0, 0.5)
    vor = g.voronoi(obj, 2300.0)
    pore = g.sub(1.0, g.smooth(0.0, 0.42, vor))
    jit = g.mul(g.sub(n_line, 0.5), 0.07)
    # joint wrinkles (PIP/DIP dorsal) and MCP knuckle folds
    def wrinkle(kf):
        wv = g.m('SINE', g.mul(g.add(kf, jit), 2 * math.pi / 0.11))
        return g.mul(g.smooth(0.1, 1.0, wv), g.gauss(kf, 0.36))
    rmask = g.smooth(1.7, 1.25, A('rad'))
    wr_h = g.mul(g.mul(g.add(wrinkle(k1), wrinkle(k2)), dorsal), rmask)
    kmd = g.add(kmcp, jit)
    wr2 = g.m('SINE', g.mul(kmd, 2 * math.pi / 0.17))
    wr2_h = g.mul(g.smooth(0.2, 1.0, wr2), g.mul(g.gauss(kmcp, 0.55), dorsal))
    def crease(cf):
        cd = g.add(cf, jit)
        return g.add(g.gauss(cd, 0.038), g.mul(g.gauss(cd, 0.12), 0.28))
    creases = g.add(crease(c0), crease(c1), crease(c2), crease(c3))
    crease_p = g.mul(g.mul(creases, palm), rmask)
    jl = g.mul(g.sub(n_line, 0.5), 0.10)
    def pline(d, f, wd):
        dd = g.add(d, jl)
        return g.mul(g.add(g.gauss(dd, wd), g.mul(g.gauss(dd, wd * 3.0), 0.25)), f)
    wl = g.add(g.gauss(g.add(plw, jl), 0.05), g.mul(g.gauss(g.add(g.sub(plw, 0.85), jl), 0.04), 0.6))
    lines = g.add(pline(pl1, A('f1'), 0.058), pline(pl2, A('f2'), 0.058), pline(pl3, A('f3'), 0.062),
                  g.mul(g.mul(wl, A('fw')), 0.7))
    lines_p = g.mul(lines, palm)
    groove = g.gauss(nail, 0.028)
    sxyz = g.node('ShaderNodeSeparateXYZ'); nt.links.new(obj, sxyz.inputs[0])
    zcm = g.m('DIVIDE', sxyz.outputs['Z'], S * 0.01)
    tfade = g.mul(g.smooth(0.4, 1.8, zcm), g.smooth(8.2, 6.8, zcm))
    vfade = g.smooth(7.3, 5.8, zcm)
    tendon = g.mul(g.mul(g.gauss(tend, 0.50), dorsal), tfade)
    veinm = g.mul(g.mul(g.gauss(g.add(vein, g.mul(g.sub(n_mid, 0.5), 0.12)), 0.34), dorsal), vfade)
    # ---- height (mm) ----
    h = g.add(
        g.mul(pore, -0.016),
        g.mul(g.sub(n_fine, 0.5), 0.014),
        g.mul(wr_h, -0.035),
        g.mul(crease_p, -0.13),
        g.mul(lines_p, -0.085),
        g.mul(groove, -0.10),
        g.mul(tendon, 0.22),
        g.mul(veinm, 0.28),
    )
    bump = g.node('ShaderNodeBump'); bump.inputs['Strength'].default_value = 1.0
    bump.inputs['Distance'].default_value = 0.001
    nt.links.new(h, bump.inputs['Height'])
    nt.links.new(bump.outputs['Normal'], bsdf.inputs['Normal'])
    # ---- base color ----
    col = g.mix(palm, (0.43, 0.232, 0.150, 1), (0.55, 0.300, 0.230, 1))
    col = g.cmul(col, g.add(0.90, g.mul(n_big, 0.20)))
    col = g.mix(g.mul(g.sub(n_mid, 0.42), 0.45), col, (0.46, 0.20, 0.13, 1))
    knm = g.add(g.mul(g.add(g.gauss(k1, 0.5), g.gauss(k2, 0.45)), dorsal), g.mul(g.mul(g.gauss(kmcp, 0.75), 0.8), dorsal))
    col = g.mix(g.mul(knm, 0.40), col, (0.36, 0.165, 0.11, 1))
    col = g.mix(g.mul(g.smooth(1.9, 0.2, tipd), 0.42), col, (0.60, 0.25, 0.19, 1))
    col = g.mix(g.mul(groove, 0.35), col, (0.45, 0.20, 0.15, 1))
    col = g.mix(g.mul(veinm, 0.20), col, (0.30, 0.25, 0.28, 1))
    col = g.cmul(col, g.sub(1.0, g.mul(g.add(crease_p, lines_p), 0.30)))
    col = g.cmul(col, g.sub(1.0, g.mul(pore, 0.06)))
    nt.links.new(col, bsdf.inputs['Base Color'])
    rough = g.add(0.50, g.mul(palm, 0.06), g.mul(g.sub(n_mid, 0.5), 0.12), g.mul(g.add(crease_p, lines_p), 0.12))
    nt.links.new(rough, bsdf.inputs['Roughness'])
    set_in(bsdf, 'Subsurface Weight', 0.22)
    set_in(bsdf, 'Subsurface Radius', (1.0, 0.38, 0.22))
    set_in(bsdf, 'Subsurface Scale', 0.0045)
    set_in(bsdf, 'IOR', 1.4)
    set_in(bsdf, 'Specular IOR Level', 0.42)
    set_in(bsdf, 'Sheen Weight', 0.15)
    set_in(bsdf, 'Sheen Roughness', 0.35)
    return m

def nail_material():
    m = bpy.data.materials.get("Nail") or bpy.data.materials.new("Nail")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    g = G(nt)
    out = g.node('ShaderNodeOutputMaterial'); bsdf = g.node('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    uv = g.node('ShaderNodeUVMap'); uv.uv_map = "UVMap"
    sep = g.node('ShaderNodeSeparateXYZ'); nt.links.new(uv.outputs['UV'], sep.inputs[0])
    v = sep.outputs['Y']; u = sep.outputs['X']
    au = g.mul(g.m('ABSOLUTE', g.sub(u, 0.5)), 2.0)
    lun_edge = g.add(0.22, g.mul(g.mul(au, au), 0.12))
    lunula = g.sub(1.0, g.smooth(0.0, 1.0, g.m('DIVIDE', v, lun_edge)))
    free = g.smooth(0.90, 0.97, v)
    col = (0.47, 0.25, 0.23, 1)
    c = g.mix(g.mul(lunula, 0.40), col, (0.66, 0.50, 0.47, 1))
    c = g.mix(g.mul(free, 0.85), c, (0.76, 0.70, 0.62, 1))
    side = g.smooth(0.65, 1.0, au)
    c = g.mix(g.mul(side, 0.25), c, (0.58, 0.32, 0.30, 1))
    nt.links.new(c, bsdf.inputs['Base Color'])
    obj = g.node('ShaderNodeTexCoord').outputs['Object']
    ridges = g.wave(obj, 900.0, 'X', dist=2.0, detail=1.0)
    bump = g.node('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.08
    bump.inputs['Distance'].default_value = 0.0002
    nt.links.new(ridges, bump.inputs['Height']); nt.links.new(bump.outputs['Normal'], bsdf.inputs['Normal'])
    set_in(bsdf, 'Roughness', 0.22)
    set_in(bsdf, 'Coat Weight', 0.35)
    set_in(bsdf, 'Coat Roughness', 0.12)
    set_in(bsdf, 'Subsurface Weight', 0.1)
    set_in(bsdf, 'Subsurface Radius', (1.0, 0.5, 0.4))
    set_in(bsdf, 'Subsurface Scale', 0.002)
    return m

def make_nails(hi):
    old = bpy.data.objects.get("Nails")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    dg = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(hi, dg)
    sc = S * 0.01
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    misses = 0
    specs = []
    for k, nm in enumerate(FNAMES):
        B, d, l, u = finger_frame(k)
        L1, L2, L3 = FING[k][3]
        specs.append((B + d * (L1 + L2), d, l, u, 0.34 * L3, L3 - 0.42, 0.93))
    u_t = N_NAIL; l_t = DIR_D.cross(u_t).normalized()
    specs.append((IP_T, DIR_D, l_t, u_t, 0.34 * L_D, L_D - 0.40, 0.96))
    NA, NB = 11, 13
    for (base, ax, lat, up, s0, s1, th) in specs:
        top = [[None] * NA for _ in range(NB)]; bot = [[None] * NA for _ in range(NB)]
        uvs = {}
        for j in range(NB):
            bp = j / (NB - 1)
            for i in range(NA):
                a = -1 + 2 * i / (NA - 1)
                sp = s0 + (s1 - s0) * 0.14 * (1 - math.sqrt(max(0.0, 1 - a * a)))
                se = s1 - (s1 - s0) * 0.07 * a * a
                s = sp + (se - sp) * bp
                ang = a * th
                P = (base + ax * s) * sc
                D = (up * math.cos(ang) + lat * math.sin(ang)).normalized()
                hit, nrm, idx, dist = bvh.ray_cast(P, D, 0.05)
                if hit is None:
                    misses += 1
                    hit = P + D * 0.006; nrm = D
                lift = 0.00040 * (1 - 0.35 * abs(a) ** 3)
                if j == NB - 1:
                    hit = Vector(hit) + ax * 0.0011 - up * 0.00015
                top[j][i] = bm.verts.new(hit + nrm * lift)
                bot[j][i] = bm.verts.new(hit - nrm * 0.00012)
                uvs[(j, i)] = ((a + 1) / 2, bp)
        for j in range(NB - 1):
            for i in range(NA - 1):
                f = bm.faces.new((top[j][i], top[j][i + 1], top[j + 1][i + 1], top[j + 1][i]))
                for lp, (jj, ii) in zip(f.loops, ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))):
                    lp[uvl].uv = uvs[(jj, ii)]
                f2 = bm.faces.new((bot[j][i], bot[j + 1][i], bot[j + 1][i + 1], bot[j][i + 1]))
                for lp, (jj, ii) in zip(f2.loops, ((j, i), (j + 1, i), (j + 1, i + 1), (j, i + 1))):
                    lp[uvl].uv = uvs[(jj, ii)]
        ring = [(0, i) for i in range(NA)] + [(j, NA - 1) for j in range(1, NB)] + \
               [(NB - 1, i) for i in range(NA - 2, -1, -1)] + [(j, 0) for j in range(NB - 2, 0, -1)]
        for (j1, i1), (j2, i2) in zip(ring, ring[1:] + ring[:1]):
            f = bm.faces.new((top[j1][i1], bot[j1][i1], bot[j2][i2], top[j2][i2]))
            for lp, (jj, ii) in zip(f.loops, ((j1, i1), (j1, i1), (j2, i2), (j2, i2))):
                lp[uvl].uv = uvs[(jj, ii)]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("NailsMesh"); bm.to_mesh(me); bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new("Nails", me)
    get_coll("HandModel").objects.link(ob)
    sub = ob.modifiers.new("Subsurf", 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
    return ob, misses
