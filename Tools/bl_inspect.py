"""blender -b -P bl_inspect.py -- <in.glb> <out_prefix>
Prints rig / mesh facts and renders front, side and three-quarter previews."""
import math
import sys

import bpy
from mathutils import Vector

import os
src, out = [os.path.abspath(p) for p in sys.argv[sys.argv.index('--') + 1:][:2]]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.name.startswith('Icosphere'):
        bpy.data.objects.remove(o, do_unlink=True)

lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
for o in bpy.data.objects:
    if o.type == 'MESH':
        me = o.data
        print('MESH', o.name, 'verts', len(me.vertices), 'tris', sum(len(p.vertices) - 2 for p in me.polygons),
              'mats', [m.name for m in me.materials], 'vgroups', len(o.vertex_groups), 'shapekeys', bool(me.shape_keys))
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    if o.type == 'ARMATURE':
        print('ARMATURE', o.name, 'bones', len(o.data.bones), 'scale', tuple(o.scale))
        for b in o.data.bones:
            h = o.matrix_world @ b.head_local
            t = o.matrix_world @ b.tail_local
            print('  BONE %-22s parent=%-18s head=(%.3f %.3f %.3f) tail=(%.3f %.3f %.3f)' % (
                b.name, b.parent.name if b.parent else '-', h.x, h.y, h.z, t.x, t.y, t.z))
print('BOUNDS', tuple(round(v, 3) for v in lo), tuple(round(v, 3) for v in hi))
for img in bpy.data.images:
    print('IMAGE', img.name, tuple(img.size))
for a in bpy.data.actions:
    print('ACTION', a.name, tuple(a.frame_range))

scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.display.shading.color_type = 'TEXTURE'
scene.render.resolution_x = 700
scene.render.resolution_y = 900
scene.render.film_transparent = False
world = bpy.data.worlds.new('w'); scene.world = world
world.color = (0.02, 0.02, 0.02)
center = (lo + hi) * 0.5
size = max(hi - lo)
cam_data = bpy.data.cameras.new('cam'); cam_data.type = 'ORTHO'; cam_data.ortho_scale = size * 1.12
cam = bpy.data.objects.new('cam', cam_data); scene.collection.objects.link(cam); scene.camera = cam
for name, direction in (('front', Vector((0, -1, 0))), ('side', Vector((1, 0, 0))), ('q', Vector((0.7, -0.7, 0.25)))):
    cam.location = center + direction.normalized() * size * 3
    cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = '%s_%s.png' % (out, name)
    bpy.ops.render.render(write_still=True)
# close-up of the head region (top 16 % of the height)
cam_data.ortho_scale = size * 0.2
head = Vector((center.x, center.y, hi.z - size * 0.08))
cam.location = head + Vector((0.25, -1, 0.05)).normalized() * size * 3
cam.rotation_euler = (head - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = out + '_face.png'
bpy.ops.render.render(write_still=True)
