"""blender -b -P bl_ortho.py -- <in.glb> <out_prefix>
Orthographic front (+X right, +Z up, seen from -Y) and side (seen from +X: -Y right... drawn with +Y to the right) views.
Writes <out>_front.png / <out>_side.png / <out>_top.png plus <out>.txt with the pixel mapping so a grid can be drawn."""
import os
import sys

import bpy
from mathutils import Vector

src, out = [os.path.abspath(p) for p in sys.argv[sys.argv.index('--') + 1:][:2]]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.data.objects):
    if o.name.startswith('Icosphere'):
        bpy.data.objects.remove(o, do_unlink=True)
lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
for o in bpy.data.objects:
    if o.type == 'MESH':
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
s = bpy.context.scene
s.render.engine = 'BLENDER_WORKBENCH'
sh = s.display.shading
sh.light = 'STUDIO'; sh.color_type = 'SINGLE'; sh.single_color = (0.55, 0.55, 0.52); sh.show_cavity = True
R = 1400
s.render.resolution_x = R; s.render.resolution_y = R
w = bpy.data.worlds.new('w'); s.world = w; w.color = (0.02, 0.02, 0.02)
c = (lo + hi) * .5
size = max(hi - lo) * 1.06
cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = size
cam = bpy.data.objects.new('c', cd); s.collection.objects.link(cam); s.camera = cam
views = {
    'front': (Vector((0, -1, 0)), 'x', 'z'),   # image right = +X, up = +Z
    'side': (Vector((-1, 0, 0)), 'y', 'z'),    # seen from -X: image right = -Y ... recorded below
    'top': (Vector((0, 0, 1)), 'x', 'y'),
}
with open(out + '.txt', 'w') as f:
    f.write('center %f %f %f\nsize %f\nres %d\n' % (c.x, c.y, c.z, size, R))
for name, (d, _, _) in views.items():
    cam.location = c + d * size * 3
    up = 'Y'
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', up).to_euler()
    s.render.filepath = '%s_%s.png' % (out, name)
    bpy.ops.render.render(write_still=True)
    # report where world axes land in the image
    from bpy_extras.object_utils import world_to_camera_view
    bpy.context.view_layer.update()
    p0 = world_to_camera_view(s, cam, c)
    px = world_to_camera_view(s, cam, c + Vector((1, 0, 0)))
    py = world_to_camera_view(s, cam, c + Vector((0, 1, 0)))
    pz = world_to_camera_view(s, cam, c + Vector((0, 0, 1)))
    with open(out + '.txt', 'a') as f:
        f.write('%s o %f %f x %f %f y %f %f z %f %f\n' % (name, p0.x, p0.y, px.x - p0.x, px.y - p0.y, py.x - p0.x, py.y - p0.y, pz.x - p0.x, pz.y - p0.y))
