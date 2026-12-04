"""Rig the supplied Tripo T-pose for the monitor-space IK player. Run in Blender 4.2."""
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Model/tripo_convert_e65e84d5-cfd7-4e46-bd3b-b9124a001b49"
ART = ROOT / "BlackGate/Assets/BlackGate/Art/Characters"


def ramp(a, b, value):
    t = np.clip((value - a) / (b - a), 0, 1)
    return t*t*(3-2*t)


def jacket_weights(points, names, original):
    """Use broad, continuous transitions through the cloth, including across UV seams."""
    x, _, z = points.T
    width = np.abs(x)
    original /= original.sum(axis=1, keepdims=True)
    cloth = np.zeros_like(original)
    # Diagonal armscye from the shoulder cap to the underarm. Cloth below
    # the armpit belongs to the torso even when close to the resting arm.
    seam = np.clip(.20 - .36*(z-1.40), .14, .26)
    sleeve = ramp(seam-.045, seam+.065, width)*ramp(1.235, 1.33, z)
    sleeve *= 1-ramp(1.54, 1.59, z)
    clavicle = .55*ramp(.035,.16,width)*ramp(1.30,1.47,z)*(1-ramp(1.49,1.565,z))
    torso = (1-sleeve)*(1-clavicle)
    spine = [ramp(a,b,z) for a,b in [(0.93,1.10),(1.06,1.23),(1.19,1.37)]]
    for name, w in zip(['Hips','Spine02','Spine01','Spine'],
                        [1-spine[0], spine[0]-spine[1], spine[1]-spine[2], spine[2]]):
        cloth[:,names.index(name)] = w*torso
    elbow = ramp(.365,.55,width)
    wrist = ramp(.681,.755,width)
    for side,mask in [('Left',x>=0),('Right',x<0)]:
        for name,w in [('Shoulder',(1-sleeve)*clavicle),('Arm',sleeve*(1-elbow)),
                       ('ForeArm',sleeve*(elbow-wrist)),('Hand',sleeve*wrist)]:
            cloth[:,names.index(side+name)] = mask*w
    coverage = ramp(.815,.94,z)*(1-ramp(1.49,1.58,z))
    # Preserve the fitted finger and facial weights outside the garment.
    coverage = np.maximum(coverage, sleeve*ramp(.23,.33,width))
    coverage *= 1-ramp(.727,.767,width)
    fitted = original*(1-coverage[:,None]) + cloth*coverage[:,None]
    # The Tripo scan is one continuous surface. Distance to the neck bone alone
    # also picks up the raised lapels. Keep the throat mobile inside the collar
    # and transfer the surrounding jacket's head/neck weights back to the chest.
    y = points[:,1]
    radius = np.hypot(x/.078, np.maximum(0, y+.010)/.092)
    throat = (1-ramp(.65,1,radius))*ramp(1.47,1.53,z)
    face = ramp(1.565,1.60,z)
    mobile = np.maximum(throat, face)
    for joint in ('neck','Head'):
        j = names.index(joint)
        displaced = fitted[:,j]*(1-mobile)
        fitted[:,j] -= displaced
        fitted[:,names.index('Spine')] += displaced
    return fitted


