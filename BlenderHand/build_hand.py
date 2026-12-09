# Procedural realistic RIGHT hand. Blender coords: fingers +Z, palm faces -Y, thumb on +X.
# Units: built in cm, scaled to meters at the end.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

OUT_DIR = r"C:\Users\eki\ARtest\BlenderHand"
S = 1.06  # global size factor

def nrm(v):
    v = Vector(v); v.normalize(); return v

# xc, z_mcp, fan_deg, (L1, L2, L3), width scale, port half width
FING = [
    (3.20, 9.00,  4.0, (4.3, 2.5, 2.3), 1.00, 0.82),
    (1.07, 9.40,  0.0, (4.7, 2.9, 2.45), 1.04, 0.86),
    (-1.05, 9.05, -3.5, (4.4, 2.75, 2.35), 0.98, 0.80),
    (-3.00, 8.10, -8.0, (3.5, 2.05, 2.15), 0.86, 0.70),
]
FNAMES = ["index", "middle", "ring", "pinky"]
ZM_REF = 9.4

CMC = Vector((2.5, -0.5, 1.1))
DIR_M = nrm((0.60, -0.38, 0.70)); L_M = 4.6
DIR_P = nrm((0.45, -0.33, 0.83)); L_P = 3.2
DIR_D = nrm((0.34, -0.29, 0.895)); L_D = 2.95
MCP_T = CMC + DIR_M * L_M
IP_T = MCP_T + DIR_P * L_P
TIP_T = IP_T + DIR_D * L_D
_n = Vector((0.75, 0.62, 0.0)); N_NAIL = (_n - DIR_D * _n.dot(DIR_D)).normalized()

# palm / forearm rings (bottom -> top)
# name, z, xr, xu, xrm, xum, yd_c, yd_e, yp_c, yp_r, yp_u, ym_r, ym_u, zf
RINGS = [
    ("F3", -7.0, 3.50, -3.60, 3.75, -3.85, 2.30, 1.65, -2.40, -1.85, -1.85, -0.05, -0.05, 0.0),
    ("F2", -4.6, 3.20, -3.35, 3.45, -3.60, 2.10, 1.45, -2.20, -1.65, -1.65, -0.05, -0.05, 0.0),
    ("F1", -2.2, 2.90, -3.05, 3.15, -3.30, 1.92, 1.32, -1.98, -1.52, -1.52, -0.05, -0.05, 0.0),
    ("W",   0.0, 2.65, -2.80, 2.95, -3.05, 1.75, 1.22, -1.85, -1.45, -1.45, -0.10, -0.05, 0.0),
    ("P1",  1.4, 2.95, -3.25, 3.60, -3.70, 1.55, 1.12, -1.55, -2.15, -1.85, -0.50, -0.15, 0.0),
    ("P2",  2.9, 3.25, -3.60, 4.05, -4.05, 1.45, 1.08, -1.30, -2.35, -1.80, -0.50, -0.20, 0.0),
    ("P3",  4.4, 3.65, -3.75, 4.20, -4.15, 1.35, 1.02, -1.22, -2.15, -1.65, -0.45, -0.20, 0.0),
    ("P4",  6.0, 4.00, -3.85, 4.30, -4.15, 1.25, 0.97, -1.22, -1.45, -1.40, -0.15, -0.15, 0.3),
    ("P5",  7.6, 4.15, -3.95, 4.45, -4.20, 1.20, 0.96, -1.32, -1.15, -1.12, -0.10, -0.10, 0.6),
]

def finger_frame(k):
    xc, zm, fan, L, sc, phw = FING[k]
    a = math.radians(fan)
    d = Vector((math.sin(a), 0.0, math.cos(a)))
    l = Vector((math.cos(a), 0.0, -math.sin(a)))
    u = Vector((0.0, 1.0, 0.0))
    B = Vector((xc, -0.05, zm))
    return B, d, l, u

