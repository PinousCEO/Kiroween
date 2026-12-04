"""blender -b -P Tools/bl_build.py -- <job> [job ...]
Converts the CC0 sources in Art/src into game-ready FBX + textures under BlackGate/Assets/BlackGate/Art.
Jobs: watcher, crawler, gargoyle, props. Each job also writes <name>.json (materials -> texture files, bounds)."""
import json
import os
import shutil
import sys

import bpy
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_watcher_hands import rig_hands

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
SRC = os.path.join(ROOT, 'Art', 'src')
DST = os.path.join(ROOT, 'BlackGate', 'Assets', 'BlackGate', 'Art')


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load_glb(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in list(new):
        if o.name.startswith('Icosphere'):
            new.remove(o)
            bpy.data.objects.remove(o, do_unlink=True)
    return new


def tri_count(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def activate(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def decimate(o, target):
    n = tri_count(o)
    if n <= target:
        return
    activate(o)
    m = o.modifiers.new('dec', 'DECIMATE')
    m.ratio = target / n
    # keep the armature modifier last
    while o.modifiers[0] != m:
        bpy.ops.object.modifier_move_up(modifier=m.name)
    bpy.ops.object.modifier_apply(modifier=m.name)
    print('decimated', o.name, n, '->', tri_count(o), flush=True)


def material_maps(mat):
    """Follow the Principled BSDF links to find which image feeds which input."""
    out = {}
    if not mat or not mat.use_nodes:
        return out
    bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bsdf:
        return out

    def image_behind(socket, depth=0):
        if not socket.is_linked or depth > 6:
            return None
        node = socket.links[0].from_node
        if node.type == 'TEX_IMAGE':
            return node.image
        for inp in node.inputs:
            img = image_behind(inp, depth + 1)
            if img:
                return img
        return None

    for key, name in (('base', 'Base Color'), ('normal', 'Normal'), ('rough', 'Roughness'), ('metal', 'Metallic'),
                      ('emission', 'Emission Color'), ('alpha', 'Alpha')):
        sock = bsdf.inputs.get(name)
        img = image_behind(sock) if sock else None
        if img:
            out[key] = img
    out['blend'] = mat.blend_method if hasattr(mat, 'blend_method') else 'OPAQUE'
    return out


def save_image(img, path, fmt='PNG'):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    scene = bpy.context.scene
    scene.render.image_settings.file_format = fmt
    scene.render.image_settings.quality = 95
    scene.render.image_settings.color_mode = 'RGBA' if fmt == 'PNG' and img.depth == 32 else 'RGB'
    scene.view_settings.view_transform = 'Standard'
    img.save_render(path, scene=scene)


def export_fbx(path, objects):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE', 'EMPTY'},
                             use_mesh_modifiers=True, mesh_smooth_type='OFF', use_tspace=False, bake_anim=False,
                             add_leaf_bones=False, colors_type='LINEAR', axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', path_mode='STRIP', embed_textures=False)
    print('wrote', path, os.path.getsize(path), flush=True)


def world_bounds(objects):
    lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
    for o in objects:
        if o.type != 'MESH':
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    return [round(v, 4) for v in lo], [round(v, 4) for v in hi]


def clear_animation():
    for o in bpy.data.objects:
        o.animation_data_clear()
        if o.type == 'ARMATURE':
            for pb in o.pose.bones:
                pb.location = (0, 0, 0); pb.rotation_quaternion = (1, 0, 0, 0); pb.rotation_euler = (0, 0, 0); pb.scale = (1, 1, 1)
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    bpy.context.view_layer.update()


def write_character(name, mesh, extra, images, mobile_tris):
    """Exports <name>.fbx, <name>_mobile.fbx and the three PBR maps."""
    folder = os.path.join(DST, 'Characters')
    maps = {}
    for key, img in images.items():
        if key == 'blend' or img is None:
            continue
        fn = '%s_%s.png' % (name, key)
        if key in ('metal',) and images.get('rough') is img:
            continue
        save_image(img, os.path.join(folder, fn))
        maps[key] = fn
    export_fbx(os.path.join(folder, name + '.fbx'), [mesh] + extra)
    lo, hi = world_bounds([mesh])
    hi_tris = tri_count(mesh)
    decimate(mesh, mobile_tris)
    export_fbx(os.path.join(folder, name + '_mobile.fbx'), [mesh] + extra)
    json.dump({'maps': maps, 'min': lo, 'max': hi, 'tris': hi_tris, 'mobileTris': tri_count(mesh)},
              open(os.path.join(folder, name + '.json'), 'w'), indent=1)


# ---------------------------------------------------------------- watcher
def job_watcher():
    """Rigged scanned body + a separate high-detail scanned head grafted on at the neck (hidden by his collar)."""
    reset()
    full = load_glb(os.path.join(SRC, 'grab3d', 'man-base-character.glb'))
    full_mesh = next(o for o in full if o.type == 'MESH')
    body_images = material_maps(full_mesh.data.materials[0])          # 4K maps; the rigged file shares the UV layout
    rig = load_glb(os.path.join(SRC, 'grab3d', 'man-base-character-rigged.glb'))
    mesh = next(o for o in rig if o.type == 'MESH')
    arm = next(o for o in rig if o.type == 'ARMATURE')
    for o in full:
        bpy.data.objects.remove(o, do_unlink=True)
    clear_animation()
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    mesh.name = 'Body'; mesh.data.materials[0].name = 'Watcher'

    groups = {g.index: g.name for g in mesh.vertex_groups}
    M = mesh.matrix_world
    head_bone = arm.matrix_world @ arm.data.bones['Head'].head_local
    world = [M @ v.co for v in mesh.data.vertices]
    head_w = [sum(g.weight for g in v.groups if groups[g.group] in ('Head', 'head_end', 'headfront')) for v in mesh.data.vertices]
    skull = [w for w, hw in zip(world, head_w) if hw > 0.6 and w.z > head_bone.z + 0.07]
    top_b = max(p.z for p in skull)
    width_b = max(p.x for p in skull) - min(p.x for p in skull)
    cx_b = (max(p.x for p in skull) + min(p.x for p in skull)) * 0.5
    cy_b = (max(p.y for p in skull) + min(p.y for p in skull)) * 0.5
    print('body head: top %.3f width %.3f centre %.3f %.3f bone z %.3f' % (top_b, width_b, cx_b, cy_b, head_bone.z), flush=True)

    # vertex colours for the shader: R = hands and forearms, G = face
    red = ('LeftHand', 'RightHand', 'LeftForeArm', 'RightForeArm')
    weights = [min(1.0, sum(g.weight * (1.0 if 'Hand' in groups[g.group] else 0.55) for g in v.groups if groups[g.group] in red)) for v in mesh.data.vertices]
    col = mesh.data.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    for loop in mesh.data.loops:
        col.data[loop.index].color = (weights[loop.vertex_index], 0.0, 0.0, 1.0)

    # remove the body's own head
    import bmesh
    cut = head_bone.z + 0.012
    bm = bmesh.new(); bm.from_mesh(mesh.data)
    doomed = [f for f in bm.faces if all((M @ v.co).z > cut for v in f.verts)]
    bmesh.ops.delete(bm, geom=doomed, context='FACES')
    bm.to_mesh(mesh.data); bm.free()
    print('removed body head faces', len(doomed), flush=True)

    # the scanned head
    head_objs = load_glb(os.path.join(SRC, 'grab3d', 'human-head.glb'))
    head = next(o for o in head_objs if o.type == 'MESH')
    head_images = material_maps(head.data.materials[0])
    head.name = 'Head'; head.data.materials[0].name = 'WatcherHead'
    activate(head)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    decimate(head, 190000)
    hv = [v.co.copy() for v in head.data.vertices]
    top_s = max(p.z for p in hv)
    upper = [p for p in hv if p.z > top_s - 0.16]
    width_s = max(p.x for p in upper) - min(p.x for p in upper)
    cx_s = (max(p.x for p in upper) + min(p.x for p in upper)) * 0.5
    cy_s = (max(p.y for p in upper) + min(p.y for p in upper)) * 0.5
    k = width_b / width_s * 1.03
    for v in head.data.vertices:
        v.co = Vector(((v.co.x - cx_s) * k + cx_b, (v.co.y - cy_s) * k + cy_b, (v.co.z - top_s) * k + top_b + 0.004))
    head.data.update()
    print('scan head: scale %.3f, bottom at z %.3f' % (k, min(v.co.z for v in head.data.vertices)), flush=True)
    hc = head.data.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    for loop in head.data.loops:
        hc.data[loop.index].color = (0.0, 1.0, 0.0, 1.0)
    g = head.vertex_groups.new(name='Head')
    g.add(range(len(head.data.vertices)), 1.0, 'REPLACE')
    head.parent = arm
    head.matrix_parent_inverse = arm.matrix_world.inverted()
    mod = head.modifiers.new('Armature', 'ARMATURE'); mod.object = arm
    for o in head_objs:
        if o is not head:
            bpy.data.objects.remove(o, do_unlink=True)

    folder = os.path.join(DST, 'Characters')
    maps = {}
    for key, img in body_images.items():
        if key == 'blend' or img is None or (key == 'metal' and body_images.get('rough') is img):
            continue
        save_image(img, os.path.join(folder, 'Watcher_%s.png' % key)); maps[key] = 'Watcher_%s.png' % key
    for key, img in head_images.items():
        if key == 'blend' or img is None or (key == 'metal' and head_images.get('rough') is img):
            continue
        save_image(img, os.path.join(folder, 'WatcherHead_%s.png' % key))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'Art', 'watcher.blend'))
    # proof render of the graft
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'; scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'TEXTURE'
    scene.render.resolution_x = 700; scene.render.resolution_y = 800
    w = bpy.data.worlds.new('w'); scene.world = w; w.color = (0.02, 0.02, 0.02)
    cd = bpy.data.cameras.new('cam'); cd.type = 'ORTHO'; cd.ortho_scale = 0.75
    cam = bpy.data.objects.new('cam', cd); scene.collection.objects.link(cam); scene.camera = cam
    centre = Vector((cx_b, cy_b, top_b - 0.22))
    for name, d in (('front', Vector((0, -1, 0))), ('side', Vector((1, 0, 0))), ('q', Vector((0.7, -0.7, 0.1)))):
        cam.location = centre + d.normalized() * 3
        cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(ROOT, 'Art', 'preview', 'graft_%s.png' % name)
        bpy.ops.render.render(write_still=True)
    lo, hi = world_bounds([mesh, head])
    tris = tri_count(mesh) + tri_count(head)
    export_watcher(mesh, head, arm)
    json.dump({'maps': maps, 'min': lo, 'max': hi, 'tris': tris, 'mobileTris': tri_count(mesh) + tri_count(head)}, open(os.path.join(folder, 'Watcher.json'), 'w'), indent=1)


def export_watcher(mesh, head, arm):
    rig_hands(mesh, arm)
    folder = os.path.join(DST, 'Characters')
    export_fbx(os.path.join(folder, 'Watcher.fbx'), [mesh, head, arm])
    decimate(mesh, 70000); decimate(head, 45000)
    export_fbx(os.path.join(folder, 'Watcher_mobile.fbx'), [mesh, head, arm])


def job_hands():
    bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, 'Art', 'watcher.blend'))
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    export_watcher(bpy.data.objects['Body'], bpy.data.objects['Head'], arm)