def garment_shapes(skin, points):
    """Local sleeve volume and front hem clearance, sampled by joint flexion in Unity."""
    for side,sign in [('Left',1),('Right',-1)]:
        elbow = skin.shape_key_add(name='Sleeve'+side)
        hem = skin.shape_key_add(name='Hem'+side)
        for i,(x,y,z) in enumerate(points):
            lateral = sign*x
            if .32<lateral<.59 and 1.28<z<1.55:
                d=(lateral-.454)/.079
                radius=np.array([y-.049,z-1.413])
                # Rounded outer envelope with shallow compression pleats.
                gain=np.exp(-2*d*d)*(.095+.060*np.cos(8*d + 4*radius[0]))
                elbow.data[i].co.y += gain*radius[0]
                elbow.data[i].co.z += gain*radius[1]
            if -.05<lateral<.30 and .80<z<1.10 and y<.02:
                influence = (ramp(-.045,.055,lateral)*(1-ramp(.20,.30,lateral))
                             *ramp(.80,.875,z)*(1-ramp(.93,1.10,z))*(1-ramp(-.10,.02,y)))
                hem.data[i].co.y -= .024*influence
                hem.data[i].co.z += .034*influence

    # The open coat tails can trail forward or backward independently of the hips.
    # Displace only the outer side of the torso so neither shape crosses the body.
    for name, direction in [('Front',-1),('Back',1)]:
        tail = skin.shape_key_add(name='CoatTail'+name)
        for i,(x,y,z) in enumerate(points):
            if .815<z<1.15 and direction*y>.045:
                panel = ramp(.04,.115,direction*y)*(1-ramp(.95,1.15,z))*ramp(.815,.88,z)
                if direction<0:
                    panel *= ramp(.055,.115,abs(x))
                tail.data[i].co.y += direction*.038*panel
                tail.data[i].co.z += .011*panel