def finger_stations(k):
    xc, zm, fan, (L1, L2, L3), sc, phw = FING[k]
    T = L1 + L2 + L3
    st = [(2.4, 0.99, 0.90, 1.00, 0.92, 0.80)]
    if (L1 - 0.45) - 2.4 > 1.3:
        st.append(((2.4 + L1 - 0.45) / 2, 0.94, 0.85, 0.98, 0.92, 0.80))
    st += [
        (L1 - 0.45, 0.92, 0.85, 0.90, 0.92, 0.80),
        (L1,        0.96, 1.00, 0.76, 0.88, 0.80),
        (L1 + 0.45, 0.91, 0.86, 0.88, 0.92, 0.80),
    ]
    if (L1 + L2 - 0.4) - (L1 + 0.45) > 1.2:
        st.append((L1 + L2 * 0.5, 0.86, 0.79, 0.90, 0.92, 0.80))
    st += [
        (L1 + L2 - 0.4, 0.85, 0.77, 0.82, 0.92, 0.80),
        (L1 + L2,       0.86, 0.86, 0.70, 0.88, 0.80),
        (L1 + L2 + 0.4, 0.83, 0.74, 0.84, 0.95, 0.80),
        (L1 + L2 + L3 * 0.5, 0.81, 0.66, 0.92, 0.99, 0.76),
        (L1 + L2 + L3 * 0.84, 0.67, 0.50, 0.75, 0.99, 0.76),
    ]
    return st, T

def joints():
    """Joint positions in cm (before S scaling)."""
    J = {}
    for k, nm in enumerate(FNAMES):
        B, d, l, u = finger_frame(k)
        L1, L2, L3 = FING[k][3]
        J[nm] = [B, B + d * L1, B + d * (L1 + L2), B + d * (L1 + L2 + L3 * 0.92)]
    J["thumb"] = [CMC, MCP_T, IP_T, IP_T + DIR_D * (L_D * 0.92)]
    return J

