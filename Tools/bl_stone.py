import os, sys, bpy
from mathutils import Vector
src, out = [os.path.abspath(p) for p in sys.argv[sys.argv.index('--') + 1:][:2]]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
lo, hi = Vector((1e9,)*3), Vector((-1e9,)*3)
for o in bpy.data.objects:
    if o.type=='MESH':
        for c in o.bound_box:
            w=o.matrix_world@Vector(c); lo=Vector(map(min,lo,w)); hi=Vector(map(max,hi,w))
print('BOUNDS',tuple(round(v,3) for v in lo),tuple(round(v,3) for v in hi))
s=bpy.context.scene; s.render.engine='BLENDER_WORKBENCH'
sh=s.display.shading; sh.light='STUDIO'; sh.color_type='SINGLE'; sh.single_color=(0.42,0.43,0.41); sh.show_cavity=True; sh.cavity_type='BOTH'; sh.curvature_ridge_factor=1.5; sh.curvature_valley_factor=2; sh.show_shadows=True
s.render.resolution_x=800; s.render.resolution_y=800
w=bpy.data.worlds.new('w'); s.world=w; w.color=(0.015,0.015,0.015)
c=(lo+hi)*.5; size=max(hi-lo)
cd=bpy.data.cameras.new('c'); cd.lens=50; cam=bpy.data.objects.new('c',cd); s.collection.objects.link(cam); s.camera=cam
for name,d in(('a',Vector((0.35,-1,0.12))),('b',Vector((-0.9,-0.6,0.25))),('c',Vector((0,-1,-0.05)))):
    cam.location=c+d.normalized()*size*1.9
    cam.rotation_euler=(c-cam.location).to_track_quat('-Z','Y').to_euler()
    s.render.filepath='%s_%s.png'%(out,name); bpy.ops.render.render(write_still=True)
