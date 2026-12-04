"""Build the interview subject from the Infinite-Realities scan and Rocketbox Adult 07.

Run under the project's Blender 4.2. The scan was captured with closed eyelids.
Split along the photographed lid margins so opening the lids exposes the actual
rigged eyes. The untouched scan provides the closed shape for blinking.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from bl_build import activate, clear_animation, reset

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'Art/src/interview_man'
OUTPUT = ROOT / 'BlackGate/Assets/BlackGate/Art/Characters'
EYE_X = (-0.03236, 0.03236)
SCAN_CENTRES = (-0.805, 0.526)
SCALE = (EYE_X[1] - EYE_X[0]) / (SCAN_CENTRES[1] - SCAN_CENTRES[0])


def only_faces(obj, keep):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.delete(bm, geom=[face for face in bm.faces if not keep(face)], context='FACES')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def material(obj, name):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for face in obj.data.polygons:
        face.material_index = 0
        face.use_smooth = True


def smooth(obj, levels):
    if not levels:
        return
    activate(obj)
    modifier = obj.modifiers.new('Silhouette subdivision', 'SUBSURF')
    modifier.levels = levels
    while obj.modifiers[0] != modifier:
        bpy.ops.object.modifier_move_up(modifier=modifier.name)
    bpy.ops.object.modifier_apply(modifier=modifier.name)


def iris_centres(eyes):
    """Find the centre of the photographic pupil on each actual eyeball."""
    mesh = eyes.data
    mesh.calc_loop_triangles()
    uv = mesh.uv_layers.active.data
    centres = {}
    for tri in mesh.loop_triangles:
        a, b, c = [uv[i].uv for i in tri.loops]
        ab, ac, ap = b-a, c-a, Vector((0.5, 0.5))-a
        det = ab.cross(ac)
        if abs(det) < 1e-8:
            continue
        v, w = ap.cross(ac)/det, ab.cross(ap)/det
        if min(v, w, 1-v-w) < -1e-5:
            continue
        p, q, r = [mesh.vertices[i].co for i in tri.vertices]
        at = eyes.matrix_world @ (p*(1-v-w) + q*v + r*w)
        centres['Left' if at.x > 0 else 'Right'] = at
    if len(centres) != 2:
        raise ValueError('Both eye surfaces must contain the photographed pupil.')
    return centres


def rig_body(mobile):
    bpy.ops.import_scene.fbx(filepath=str(SOURCE/'rocketbox/Export/Male_Adult_07.fbx'))
    body = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
    arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
    clear_animation()
    arm.data.pose_position = 'REST'
    eye_groups = {body.vertex_groups['Bip01 ' + s].index for s in ('LEye', 'REye')}
    ocular = {v.index for v in body.data.vertices if any(g.group in eye_groups and g.weight > 0.8 for g in v.groups)}
    eyes = body.copy()
    eyes.data = body.data.copy()
    bpy.context.collection.objects.link(eyes)
    only_faces(eyes, lambda f: all(v.index in ocular for v in f.verts))
    only_faces(body, lambda f: f.material_index == 0)
    body.name = 'Jacket, shirt and denim'
    eyes.name = 'Photographic irises'
    material(body, 'InterviewerBody')
    material(eyes, 'InterviewerEyes')
    # Crop the eye island out of the source atlas; the same UV transform is used in interviewer_maps.py.
    for loop in eyes.data.uv_layers.active.data:
        x, y = loop.uv
        loop.uv = ((x * 2048 - 408) / 264, (y * 2048 - 8) / 264)
    pupils = iris_centres(eyes)

    names = {'Pelvis': 'Hips', 'Spine': 'Spine02', 'Spine1': 'Spine01', 'Spine2': 'Spine',
             'Neck': 'neck', 'Head': 'Head', 'LEye': 'EyeLeft', 'REye': 'EyeRight'}
    for short, side in [('L', 'Left'), ('R', 'Right')]:
        for src, dst in [('Clavicle', 'Shoulder'), ('UpperArm', 'Arm'), ('Forearm', 'ForeArm'), ('Hand', 'Hand'),
                         ('Thigh', 'UpLeg'), ('Calf', 'Leg'), ('Foot', 'Foot'), ('Toe0', 'ToeBase')]:
            names[short + ' ' + src] = side + dst
        for digit, label in enumerate(['Thumb', 'Index', 'Middle', 'Ring', 'Little']):
            for j, suffix in enumerate(['', '1', '2']):
                names[f'{short} Finger{digit}{suffix}'] = side + label + str(j + 1)
    for src, dst in names.items():
        old = 'Bip01 ' + src
        arm.data.bones[old].name = dst
        for obj in (body, eyes):
            group = obj.vertex_groups.get(old)
            if group:
                group.name = dst
    activate(arm)
    bpy.ops.object.mode_set(mode='EDIT')
    bones = arm.data.edit_bones
    for side in ('Left', 'Right'):
        bones[side+'Shoulder'].parent = bones['Spine']
        bones[side+'UpLeg'].parent = bones['Hips']
    inv = arm.matrix_world.inverted()
    for side, point in pupils.items():
        b = bones.new('Iris' + side)
        b.head = inv @ point
        b.tail = inv @ (point + Vector((0, -0.004, 0)))
        b.parent = bones['Eye' + side]
    for name, pt in [('head_end', (0, 0, 1.800)), ('headfront', (0, -0.142, 1.681))]:
        b = bones.new(name)
        b.head = inv @ Vector(pt)
        b.tail = inv @ (Vector(pt) + Vector((0, 0, 0.006)))
        b.parent = bones['Head']
    bpy.ops.object.mode_set(mode='OBJECT')
    # Arm and wrist rest distances are identical between the two densities.
    smooth(body, 1 if mobile else 2)
    smooth(eyes, 1)
    cols = body.data.color_attributes.new('Contact', 'BYTE_COLOR', 'POINT')
    groups = {g.index: g.name for g in body.vertex_groups}
    for v in body.data.vertices:
        hand = sum(g.weight for g in v.groups if any(part in groups[g.group] for part in ('Hand','Index','Thumb','Middle','Ring','Little')))
        cols.data[v.index].color = (min(hand, 1), 0, 0, 1)
    return arm, body, eyes


def seam(x, cx):
    u = (x - cx) / 0.275
    toward_nose = u if cx < 0 else -u
    return 1.617 + 0.059 * min(u*u, 2.0) + 0.021 * max(-1, min(1, toward_nose))


def skin_point(p, cx, upper):
    x, y, z = p
    side = 0 if cx < 0 else 1
    point = Vector(((x - SCAN_CENTRES[side])*SCALE + EYE_X[side], y*SCALE - 0.0193, 1.684 + (z-1.617)*SCALE))
    # Taper the bust inside the shirt collar and blend its weights into the shoulders.
    taper = max(0, min(1, (1.551 - point.z) / 0.061))
    if taper:
        radius = math.hypot(point.x/.061, (point.y-.001)/.064)
        if radius > 1:
            factor = 1 - taper * (1 - 1/radius)
            point.x *= factor
            point.y = .001 + (point.y-.001)*factor
    closed = point.copy()
    u = abs((x-cx)/0.275)
    if y < -1.35 and u < 1:
        dz = z - seam(x,cx)
        fold = (1-u*u)**0.72 * math.exp(-(dz/(0.265 if upper else 0.19))**2)
        point.z += (0.0052 if upper else -0.0017)*fold
        # Both lid margins ride the outside of the hemispherical eye.
    for pt in (point, closed):
        if y > -1.35:
            continue
        ds = (pt.x-EYE_X[side])**2 + (pt.z-1.6861)**2
        if ds < 0.0175**2:
            pt.y = min(pt.y, -0.0945-math.sqrt(0.0175**2-ds)-0.0006)
    return point, closed


def clip_lid(poly, cx, upper):
    out = []
    for i, a in enumerate(poly):
        b = poly[(i+1) % len(poly)]
        da = a[0].z-seam(a[0].x,cx)
        db = b[0].z-seam(b[0].x,cx)
        if (da >= 0) == upper:
            out.append(a)
        if (da >= 0) != (db >= 0):
            t = da/(da-db)
            co = a[0].lerp(b[0],t)
            co.z = seam(co.x,cx)
            out.append((co, a[1].lerp(b[1],t)))
    return out


def scan_face(arm, mobile):
    bpy.ops.import_scene.gltf(filepath=str(SOURCE/'infinite/LeePerrySmith.glb'))
    src = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name.startswith('LeePerrySmith'))
    smooth(src, 0 if mobile else 1)
    src.data.calc_loop_triangles()
    surface = BVHTree.FromPolygons([v.co for v in src.data.vertices],
                                   [t.vertices[:] for t in src.data.loop_triangles], all_triangles=True)
    layer = src.data.uv_layers.active.data
    coords, blink, faces, uv_faces, lookup = [], [], [], [], {}
    def emit(poly, cx, upper):
        idx, uv = [], []
        for co, tex in poly:
            point, shut = skin_point(co,cx,upper)
            key = tuple(round(v, 6) for v in point)
            if key not in lookup:
                lookup[key] = len(coords)
                coords.append(point)
                blink.append(shut)
            idx.append(lookup[key]); uv.append((tex.x,1-tex.y))
        if len(set(idx)) == len(idx) and len(idx)>=3:
            faces.append(idx); uv_faces.append(uv)
    for tri in src.data.loop_triangles:
        poly = [(src.data.vertices[i].co, layer[j].uv) for i,j in zip(tri.vertices,tri.loops)]
        centre = sum((p[0] for p in poly),Vector()) / 3
        if centre.z < -2.42:
            continue
        cx = min(SCAN_CENTRES,key=lambda x: abs(x-centre.x))
        if centre.y < -0.85 and abs(centre.x-cx)<.59 and abs(centre.z-1.617)<.44:
            # The scan contains the folded inner lining as well as the visible lids.
            # Moving all of those layers onto the globe makes them intersect and flicker.
            front, _, _, _ = surface.ray_cast(Vector((centre.x, -5, centre.z)), Vector((0, 1, 0)))
            if front is not None and centre.y-front.y > .043:
                continue
        if centre.y < -1.36 and abs(centre.x-cx)<.55 and abs(centre.z-1.617)<.37:
            emit(clip_lid(poly,cx,True),cx,True)
            emit(clip_lid(poly,cx,False),cx,False)
        else:
            emit(poly,cx,centre.z>=seam(centre.x,cx))
    bpy.data.objects.remove(src,do_unlink=True)
    mesh = bpy.data.meshes.new('Infinite head with articulated lids')
    mesh.from_pydata(coords,[],faces)
    mesh.update()
    face = bpy.data.objects.new('Interview face scan',mesh)
    bpy.context.collection.objects.link(face)
    uv = mesh.uv_layers.new(name='Scan')
    for poly, values in zip(mesh.polygons,uv_faces):
        for loop,tex in zip(poly.loop_indices,values): uv.data[loop].uv=tex
    material(face,'InterviewerFace')
    face.shape_key_add(name='Basis')
    closed = face.shape_key_add(name='Blink')
    brow = face.shape_key_add(name='Question')
    head = face.vertex_groups.new(name='Head')
    neck = face.vertex_groups.new(name='neck')
    chest = face.vertex_groups.new(name='Spine')
    for i,p in enumerate(coords):
        closed.data[i].co = blink[i]
        # Lift the inner brow and draw the lower lip in slightly as the subject forms his question.
        if p.y < -0.066:
            arch = math.exp(-((abs(p.x)-.022)/.021)**2-((p.z-1.703)/.009)**2)
            lip = math.exp(-(p.x/.021)**2-((p.z-1.623)/.007)**2)
            brow.data[i].co += Vector((0,.0012*lip,.0024*arch-.0019*lip))
        h=max(0,min(1,(p.z-1.530)/.066))
        c=max(0,min(1,(1.527-p.z)/.028))*(1-h)
        for group,wt in ((head,h),(chest,c),(neck,1-h-c)):
            if wt>0: group.add([i],wt,'REPLACE')
    col = mesh.color_attributes.new('Contact','BYTE_COLOR','POINT')
    for v in col.data: v.color=(0,1,0,1)
    face.parent=arm
    face.matrix_parent_inverse=arm.matrix_world.inverted()
    mod=face.modifiers.new('Skin','ARMATURE'); mod.object=arm
    return face


def build(mobile):
    reset()
    arm,body,eyes=rig_body(mobile)
    face=scan_face(arm,mobile)
    arm.data.pose_position='POSE'
    activate(arm)
    objects=[arm,body,face,eyes]
    # FBX's modifier evaluation discards shape keys. All geometric subdivision was already applied.
    for o in objects: o.select_set(True)
    target=OUTPUT/('Interviewer_mobile.fbx' if mobile else 'Interviewer.fbx')
    bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH','ARMATURE'},
        use_mesh_modifiers=False,bake_anim=False,add_leaf_bones=False,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',path_mode='STRIP',colors_type='LINEAR')
    tris=sum(sum(len(f.vertices)-2 for f in o.data.polygons) for o in objects if o.type=='MESH')
    print(f'CAST {target.name} {tris} triangles; {len(face.data.shape_keys.key_blocks)-1} facial shapes',flush=True)


if __name__=='__main__':
    build(False)
    build(True)
