# UVs, texture baking (Cycles), joining and FBX export for Unity.
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector

UNITY_DIR = r"C:\Users\eki\ARtest\Assets\Models\RealHand"

def _only(ob):
    deselect_all()
    ob.hide_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob

def uv_smart(ob, margin=0.003):
    _only(ob)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margin, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')

def uv_halves(ob, margin=0.006):
    """Seams on the dorsal/palmar boundary (sides of hand and fingers) -> two big islands."""
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    bm.normal_update()
    n_seam = 0
    for e in bm.edges:
        e.seam = False
        if len(e.link_faces) == 2:
            f1, f2 = e.link_faces
            if (f1.normal.y > 0.0) != (f2.normal.y > 0.0):
                e.seam = True; n_seam += 1
        elif len(e.link_faces) == 1:
            e.seam = True
    bm.to_mesh(me); bm.free()
    _only(ob)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=margin)
    try:
        bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    except Exception:
        bpy.ops.uv.pack_islands(margin=margin)
    bpy.ops.object.mode_set(mode='OBJECT')
    return n_seam

def new_img(name, size, noncolor=False):
    img = bpy.data.images.get(name)
    if img:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    if noncolor:
        img.colorspace_settings.name = 'Non-Color'
    return img

def bake_mat(name, imgs):
    """material holding image nodes to bake into; returns material + dict of nodes"""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    nodes = {}
    for key, img in imgs.items():
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = img; n.name = key
        nodes[key] = n
    if "albedo" in nodes:
        nt.links.new(nodes["albedo"].outputs['Color'], bsdf.inputs['Base Color'])
    if "normal" in nodes:
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(nodes["normal"].outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m, nodes

def bake_setup(samples=4):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    try:
        sc.cycles.use_denoising = False
    except Exception:
        pass
    sc.render.bake.margin = 12
    sc.render.bake.cage_extrusion = 0.0025
    sc.render.bake.max_ray_distance = 0.008

def set_active_node(m, key):
    nt = m.node_tree
    for n in nt.nodes:
        n.select = False
    nt.nodes[key].select = True
    nt.nodes.active = nt.nodes[key]

def bake_selected_to_active(src, dst, mat, key, btype, **kw):
    deselect_all()
    src.hide_set(False); src.hide_render = False
    dst.hide_set(False)
    src.select_set(True); dst.select_set(True)
    bpy.context.view_layer.objects.active = dst
    set_active_node(mat, key)
    bpy.ops.object.bake(type=btype, use_selected_to_active=True, **kw)

def bake_self(ob, mat, key, btype, **kw):
    _only(ob)
    set_active_node(mat, key)
    bpy.ops.object.bake(type=btype, use_selected_to_active=False, **kw)

def save_img(img, fname):
    os.makedirs(UNITY_DIR, exist_ok=True)
    img.filepath_raw = os.path.join(UNITY_DIR, fname)
    img.file_format = 'PNG'
    img.save()
    return img.filepath_raw

def apply_ao(albedo, ao, strength=0.55):
    a = np.array(albedo.pixels[:], dtype=np.float32).reshape(-1, 4)
    o = np.array(ao.pixels[:], dtype=np.float32).reshape(-1, 4)[:, :1]
    a[:, :3] *= (1.0 - strength * (1.0 - o))
    albedo.pixels.foreach_set(a.ravel())
    albedo.update()

def _dup(ob, name, coll):
    o2 = ob.copy(); o2.data = ob.data.copy(); o2.name = name
    coll.objects.link(o2)
    return o2

def _apply_mod(ob, modname):
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
        bpy.ops.object.modifier_apply(modifier=modname)

def export_fbx(fname="RealHand.fbx"):
    rig = bpy.data.objects["HandRig"]
    coll = get_coll("Export")
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    g2 = _dup(bpy.data.objects["HandGame"], "RealHandMesh", coll)
    n2 = _dup(bpy.data.objects["Nails"], "NailsExp", coll)
    s2 = _dup(bpy.data.objects["Sleeve"], "SleeveExp", coll)
    for o, mat in ((n2, "NailGame"), (s2, "SleeveGame")):
        arm = o.modifiers.get("Armature")
        if arm:
            o.modifiers.remove(arm)
        sub = o.modifiers.get("Subsurf")
        if sub:
            sub.levels = 1
            _apply_mod(o, "Subsurf")
        o.data.materials.clear(); o.data.materials.append(bpy.data.materials[mat])
    g2.data.materials.clear(); g2.data.materials.append(bpy.data.materials["SkinGame"])
    with bpy.context.temp_override(active_object=g2, object=g2, selected_objects=[g2, n2, s2],
                                   selected_editable_objects=[g2, n2, s2]):
        bpy.ops.object.join()
    g2.parent = rig
    arm = g2.modifiers.get("Armature") or g2.modifiers.new("Armature", 'ARMATURE')
    arm.object = rig
    deselect_all()
    g2.select_set(True); rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    os.makedirs(UNITY_DIR, exist_ok=True)
    path = os.path.join(UNITY_DIR, fname)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             use_mesh_modifiers=True, add_leaf_bones=False, primary_bone_axis='Y',
                             secondary_bone_axis='X', use_armature_deform_only=False, armature_nodetype='NULL',
                             bake_anim=False, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', mesh_smooth_type='OFF', use_tspace=True,
                             path_mode='STRIP', embed_textures=False)
    info = {"path": path, "verts": len(g2.data.vertices), "tris": sum(len(p.vertices) - 2 for p in g2.data.polygons),
            "mats": [m.name for m in g2.data.materials], "groups": len(g2.vertex_groups)}
    bpy.data.objects.remove(g2, do_unlink=True)
    return info