def build(mobile):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(SOURCE / (SOURCE.name + ".fbx")), use_image_search=False)
    skin, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    mesh = skin.data
    height = max((skin.matrix_world @ v.co).z for v in mesh.vertices)
    mesh.transform(Matrix.Scale(1.8 / height, 4) @ skin.matrix_world)
    skin.matrix_world = Matrix.Identity(4)
    skin.name = "Tripo civilian"
    mesh.materials.clear()
    mesh.materials.append(bpy.data.materials.new("TripoCivilian"))
    bpy.context.view_layer.objects.active = skin
    rest_points = np.array([tuple(v.co) for v in mesh.vertices])
    if mobile:
        mod = skin.modifiers.new("Mobile mesh", 'DECIMATE')
        mod.ratio = .50
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Densify only the photographed lids so the eye movement does not drag the cheek.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    eye_edges = [e for e in bm.edges if all(abs(v.co.x)<.062 and v.co.y<-.07
                  and 1.651<v.co.z<1.697 for v in e.verts)]
    bmesh.ops.subdivide_edges(bm, edges=eye_edges, cuts=2, use_grid_fill=True)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    P = np.array([tuple(v.co) for v in mesh.vertices])
    arm = bpy.data.armatures.new("Civilian T-pose")
    rig = bpy.data.objects.new("Interview skeleton", arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    weights = {}
    def bone(name, a, b, parent=None, deform=True):
        joint = arm.edit_bones.new(name)
        joint.head, joint.tail = a, b
        if parent:
            joint.parent = arm.edit_bones[parent]
        joint.use_deform = deform
        if deform:
            # Smooth distance to the interior of each bone, allowing adjacent bones
            # to share the joint. Thin fingers need a shorter falloff than the trunk.
            v = np.asarray(b)-a
            along = np.clip(((P-a)@v)/(v@v), .12, .88)
            delta = P-a-along[:,None]*v
            d2 = (delta*delta).sum(axis=1)
            pad = .006 if np.abs(a[0])>.7 else .035
            weights[name] = (d2 + pad*pad)**-2.7
    spine = [(0,.025,.9),(0,.026,1.045),(0,.032,1.18),(0,.035,1.30),
             (0,.026,1.49),(0,-.015,1.565),(0,-.016,1.80)]
    names = ['Hips','Spine02','Spine01','Spine','neck','Head']
    for i,name in enumerate(names):
        bone(name,spine[i],spine[i+1],names[i-1] if i else None)
    bone('head_end',spine[-1],(0,-.016,1.81),'Head',False)
    for sign,side in [(1,'Left'),(-1,'Right')]:
        def chain(labels, points, parent):
            pts=[(sign*x,y,z) for x,y,z in points]
            for i,label in enumerate(labels):
                bone(side+label,pts[i],pts[i+1],parent)
                parent=side+label
        chain(['Shoulder','Arm','ForeArm','Hand'],
              [(.048,.033,1.435),(.188,.04,1.44),(.454,.049,1.413),(.709,.045,1.401),(.805,.040,1.411)],'Spine')
        chain(['UpLeg','Leg','Foot','ToeBase'],
              [(.105,.032,.91),(.112,.018,.476),(.125,.06,.105),(.129,-.096,.043),(.13,-.165,.036)],'Hips')
        for digit,x,z,ex,ez in [('Thumb',.75,1.437,.805,1.512),('Index',.804,1.45,.897,1.451),
                                ('Middle',.805,1.424,.911,1.422),('Ring',.800,1.40,.898,1.392),
                                ('Little',.79,1.381,.872,1.355)]:
            # Fit the four finger axes to the actual mesh on each hand.
            pts=[]
            for t in (0,.43,.73,1):
                px,pz=x+(ex-x)*t,z+(ez-z)*t
                around=rest_points[(abs(rest_points[:,0]-sign*px)<.011)&(abs(rest_points[:,2]-pz)<.013)]
                py=float(np.median(around[:,1])) if len(around) else .036
                pts.append((px,py,pz))
            chain([digit+str(i) for i in (1,2,3)],pts,side+'Hand')
        x=.032 if sign==1 else -.036
        z=1.670
        # Same rest coordinates for both LODs. The source has its pupils in its face atlas.
        y=-.115
        bone('Eye'+side,(x,y+.012,z),(x,y,z),'Head')
        bone('Iris'+side,(x,y,z),(x,y-.004,z),'Eye'+side,False)
        weights.pop('Eye'+side)
    bpy.ops.object.mode_set(mode='OBJECT')

    names=list(weights)
    W=np.array([weights[k] for k in names]).T
    for j,name in enumerate(names):
        if name.startswith(('Left','Right')):
            sign=1 if name.startswith('Left') else -1
            W[P[:,0]*sign<0,j]=0
    W=jacket_weights(P,names,W)
    order=np.argsort(W,axis=1)[:,-4:]
    vals=np.take_along_axis(W,order,axis=1)
    vals/=vals.sum(axis=1)[:,None]
    groups={k:skin.vertex_groups.new(name=k) for k in names+['EyeLeft','EyeRight']}
    skin.shape_key_add(name='Basis')
    blink=skin.shape_key_add(name='Blink')
    ask=skin.shape_key_add(name='Question')
    for i,(x,y,z) in enumerate(P):
        eye='EyeLeft' if x>=0 else 'EyeRight'
        dx=x-(.032 if x>=0 else -.036)
        dz=z-1.670
        on_eye=np.exp(-((dx/.012)**2+(dz/.006)**2)**2) if y<-.085 else 0
        factors={names[k]:wt for k,wt in zip(order[i],vals[i])}
        if on_eye>.001:
            factors={'Head':1-on_eye,eye:on_eye}
        for name,wt in factors.items():
            if wt>.00001: groups[name].add([i],wt,'REPLACE')
        if y<-.075 and abs(dx)<.032:
            blink.data[i].co.z-=dz*.91*np.exp(-(dx/.016)**4-(dz/.013)**4)
            ask.data[i].co.z+=.0035*np.exp(-(dx/.023)**2-((dz-.019)/.009)**2)
    garment_shapes(skin,P)
    colors=mesh.color_attributes.new('Contact','BYTE_COLOR','POINT')
    for i,(x,y,z) in enumerate(P):
        colors.data[i].color=(min(1,max(0,(abs(x)-.70)/.04)),float(z>1.56),0,1)
    skin.parent=rig
    mod=skin.modifiers.new("Interview skin",'ARMATURE')
    mod.object=rig
    bpy.ops.object.select_all(action='DESELECT')
    for o in (skin,rig): o.select_set(True)
    filename='InterviewerTripo'+('_mobile' if mobile else '')+'.fbx'
    bpy.ops.export_scene.fbx(filepath=str(ART/filename),use_selection=True,use_mesh_modifiers=False,
        bake_anim=False,add_leaf_bones=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP',
        apply_scale_options='FBX_SCALE_UNITS',colors_type='LINEAR')
    print(filename,len(mesh.polygons),'faces',len(arm.bones),'bones')


if __name__=='__main__':
    build(False)
    build(True)
