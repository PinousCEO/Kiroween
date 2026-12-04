"""blender -b <watcher.blend> -P bl_eyes.py -- <out_prefix> [cx cz half]
Orthographic close-ups of the face (front and side) with a millimetre grid, to locate the eyes."""
import sys, os
import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
out = os.path.abspath(args[0])
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for n in ('Head', 'head_end', 'neck'):
    b = arm.data.bones.get(n)
    if b:
        print('BONE', n, tuple(round(v, 4) for v in (arm.matrix_world @ b.head_local)))
for o in bpy.data.objects:
    print('OBJ', o.type, o.name, tuple(round(v, 3) for v in o.scale))
head = arm.matrix_world @ arm.data.bones['Head'].head_local
top = arm.matrix_world @ arm.data.bones['head_end'].head_local
cx = float(args[1]) if len(args) > 1 else head.x
cz = float(args[2]) if len(args) > 2 else (head.z + top.z) * 0.5
half = float(args[3]) if len(args) > 3 else 0.14

scene = bpy.context.scene
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.light = 'STUDIO'
scene.display.shading.color_type = 'TEXTURE'
scene.render.resolution_x = scene.render.resolution_y = 1400
scene.render.film_transparent = False
cam_data = bpy.data.cameras.new('eyecam')
cam_data.type = 'ORTHO'
cam_data.ortho_scale = half * 2
cam = bpy.data.objects.new('eyecam', cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
for name, loc, rot in (('front', (cx, -3, cz), (1.5707963, 0, 0)), ('side', (-3, head.y - 0.06, cz), (1.5707963, 0, -1.5707963))):
    cam.location = loc
    cam.rotation_euler = rot
    scene.render.filepath = out + '_' + name + '.png'
    bpy.ops.render.render(write_still=True)
print('VIEW', cx, cz, half, 'side centre y', head.y - 0.06)