def build_cage():
    bm = bmesh.new()
    def nv(p):
        return bm.verts.new(Vector(p))
    def bridge(A, B, skip=()):
        n = len(A)
        for i in range(n):
            if i in skip:
                continue
            j = (i + 1) % n
            bm.faces.new((A[i], A[j], B[j], B[i]))
    def cap(r, C):
        bm.faces.new((r[0], r[1], C, r[7]))
        bm.faces.new((r[1], r[2], r[3], C))
        bm.faces.new((C, r[3], r[4], r[5]))
        bm.faces.new((r[7], C, r[5], r[6]))

    colx = []
    for (xc, zm, fan, L, sc, phw) in FING:
        colx += [xc + phw, xc, xc - phw]
    def zm_col(c):
        return FING[c // 3][1]

    rings = {}
    for spec in RINGS:
        name, z, xr, xu, xrm, xum, ydc, yde, ypc, ypr, ypu, ymr, ymu, zf = spec
        x0, x11 = colx[0], colx[11]
        dd, pp = [], []
        for c in range(12):
            t = (colx[c] - x11) / (x0 - x11)
            x = xu + t * (xr - xu)
            uu = 2 * t - 1
            yd = yde + (ydc - yde) * (1 - uu * uu)
            ype = ypr if uu > 0 else ypu
            yp = ypc + (ype - ypc) * uu * uu
            zz = z + zf * (zm_col(c) - ZM_REF)
            dd.append(nv((x, yd, zz)))
            pp.append(nv((x, yp, zz)))
        zr = z + zf * (FING[0][1] - ZM_REF)
        zu = z + zf * (FING[3][1] - ZM_REF)
        um = nv((xum, ymu, zu))
        rm = nv((xrm, ymr, zr))
        rings[name] = dd + [um] + list(reversed(pp)) + [rm]

    # top ring (finger bases + webs)
    top_d, top_p, top_m = [], [], {}
    for c in range(12):
        k, role = c // 3, c % 3
        zm = FING[k][1]
        edge = c in (0, 11)
        if role == 1:
            zd, yd, zp, yp = zm + 0.10, 1.42, zm + 1.8, -1.30
        elif edge:
            zd, yd, zp, yp = zm + 0.35, 0.98, zm + 1.2, -1.10
        else:
            nb = k + (1 if role == 2 else -1)
            za = 0.5 * (zm + FING[nb][1])
            zd, yd, zp, yp = za + 1.1, 0.80, za + 1.9, -0.98
        top_d.append(nv((colx[c], yd, zd)))
        top_p.append(nv((colx[c], yp, zp)))
    top_m[0] = nv((colx[0] + 0.36, -0.10, FING[0][1] + 0.6))
    top_m[11] = nv((colx[11] - 0.34, -0.10, FING[3][1] + 0.6))
    for k in range(3):
        za = 0.5 * (FING[k][1] + FING[k + 1][1])
        for c in (3 * k + 2, 3 * k + 3):
            top_m[c] = nv((colx[c], -0.12, za + 2.0))
    rings["TOP"] = top_d + [top_m[11]] + list(reversed(top_p)) + [top_m[0]]

    order = ["F3", "F2", "F1", "W", "P1", "P2", "P3", "P4", "P5", "TOP"]
    for a, b in zip(order[:-1], order[1:]):
        bridge(rings[a], rings[b], skip=(24, 25) if a in ("P1", "P2") else ())

    for k in range(3):
        c2, c3 = 3 * k + 2, 3 * k + 3
        bm.faces.new((top_d[c2], top_d[c3], top_m[c3], top_m[c2]))
        bm.faces.new((top_m[c2], top_m[c3], top_p[c3], top_p[c2]))

    # fingers
    for k in range(4):
        c = 3 * k
        port = [top_d[c], top_d[c + 1], top_d[c + 2], top_m[c + 2],
                top_p[c + 2], top_p[c + 1], top_p[c], top_m[c]]
        B, d, l, u = finger_frame(k)
        sc = FING[k][4]
        sts, T = finger_stations(k)
        prev = port
        for (s, hw, td, tp, cyd, cyp) in sts:
            cc = B + d * s
            hw *= sc; td *= sc; tp *= sc
            cx = 0.80
            pts = [cc + l * (hw * cx) + u * (td * cyd), cc + u * td, cc - l * (hw * cx) + u * (td * cyd),
                   cc - l * hw, cc - l * (hw * cx) - u * (tp * cyp), cc - u * tp,
                   cc + l * (hw * cx) - u * (tp * cyp), cc + l * hw]
            ring = [nv(p) for p in pts]
            bridge(prev, ring)
            prev = ring
        cap(prev, nv(B + d * T - u * 0.18 * sc))

    # thumb
    P1, P2, P3 = rings["P1"], rings["P2"], rings["P3"]
    port = [P1[0], P1[25], P1[24], P2[24], P3[24], P3[25], P3[0], P2[0]]
    papc = [(-1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1)]
    portC = sum((v.co for v in port), Vector()) / 8.0
    TST = [
        (portC.lerp(MCP_T, 0.40) + Vector((0, -0.45, 0)), 1.85, 1.25, 1.75, 0.25),
        (MCP_T - DIR_M * 0.55, 1.38, 1.08, 1.25, 0.60),
        (MCP_T,                1.32, 1.12, 1.08, 0.75),
        (MCP_T + DIR_P * 0.5,  1.22, 1.02, 1.10, 0.85),
        (MCP_T + DIR_P * 1.6,  1.18, 0.98, 1.12, 0.92),
        (IP_T - DIR_P * 0.45,  1.15, 0.98, 1.02, 1.00),
        (IP_T,                 1.18, 1.02, 0.95, 1.00),
        (IP_T + DIR_D * 0.45,  1.15, 0.95, 1.05, 1.00),
        (IP_T + DIR_D * 1.4,   1.13, 0.80, 1.15, 1.00),
        (IP_T + DIR_D * 2.35,  0.92, 0.62, 0.90, 1.00),
    ]
    centers = [portC] + [t[0] for t in TST] + [TIP_T]
    NP = Vector((0, 1, 0))
    prev = port
    for i, (cc, Wd, td, tp, f) in enumerate(TST):
        tdir = (centers[i + 2] - centers[i]).normalized()
        n = NP.slerp(N_NAIL, f)
        n = (n - tdir * n.dot(tdir)).normalized()
        e1 = tdir.cross(n).normalized()
        ring = []
        for (pa, pc) in papc:
            fa = 0.80 if pc != 0 else 1.0
            fc = 0.82 if pa != 0 else 1.0
            th = tp if pc > 0 else td
            ring.append(nv(cc + e1 * (pa * Wd * fa) - n * (pc * th * fc)))
        bridge(prev, ring)
        prev = ring
    cap(prev, nv(TIP_T - N_NAIL * 0.15))

    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for v in bm.verts:
        v.co *= S * 0.01
    return bm

def get_coll(name):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
    return c

def make_hand_object():
    for nm in ("Hand",):
        ob = bpy.data.objects.get(nm)
        if ob:
            bpy.data.objects.remove(ob, do_unlink=True)
    bm = build_cage()
    me = bpy.data.meshes.new("HandMesh")
    bm.to_mesh(me); bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new("Hand", me)
    get_coll("HandModel").objects.link(ob)
    sub = ob.modifiers.new("Subsurf", 'SUBSURF')
    sub.levels = 2; sub.render_levels = 2
    return ob

def skin_preview_material():
    m = bpy.data.materials.get("SkinPreview") or bpy.data.materials.new("SkinPreview")
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    def si(name, val):
        try:
            bsdf.inputs[name].default_value = val
        except Exception:
            pass
    si("Base Color", (0.60, 0.30, 0.20, 1))
    si("Subsurface Weight", 0.3)
    si("Subsurface Radius", (1.0, 0.35, 0.2))
    si("Subsurface Scale", 0.006)
    si("Roughness", 0.48)
    si("IOR", 1.4)
    si("Specular IOR Level", 0.45)
    return m

def look_at(ob, target):
    d = Vector(target) - ob.location
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()

def setup_render():
    sc = bpy.context.scene
    for nm in ("Cube", "Light", "Camera"):
        ob = bpy.data.objects.get(nm)
        if ob:
            bpy.data.objects.remove(ob, do_unlink=True)
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 900
    sc.render.resolution_y = 1200
    sc.render.resolution_percentage = 100
    for attr, val in (("taa_render_samples", 64), ("use_raytracing", True), ("use_shadows", True)):
        try:
            setattr(sc.eevee, attr, val)
        except Exception:
            pass
    try:
        sc.view_settings.view_transform = 'AgX'
        sc.view_settings.exposure = -0.55
        sc.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass
    w = bpy.data.worlds.get("HandWorld") or bpy.data.worlds.new("HandWorld")
    sc.world = w
    try:
        w.use_nodes = True
    except Exception:
        pass
    nt = w.node_tree
    nt.nodes.clear()
    hdr = os.path.join(bpy.utils.system_resource('DATAFILES', path='studiolights/world'), "studio.exr")
    env = nt.nodes.new('ShaderNodeTexEnvironment')
    env.image = bpy.data.images.load(hdr, check_existing=True)
    tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Rotation'].default_value = (0, 0, math.radians(200))
    nt.links.new(tc.outputs['Generated'], mp.inputs['Vector'])
    nt.links.new(mp.outputs['Vector'], env.inputs['Vector'])
    bg = nt.nodes.new('ShaderNodeBackground'); bg.inputs['Strength'].default_value = 0.25
    bg2 = nt.nodes.new('ShaderNodeBackground'); bg2.inputs['Color'].default_value = (0.045, 0.05, 0.06, 1)
    lp = nt.nodes.new('ShaderNodeLightPath'); mix = nt.nodes.new('ShaderNodeMixShader')
    out = nt.nodes.new('ShaderNodeOutputWorld')
    nt.links.new(env.outputs['Color'], bg.inputs['Color'])
    nt.links.new(lp.outputs['Is Camera Ray'], mix.inputs['Fac'])
    nt.links.new(bg.outputs['Background'], mix.inputs[1])
    nt.links.new(bg2.outputs['Background'], mix.inputs[2])
    nt.links.new(mix.outputs['Shader'], out.inputs['Surface'])
    coll = get_coll("HandRender")
    cam = bpy.data.objects.get("HandCam")
    if cam is None:
        cam = bpy.data.objects.new("HandCam", bpy.data.cameras.new("HandCam"))
        coll.objects.link(cam)
    cam.data.lens = 70
    sc.camera = cam
    def light(name, loc, power, size, color=(1, 1, 1)):
        ob = bpy.data.objects.get(name)
        if ob is None:
            ld = bpy.data.lights.new(name, 'AREA')
            ob = bpy.data.objects.new(name, ld)
            coll.objects.link(ob)
        ob.location = loc
        ob.data.energy = power
        ob.data.size = size
        ob.data.color = color
        look_at(ob, (0.01, 0, 0.07))
    light("Key", (-0.35, -0.45, 0.45), 14, 0.45, (1.0, 0.96, 0.92))
    light("Fill", (0.45, -0.35, 0.05), 4, 0.6, (0.92, 0.95, 1.0))
    light("Rim", (0.15, 0.45, 0.35), 12, 0.3)
    return cam

def render_view(cam, name, loc, target=(0.012, 0.0, 0.068)):
    cam.location = loc
    look_at(cam, target)
    sc = bpy.context.scene
    sc.render.filepath = os.path.join(OUT_DIR, name)
    bpy.ops.render.render(write_still=True)
    return sc.render.filepath
