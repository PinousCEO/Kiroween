"""blender -b <watcher.blend> -P bl_weights.py : skin weights of the head mesh at a few heights of the face."""
import bpy
from mathutils import Vector

for obj in [o for o in bpy.data.objects if o.type == 'MESH']:
    names = [g.name for g in obj.vertex_groups]
    print('MESH', obj.name, len(obj.data.vertices), 'groups', names)
    mw = obj.matrix_world
    probes = {'eye': Vector((0.0336, -0.05, 1.679)), 'forehead': Vector((0.0, -0.05, 1.74)), 'chin': Vector((0.0, -0.04, 1.57)), 'jaw': Vector((0.06, 0.0, 1.60)), 'nape': Vector((0.0, 0.10, 1.58))}
    for label, p in probes.items():
        best = min(obj.data.vertices, key=lambda v: ((mw @ v.co) - p).length)
        d = ((mw @ best.co) - p).length
        if d > 0.03:
            continue
        print('  %-9s dist %.3f' % (label, d), sorted(((names[g.group], round(g.weight, 3)) for g in best.groups if g.weight > 0.005), key=lambda x: -x[1]))