# ---------------------------------------------------------------- generic rigged subject
def rigged_subject(name, slug, mobile):
    """A Grab3D model that ships with the standard auto-rig: keep the rig, take the 4K maps from the full file."""
    reset()
    full = load_glb(os.path.join(SRC, 'grab3d', slug + '.glb'))
    full_mesh = next(o for o in full if o.type == 'MESH')
    images = material_maps(full_mesh.data.materials[0])
    loops = len(full_mesh.data.loops)
    rig = load_glb(os.path.join(SRC, 'grab3d', slug + '-rigged.glb'))
    mesh = next(o for o in rig if o.type == 'MESH')
    arm = next(o for o in rig if o.type == 'ARMATURE')
    if len(mesh.data.loops) != loops:
        print(name, 'UV layouts differ, using the rigged file maps', loops, len(mesh.data.loops), flush=True)
        images = material_maps(mesh.data.materials[0])
    for o in full:
        bpy.data.objects.remove(o, do_unlink=True)
    clear_animation()
    arm.data.pose_position = 'REST'
    mesh.name = 'Body'; mesh.data.materials[0].name = name
    write_character(name, mesh, [arm], images, mobile)


def job_imitator():
    rigged_subject('Imitator', 'stylized-mannequin', 60000)


def job_unlit():
    rigged_subject('Unlit', 'human-muscles', 80000)


