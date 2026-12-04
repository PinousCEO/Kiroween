"""blender -b <watcher.blend> -P bl_eyeprobe.py : depth of the face surface over each eye opening, by ray casts."""
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
head_bone = arm.matrix_world @ arm.data.bones['Head'].head_local
obj = bpy.data.objects['Head']
dg = bpy.context.evaluated_depsgraph_get()
tree = BVHTree.FromObject(obj, dg)
inv = obj.matrix_world.inverted()
print('HEADBONE', tuple(round(v, 4) for v in head_bone), 'verts', len(obj.data.vertices))
for cx in (-0.033, 0.0336):
    print('EYE x=%.4f' % cx)
    for dz in (9, 6, 3, 0, -3, -6, -9):
        row = []
        for dx in (-18, -14, -10, -6, -3, 0, 3, 6, 10, 14, 18):
            o = inv @ Vector((cx + dx / 1000, -1.0, 1.6792 + dz / 1000))
            hit = tree.ray_cast(o, (inv.to_3x3() @ Vector((0, 1, 0))).normalized())
            if hit[0] is None:
                row.append('  -- ')
            else:
                w = obj.matrix_world @ hit[0]
                row.append('%5.1f' % (-(w.y - head_bone.y) * 1000))
        print('  dz=%3d  ' % dz + ' '.join(row))
