import os, sys, bpy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bl_build as B
B.reset()
full = B.load_glb(os.path.join(B.SRC, 'grab3d', 'man-base-character.glb'))
mesh = next(o for o in full if o.type == 'MESH')
maps = B.material_maps(mesh.data.materials[0])
for k, img in maps.items():
    if k == 'blend' or (k == 'metal' and maps.get('rough') is img): continue
    B.save_image(img, os.path.join(B.ROOT, 'Art', 'preview', 'man4k_%s.png' % k))
    print('saved', k, tuple(img.size))