# ---------------------------------------------------------------- crawler
CRAWLER_BONES = [
    # name, parent, head (x, y, z) in Blender space (+X = creature's left, -Y = front, +Z = up)
    ('Hips', None, (0, 0.03, 1.28)),
    ('Spine02', 'Hips', (0, 0.03, 1.42)),
    ('Spine01', 'Spine02', (0, 0.02, 1.58)),
    ('Spine', 'Spine01', (0, 0.02, 1.74)),
    ('neck', 'Spine', (0, 0.03, 1.93)),
    ('Head', 'neck', (0, 0.0, 2.03)),
    ('head_end', 'Head', (0, -0.02, 2.2)),
    ('LeftShoulder', 'Spine', (0.06, 0.04, 1.88)),
    ('LeftArm', 'LeftShoulder', (0.21, 0.05, 1.86)),
    ('LeftForeArm', 'LeftArm', (0.33, 0.06, 1.50)),
    ('LeftHand', 'LeftForeArm', (0.40, 0.0, 1.17)),
    ('LeftHand_end', 'LeftHand', (0.42, -0.03, 0.9)),
    ('LeftUpLeg', 'Hips', (0.11, 0.03, 1.22)),
    ('LeftLeg', 'LeftUpLeg', (0.16, -0.03, 0.80)),
    ('LeftFoot', 'LeftLeg', (0.14, 0.08, 0.27)),
    ('LeftToeBase', 'LeftFoot', (0.14, -0.08, 0.04)),
    ('LeftToe_end', 'LeftToeBase', (0.14, -0.2, 0.02)),
]


