# Game mesh, sleeve, armature, skin weights, test poses.
import bpy, bmesh, math
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

def deselect_all():
    bpy.context.view_layer.update()
    for o in list(bpy.context.view_layer.objects):
        try:
            if o is not None:
                o.select_set(False)
        except Exception:
            pass

def make_game_mesh():
    lo = bpy.data.objects["Hand"]
    old = bpy.data.objects.get("HandGame")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    lo.modifiers["Subsurf"].levels = 2
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(lo.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.name = "HandGameMesh"
    ob = bpy.data.objects.new("HandGame", me)
    get_coll("HandModel").objects.link(ob)
    return ob

def sleeve_material():
    m = bpy.data.materials.get("Sleeve") or bpy.data.materials.new("Sleeve")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    g = G(nt)
    out = g.node('ShaderNodeOutputMaterial'); bsdf = g.node('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    obj = g.node('ShaderNodeTexCoord').outputs['Object']
    mp = g.node('ShaderNodeMapping'); g.inp(mp, 'Vector', obj)
    mp.inputs['Location'].default_value = (-0.0005, 0.0, 0.0)
    grad = g.node('ShaderNodeTexGradient'); grad.gradient_type = 'RADIAL'
    nt.links.new(mp.outputs[0], grad.inputs['Vector'])
    rib = g.m('PINGPONG', g.mul(grad.outputs['Fac'], 48.0), 0.5)
    ribs = g.smooth(0.0, 0.5, rib)
    sxyz = g.node('ShaderNodeSeparateXYZ'); nt.links.new(obj, sxyz.inputs[0])
    zcm = g.m('DIVIDE', sxyz.outputs['Z'], S * 0.01)
    cuff = g.smooth(-5.8, -5.2, zcm)
    knit_n = g.noise(obj, 900.0, 3.0, 0.6)
    knit_w = g.wave(obj, 420.0, 'Z', dist=3.0, detail=2.0)
    knit = g.add(g.mul(knit_n, 0.6), g.mul(knit_w, 0.4))
    h = g.add(g.mul(g.mul(ribs, cuff), 0.35), g.mul(g.mul(knit, g.sub(1.0, cuff)), 0.18), g.mul(g.sub(knit_n, 0.5), 0.08))
    bump = g.node('ShaderNodeBump'); bump.inputs['Strength'].default_value = 1.0
    bump.inputs['Distance'].default_value = 0.001
    nt.links.new(h, bump.inputs['Height']); nt.links.new(bump.outputs['Normal'], bsdf.inputs['Normal'])
    base = g.mix(g.mul(g.sub(knit_n, 0.3), 0.5), (0.020, 0.030, 0.070, 1), (0.035, 0.048, 0.10, 1))
    base = g.cmul(base, g.add(0.75, g.mul(ribs, g.mul(cuff, 0.35))))
    nt.links.new(base, bsdf.inputs['Base Color'])
    set_in(bsdf, 'Roughness', 0.88)
    set_in(bsdf, 'Sheen Weight', 0.7)
    set_in(bsdf, 'Sheen Roughness', 0.45)
    set_in(bsdf, 'Specular IOR Level', 0.25)
    return m

def make_sleeve():
    old = bpy.data.objects.get("Sleeve")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    hi = bpy.data.objects["HandHi"]
    bvh = BVHTree.FromObject(hi, bpy.context.evaluated_depsgraph_get())
    sc = S * 0.01
    N = 40
    def section(z):
        rs = []
        for i in range(N):
            th = 2 * math.pi * i / N
            d = Vector((math.cos(th), math.sin(th), 0.0))
            o = Vector((0.05, 0.0, z)) * sc
            hit, nrm, idx, dist = bvh.ray_cast(o, d, 0.1)
            rs.append(dist / sc if hit is not None else None)
        return rs
    base = section(-6.6)
    def ring(z, inflate, fold=0.0):
        rr = section(z) if z > -6.6 else base
        pts = []
        for i in range(N):
            th = 2 * math.pi * i / N
            r = (rr[i] if rr[i] is not None else base[i]) + inflate
            r += fold * (math.sin(3 * th + z * 0.9) * 0.6 + math.sin(5 * th - z * 0.5) * 0.4)
            pts.append(Vector((0.05 + r * math.cos(th), r * math.sin(th), z)) * sc)
        return pts
    prof = [(-11.5, 0.45, 0.10), (-9.0, 0.42, 0.12), (-6.5, 0.38, 0.10), (-4.8, 0.36, 0.04), (-3.3, 0.40, 0.0),
            (-2.78, 0.47, 0.0), (-2.52, 0.36, 0.0), (-2.66, 0.17, 0.0), (-3.4, 0.11, 0.0), (-5.0, 0.07, 0.0)]
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rings = [[bm.verts.new(p) for p in ring(z, inf, fo)] for (z, inf, fo) in prof]
    nr = len(rings)
    for k, (A, B) in enumerate(zip(rings[:-1], rings[1:])):
        va, vb = 0.02 + 0.96 * k / (nr - 1), 0.02 + 0.96 * (k + 1) / (nr - 1)
        for i in range(N):
            j = (i + 1) % N
            f = bm.faces.new((A[i], A[j], B[j], B[i]))
            for lp, uv in zip(f.loops, ((i / N, va), ((i + 1) / N, va), ((i + 1) / N, vb), (i / N, vb))):
                lp[uvl].uv = uv
    c = bm.verts.new(Vector((0.05, 0.0, -11.9)) * sc)
    for i in range(N):
        f = bm.faces.new((rings[0][(i + 1) % N], rings[0][i], c))
        for lp, uv in zip(f.loops, (((i + 1) / N, 0.02), (i / N, 0.02), ((i + 0.5) / N, 0.005))):
            lp[uvl].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("SleeveMesh"); bm.to_mesh(me); bm.free()
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new("Sleeve", me)
    get_coll("HandModel").objects.link(ob)
    sub = ob.modifiers.new("Subsurf", 'SUBSURF'); sub.levels = 1; sub.render_levels = 2
    ob.data.materials.append(sleeve_material())
    return ob

def bone_points():
    P = {}
    for k, nm in enumerate(FNAMES):
        B, d, l, u = finger_frame(k)
        L1, L2, L3 = FING[k][3]
        P[nm] = [B, B + d * L1, B + d * (L1 + L2), B + d * (L1 + L2 + L3 * 0.9), B + d * (L1 + L2 + L3)]
    P["thumb"] = [CMC, MCP_T, IP_T, IP_T + DIR_D * (L_D * 0.9), TIP_T]
    return P

def make_rig():
    sc = S * 0.01
    old = bpy.data.objects.get("HandRig")
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    arm = bpy.data.armatures.new("HandRigData")
    rig = bpy.data.objects.new("HandRig", arm)
    get_coll("HandModel").objects.link(rig)
    deselect_all()
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    def bone(name, h, t, parent=None, deform=True, connect=False, up=None):
        b = eb.new(name)
        b.head = Vector(h) * sc; b.tail = Vector(t) * sc
        if parent:
            b.parent = eb[parent]; b.use_connect = connect
        b.use_deform = deform
        if up is not None:
            b.align_roll(Vector(up))
        return b
    Y = Vector((0, 1, 0))
    bone("forearm", (0.05, 0, -9.5), (0.05, 0, 0.0), up=Y)
    bone("hand", (0.05, 0, 0.0), (1.07, -0.05, 9.4), "forearm", connect=True, up=Y)
    P = bone_points()
    for nm in FNAMES:
        p = P[nm]
        bone(nm + "_1", p[0], p[1], "hand", up=Y)
        bone(nm + "_2", p[1], p[2], nm + "_1", connect=True, up=Y)
        bone(nm + "_3", p[2], p[3], nm + "_2", connect=True, up=Y)
        bone(nm + "_4", p[3], p[4], nm + "_3", connect=True, deform=False, up=Y)
    p = P["thumb"]
    bone("thumb_0", p[0], p[1], "hand", up=Y.slerp(N_NAIL, 0.4))
    bone("thumb_1", p[1], p[2], "thumb_0", connect=True, up=N_NAIL)
    bone("thumb_2", p[2], p[3], "thumb_1", connect=True, up=N_NAIL)
    bone("thumb_3", p[3], p[4], "thumb_2", connect=True, deform=False, up=N_NAIL)
    bone("palm_n", (0.5, -3.0, 5.0), (0.5, -3.6, 5.0), "hand", deform=False)
    tn = IP_T + DIR_D * 1.4 + N_NAIL * 1.5
    bone("thumb_nail", tn, tn + N_NAIL * 0.5, "thumb_2", deform=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    return rig

def _nearest_bone_weights(ob, rig, names):
    """Rigid weights: each vertex -> nearest bone segment among names."""
    sc = S * 0.01
    me = ob.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3).astype(np.float64)
    best = np.full(n, 1e9); idx = np.zeros(n, dtype=int)
    for bi, nm in enumerate(names):
        b = rig.data.bones[nm]
        a = np.array(b.head_local); c = np.array(b.tail_local); ab = c - a
        t = np.clip(((co - a) @ ab) / (ab @ ab), 0, 1)
        d = np.linalg.norm(co - (a + t[:, None] * ab), axis=1)
        m = d < best; best[m] = d[m]; idx[m] = bi
    for vg in list(ob.vertex_groups):
        ob.vertex_groups.remove(vg)
    for bi, nm in enumerate(names):
        vg = ob.vertex_groups.new(name=nm)
        ids = np.nonzero(idx == bi)[0].tolist()
        if ids:
            vg.add(ids, 1.0, 'REPLACE')

def bind_all(rig):
    game = bpy.data.objects["HandGame"]
    deselect_all()
    game.select_set(True); rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    empty = [v.index for v in game.data.vertices if len(v.groups) == 0]
    nails = bpy.data.objects["Nails"]
    _nearest_bone_weights(nails, rig, [nm + "_3" for nm in FNAMES] + ["thumb_2"])
    sleeve = bpy.data.objects["Sleeve"]
    _nearest_bone_weights(sleeve, rig, ["forearm"])
    for o in (nails, sleeve):
        o.parent = rig
        mod = o.modifiers.get("Armature") or o.modifiers.new("Armature", 'ARMATURE')
        mod.object = rig
        # armature before subsurf
        i = o.modifiers.find("Armature")
        if i > 0:
            try:
                o.modifiers.move(i, 0)
            except Exception:
                with bpy.context.temp_override(object=o, active_object=o):
                    bpy.ops.object.modifier_move_to_index(modifier="Armature", index=0)
    return {"unweighted_skin_verts": len(empty), "groups": [vg.name for vg in game.vertex_groups]}

def pose(rig, angles):
    """angles: {bone: (x_deg, y_deg, z_deg)} in bone local space."""
    for pb in rig.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (0, 0, 0)
    for nm, (x, y, z) in angles.items():
        pb = rig.pose.bones[nm]
        pb.rotation_euler = (math.radians(x), math.radians(y), math.radians(z))
    bpy.context.view_layer.update()
