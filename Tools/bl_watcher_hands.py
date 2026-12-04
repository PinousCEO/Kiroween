"""Add articulated fingers to the existing Watcher scan before either FBX is exported."""
import math

import bpy
from mathutils import Vector


# Metres in watcher.blend, from knuckle to tip. Both hands share mirrored topology.
DIGITS = {
    'Index':  [(0.513, -.081, .896), (.518, -.086, .854), (.504, -.088, .825), (.490, -.088, .803)],
    'Middle': [(0.522, -.057, .896), (.523, -.060, .850), (.506, -.063, .817), (.492, -.065, .791)],
    'Ring':   [(0.525, -.034, .894), (.525, -.038, .850), (.510, -.040, .820), (.495, -.041, .796)],
    'Little': [(0.522, -.009, .890), (.522, -.014, .855), (.512, -.016, .832), (.497, -.017, .813)],
    'Thumb':  [(0.469, -.056, .945), (.463, -.084, .907), (.462, -.094, .881), (.461, -.101, .857)],
}


def rig_hands(mesh, arm):
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    inv = arm.matrix_world.inverted()
    for side, sign in [('Left', 1), ('Right', -1)]:
        for digit, points in DIGITS.items():
            parent = arm.data.edit_bones[side + 'Hand']
            for j in range(3):
                bone = arm.data.edit_bones.new(side + digit + str(j + 1))
                a, b = points[j:j + 2]
                bone.head = inv @ Vector((sign * a[0], a[1], a[2]))
                bone.tail = inv @ Vector((sign * b[0], b[1], b[2]))
                bone.parent = parent
                bone.use_connect = j > 0
                parent = bone
    bpy.ops.object.mode_set(mode='OBJECT')

    for side, sign in [('Left', 1), ('Right', -1)]:
        hand = mesh.vertex_groups[side + 'Hand']
        groups = {d: [mesh.vertex_groups.new(name=side + d + str(i + 1)) for i in range(3)] for d in DIGITS}
        # Select a digit by distance to its three-segment centreline. Blend through each
        # flexion crease and leave the original armature's forearm/wrist weights intact.
        chains = {d: [Vector(p) for p in pts] for d, pts in DIGITS.items()}
        for v in mesh.data.vertices:
            weight = next((g.weight for g in v.groups if g.group == hand.index), 0)
            if weight < .001:
                continue
            p = mesh.matrix_world @ v.co
            p.x *= sign
            if p.z > .955:
                continue
            best_distance = math.inf
            for digit, pts in chains.items():
                for j, (a, b) in enumerate(zip(pts, pts[1:])):
                    axis = b - a
                    u = (p - a).dot(axis) / axis.length_squared
                    closest = a + axis * min(1, max(0, u))
                    distance = (p - closest).length_squared
                    if distance < best_distance:
                        best_distance = distance
                        best_digit, progress = digit, j + u
            # Smoothly hand the skin over from palm to proximal bone and across both joints.
            u = min(3, max(0, progress + .5))
            j = int(u)
            b = u - j
            b = b * b * (3 - 2 * b)
            influences = [hand] + groups[best_digit]
            hand.remove([v.index])
            influences[j].add([v.index], weight * (1 - b), 'REPLACE')
            if b > 0 and j < 3:
                influences[j + 1].add([v.index], weight * b, 'REPLACE')