def job_crawler():
    reset()
    objs = load_glb(os.path.join(SRC, 'grab3d', 'horror-monster.glb'))
    mesh = next(o for o in objs if o.type == 'MESH')
    images = material_maps(mesh.data.materials[0])
    mesh.name = 'Body'; mesh.data.materials[0].name = 'Crawler'
    activate(mesh)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    decimate(mesh, 300000)

    # watertight proxy for bone-heat skinning
    activate(mesh)
    bpy.ops.object.duplicate()
    proxy = bpy.context.active_object
    proxy.name = 'proxy'
    decimate(proxy, 60000)
    rm = proxy.modifiers.new('rm', 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = 0.016; rm.adaptivity = 0
    bpy.ops.object.modifier_apply(modifier=rm.name)
    print('proxy verts', len(proxy.data.vertices), flush=True)

    arm_data = bpy.data.armatures.new('Armature')
    arm = bpy.data.objects.new('Armature', arm_data)
    bpy.context.scene.collection.objects.link(arm)
    activate(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    spec = list(CRAWLER_BONES)
    for n, p, h in CRAWLER_BONES:
        if n.startswith('Left'):
            spec.append((n.replace('Left', 'Right'), p.replace('Left', 'Right') if p else None, (-h[0], h[1], h[2])))
    heads = {n: Vector(h) for n, p, h in spec}
    children = {}
    for n, p, h in spec:
        children.setdefault(p, []).append(n)
    for n, p, h in spec:
        if n.endswith('_end'):
            continue
        eb = arm_data.edit_bones.new(n)
        eb.head = heads[n]
        kids = children.get(n, [])
        main = next((k for k in kids if k.endswith('_end')), None) or next(
            (k for k in kids if k in ('Spine02', 'Spine01', 'Spine', 'neck', 'Head')), None) or (kids[0] if kids else None)
        eb.tail = heads[main] if main else heads[n] + Vector((0, 0, 0.1))
        if p:
            eb.parent = arm_data.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')

    bpy.ops.object.select_all(action='DESELECT')
    proxy.select_set(True); arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    weighted = sum(1 for v in proxy.data.vertices if len(v.groups) > 0)
    print('proxy weighted verts', weighted, 'of', len(proxy.data.vertices), 'groups', len(proxy.vertex_groups), flush=True)
    if weighted < len(proxy.data.vertices) * 0.9:
        raise RuntimeError('bone heat failed')

    for g in proxy.vertex_groups:
        mesh.vertex_groups.new(name=g.name)
    activate(mesh)
    dt = mesh.modifiers.new('dt', 'DATA_TRANSFER')
    dt.object = proxy; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
    dt.vert_mapping = 'POLYINTERP_NEAREST'; dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
    bpy.ops.object.datalayout_transfer(modifier=dt.name)
    bpy.ops.object.modifier_apply(modifier=dt.name)
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    mesh.parent = arm
    am = mesh.modifiers.new('Armature', 'ARMATURE'); am.object = arm
    bpy.data.objects.remove(proxy, do_unlink=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'Art', 'crawler_rig.blend'))
    write_character('Crawler', mesh, [arm], images, 90000)


# ---------------------------------------------------------------- gargoyle
def job_gargoyle():
    reset()
    objs = load_glb(os.path.join(SRC, 'grab3d', 'dragon.glb'))
    mesh = next(o for o in objs if o.type == 'MESH')
    images = material_maps(mesh.data.materials[0])
    mesh.name = 'Body'; mesh.data.materials[0].name = 'Gargoyle'
    activate(mesh)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    lo, hi = world_bounds([mesh])
    s = 1.32 / (hi[2] - lo[2])                      # statue height in metres
    mesh.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    decimate(mesh, 320000)
    write_character('Gargoyle', mesh, [], images, 80000)


# ---------------------------------------------------------------- props
def job_props():
    base = os.path.join(SRC, 'ph_models')
    for name in sorted(os.listdir(base)):
        reset()
        folder = os.path.join(base, name)
        bpy.ops.import_scene.gltf(filepath=os.path.join(folder, name + '.gltf'))
        meshes = [o for o in bpy.data.objects if o.type == 'MESH']
        out = os.path.join(DST, 'Props', name)
        os.makedirs(out, exist_ok=True)
        mats = {}
        for o in meshes:
            for m in o.data.materials:
                if not m or m.name in mats:
                    continue
                maps = material_maps(m)
                entry = {'blend': maps.get('blend', 'OPAQUE')}
                for key in ('base', 'normal', 'rough', 'emission'):
                    img = maps.get(key)
                    if img and img.filepath:
                        srcp = bpy.path.abspath(img.filepath)
                        if os.path.exists(srcp):
                            shutil.copy2(srcp, os.path.join(out, os.path.basename(srcp)))
                            entry[key] = os.path.basename(srcp)
                mats[m.name] = entry
        parts = []
        for o in meshes:
            lo, hi = world_bounds([o])
            parts.append({'name': o.name, 'min': lo, 'max': hi, 'tris': tri_count(o), 'materials': [m.name for m in o.data.materials if m]})
        export_fbx(os.path.join(out, name + '.fbx'), meshes + [o for o in bpy.data.objects if o.type == 'EMPTY'])
        json.dump({'materials': mats, 'parts': parts}, open(os.path.join(out, name + '.json'), 'w'), indent=1)
        print('prop', name, len(parts), 'parts', sum(p['tris'] for p in parts), 'tris', flush=True)


if __name__ == '__main__':
    for job in sys.argv[sys.argv.index('--') + 1:]:
        print('=== job', job, flush=True)
        globals()['job_' + job]()
    print('BUILD DONE', flush=True)
