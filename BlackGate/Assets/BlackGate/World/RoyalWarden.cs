using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    // Two representations of one articulated body. Both replay the same authority clock
    // in the calibrated glass frame; Realm applies complementary plane clipping.
    sealed class RoyalWarden
    {
        const float Arm=.62f, Forearm=.64f;
        const float HandScale=1.24f;
        static readonly Vector3 PalmToWrist=new Vector3(0,.080f,-.008f);
        // The hand mesh grows along -Y, with its palmar surface and curled tips towards +Z.
        // Hold the attacking fingers partly towards the viewer; let the other hand droop.
        static readonly Quaternion HighGuard=HandFacing(new Vector3(-.33f,.40f,.84f),new Vector3(-.85f,.02f,-.36f));
        static readonly Quaternion LowGuard=HandFacing(new Vector3(.48f,-.43f,.69f),new Vector3(.63f,.14f,-.74f));
        // Monitor-space orientations keep the fan of metacarpals in silhouette as the
        // chest twists. Fingers lead past the left bezel, then rake down past the sill.
        static readonly Quaternion RaisedHand=HandFacing(new Vector3(-.75f,.30f,.18f),new Vector3(.20f,.12f,-.94f));
        static readonly Quaternion ContactHand=HandFacing(new Vector3(.82f,.34f,-.11f),new Vector3(.19f,-.05f,-1));
        static readonly Quaternion ReleasedHand=HandFacing(new Vector3(.44f,-.84f,-.25f),new Vector3(.22f,.12f,-.94f));
        readonly List<Mesh> uniqueMeshes=new List<Mesh>();
        readonly Rig[] rigs=new Rig[2];
        readonly Transform frame;
        readonly Material surface;
        sealed class Limb
        {
            public Transform upper, lower, hand, plate;
        }
        sealed class Rig
        {
            public Transform root, body, neck, jaw, mantle, arms;
            public readonly Limb[] limbs=new Limb[2];
        }
        struct PairMeshes { public Mesh arm, forearm, palm, plate; }
        Mesh Keep(Mesh mesh) { uniqueMeshes.Add(mesh); return mesh; }

        public RoyalWarden(Kit kit,Transform parent,bool inside,bool outside)
        {
            frame=parent;
            surface=kit.Own(new Material(kit.Shader("BlackGate/RoyalWarden")));
            var sculpt=new RoyalCarving();
            var torso=Keep(sculpt.Torso());var head=Keep(sculpt.Skull());var jaw=Keep(sculpt.Jaw());
            var crown=Keep(sculpt.Crown());var cloak=Keep(sculpt.Mantle());
            var sides=new PairMeshes[2];
            for(int i=0;i<2;i++)
            {
                int sign=i==0?1:-1;
                sides[i]=new PairMeshes{
                    arm=Keep(sculpt.LongBone(Arm,false,sign)),forearm=Keep(sculpt.LongBone(Forearm,true,sign)),
                    palm=Keep(sculpt.Palm(sign)),plate=Keep(sculpt.Pauldron(sign))};
            }
            for(int side=0;side<2;side++)
            {
                if(side==0?!inside:!outside)continue;
                var r=rigs[side]=new Rig();
                r.root=Kit.Node(parent,side==0?"Bone King / Monitor":"Bone King / Room",Vector3.zero,side==0?Realm.ScreenLayer:Realm.RoomLayer);
                r.body=Part(r.root,"Sternum",Vector3.zero,torso);
                r.neck=Part(r.body,"Atlas",new Vector3(0,.56f,.018f),head);
                r.jaw=Part(r.neck,"Mandible",RoyalCarving.JawHinge,jaw);
                Part(r.neck,"Filigree coronet",Vector3.zero,crown);
                r.mantle=Part(r.body,"Velvet mantle",Vector3.zero,cloak);
                r.arms=Kit.Node(r.body,"Arms",Vector3.zero,r.root.gameObject.layer);
                for(int i=0;i<2;i++)
                {
                    int sign=i==0?1:-1;var m=sides[i];var l=r.limbs[i]=new Limb();
                    l.upper=Part(r.arms,"Humerus",Shoulder(sign),m.arm);
                    l.lower=Part(r.arms,"Radius and ulna",Vector3.zero,m.forearm);
                    l.hand=Kit.Node(r.arms,i==0?"Striking palm":"Bracing palm",Vector3.zero,r.root.gameObject.layer);
                    var fingers=Part(l.hand,"Carpal fan",PalmToWrist,m.palm);
                    fingers.localScale=Vector3.one*HandScale;
                    l.plate=Part(r.body,"Pauldron",Shoulder(sign),m.plate);
                }
                r.root.gameObject.SetActive(false);
            }
        }

        Transform Part(Transform parent,string title,Vector3 at,Mesh mesh)
        {
            var node=Kit.Node(parent,title,at,parent.gameObject.layer);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var render=node.gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=surface;render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;
            return node;
        }

        static Vector3 Shoulder(int sign)=>new Vector3(sign*.335f,.315f,.005f);
        static float Ease(float start,float end,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
        static Quaternion HandFacing(Vector3 fingers,Vector3 palm)=>Quaternion.LookRotation(Vector3.ProjectOnPlane(palm,fingers),-fingers);
        public void ApplyHunt(GateWire w,HuntRound h)
        {
            float t=w.cueTime,age=Mathf.Max(0,t-h.phaseAt);
            if(h.phase==HuntPhase.Hunt||h.Over&&age>1.1f){Hide();return;}
            Vector3 at=h.BossPosition(w.size,t);
            bool charge=h.phase==HuntPhase.Charge, recover=h.phase==HuntPhase.Recover||h.Over;
            float cock=h.RoyalDraw(t),swing=h.RoyalFollow(t),leap=h.RoyalLunge(t);
            var facing=h.RoyalFacing(w.size,t,w.eye);
            float recoil=Mathf.Exp(-Mathf.Max(0,t-h.counterAt)*7);
            float fade=h.Over?1-Ease(.16f,.85f,age):1;
            float drawArms=charge?Ease(HuntRound.LiftBegin,HuntRound.LiftPeak,age):recover?1-Ease(.04f,.66f,h.RoyalRecoveryAge(t)):0;
            float idle=Mathf.Sin(t*2.15f);
            float salute=h.phase==HuntPhase.Summon?Mathf.Sin(Mathf.PI*Ease(.12f,1.5f,age)):0;
            float brace=h.phase==HuntPhase.Windup?Mathf.Sin(Mathf.PI*Ease(.02f,HuntRound.RoyalWindupHold,age)):0;
            surface.SetFloat("_Hit",recoil*.85f);
            float fire=h.phase==HuntPhase.Summon?Ease(.06f,1.16f,age):
                h.phase==HuntPhase.Windup && h.attacks==1?1-Ease(0,HuntRound.RoyalWindupHold,age):0;
            if(h.glassAt>=0 && t>=h.glassAt)
                fire=Mathf.Max(fire,1-Ease(0,.42f,t-h.glassAt));
            surface.SetFloat("_Firelight",fire*Mathf.Clamp01(w.intensity)*Mathf.Lerp(.52f,1,Mathf.Clamp01(w.flash)));
            for(int side=0;side<rigs.Length;side++)
            {
                var r=rigs[side];if(r==null)continue;
                bool visible=side==0||h.phase!=HuntPhase.Windup&&h.phase!=HuntPhase.Summon;
                if(r.root.gameObject.activeSelf!=visible)r.root.gameObject.SetActive(visible);
                if(!visible)continue;
                r.root.localPosition=at;r.root.localScale=Vector3.one*(Mathf.Max(.001f,fade)*HuntRound.RoyalScale(w.size));
                r.root.localRotation=facing;
                r.body.localRotation=h.RoyalChest(t);r.neck.localRotation=h.RoyalNeck(t);
                r.jaw.localRotation=Quaternion.Euler(2+idle+13*salute+10*brace+5*cock+30*leap-13*swing,0,0);
                r.mantle.localRotation=Quaternion.Euler(-1-15*leap+6*swing,3*cock-6*swing,-idle);
                for(int i=0;i<2;i++)
                {
                    int sign=i==0?1:-1;
                    var l=r.limbs[i];
                    // One hand hangs lower and hooks towards the ribs. The striking hand
                    // waits higher. Their bent elbows let the fingers clear the shoulders.
                    Vector3 guard=i==0?new Vector3(.53f,.37f,.16f):new Vector3(-.54f,.075f,.16f);
                    guard+=i==0?new Vector3(-.15f*salute,.29f*salute+.085f*brace,-.14f*brace):
                        new Vector3(.13f*salute,-.07f*salute,-.05f*brace);
                    guard.y+=idle*(i==0?.011f:-.008f);
                    Quaternion chest=facing*r.body.localRotation;
                    float glassDepth=.46f+(chest*guard).z;
                    // Keep the nearest knuckles inside the pane when the viewer is far to one side.
                    guard.z-=Mathf.Max(0,.25f-glassDepth)/Mathf.Max(.55f,-(chest*Vector3.forward).z);
                    Quaternion curled=(i==0?HighGuard:LowGuard)*Quaternion.Euler(idle*(i==0?2:-1),0,0);
                    var localGoal=guard;
                    Quaternion handRotation=curled;
                    if(i==0&&(charge||recover))
                    {
                        float swingAge=charge?age:h.phase==HuntPhase.Lost?HuntRound.SwipeContact+age:HuntRound.SwipeRelease;
                        Vector3 goal=frame.TransformPoint(h.SwipeHand(w.size,swingAge));
                        localGoal=Vector3.Lerp(guard,r.body.InverseTransformPoint(goal),drawArms);
                        var sweep=swingAge<HuntRound.SwipeContact?
                            Quaternion.Slerp(RaisedHand,ContactHand,Ease(HuntRound.SwipeDraw,HuntRound.SwipeContact,swingAge)):
                            Quaternion.Slerp(ContactHand,ReleasedHand,Ease(HuntRound.SwipeContact,HuntRound.SwipeRelease,swingAge));
                        handRotation=Quaternion.Slerp(curled,Quaternion.Inverse(chest)*sweep,drawArms);
                    }
                    else if(i==1)
                    {
                        // Plant the off-hand in the monitor's coordinate frame. Its fingers
                        // carry the body's weight on the far side while the other arm swings.
                        var planted=HuntRound.RoyalAtGlass(w.size)+new Vector3(.67f,.18f,-.02f)*HuntRound.RoyalScale(w.size);
                        float plant=leap*fade;
                        localGoal=Vector3.Lerp(guard,r.body.InverseTransformPoint(frame.TransformPoint(planted)),plant);
                        var flatOnPane=Quaternion.Inverse(chest)*Quaternion.Euler(0,180,0)*LowGuard;
                        handRotation=Quaternion.Slerp(curled,flatOnPane,plant);
                    }
                    Vector3 restElbow=i==0?new Vector3(.47f,-.50f,-.61f):new Vector3(-.75f,-.14f,-.61f);
                    var strikeElbow=Vector3.Lerp(new Vector3(.95f,.23f,-.31f),new Vector3(.70f,-.42f,-.42f),swing);
                    var elbow=Vector3.Lerp(restElbow,i==0?strikeElbow:new Vector3(-.46f,-.38f,-.31f),drawArms);
                    SolveArm(l,sign,localGoal,handRotation,elbow);
                    l.plate.localRotation=Quaternion.Lerp(Quaternion.identity,l.upper.localRotation,.18f);
                }
            }
        }

        static void SolveArm(Limb limb,int sign,Vector3 palmCentre,Quaternion handRotation,Vector3 elbowOut)
        {
            // The authority aims the centre of the palm. Close the two-bone chain on
            // the wrist itself, so rotating the hand never opens a gap to the ulna.
            var wristOffset=handRotation*PalmToWrist;
            Vector3 shoulder=Shoulder(sign),delta=palmCentre+wristOffset-shoulder;
            var axis=delta.sqrMagnitude>.00001f?delta.normalized:Vector3.down;
            float distance=Mathf.Clamp(delta.magnitude,Mathf.Abs(Arm-Forearm)+.001f,Arm+Forearm-.001f);
            var pole=Vector3.ProjectOnPlane(elbowOut,axis);
            if(pole.sqrMagnitude<.00001f)pole=Vector3.ProjectOnPlane(Vector3.down,axis);
            float run=(Arm*Arm-Forearm*Forearm+distance*distance)/(2*distance);
            Vector3 elbow=shoulder+axis*run+pole.normalized*Mathf.Sqrt(Mathf.Max(0,Arm*Arm-run*run));
            Vector3 hand=shoulder+axis*distance;
            limb.upper.localRotation=Quaternion.FromToRotation(Vector3.down,elbow-shoulder);
            limb.lower.localPosition=elbow;
            limb.lower.localRotation=Quaternion.FromToRotation(Vector3.down,hand-elbow);
            limb.hand.localPosition=hand-wristOffset;
            limb.hand.localRotation=handRotation;
        }
        public void Hide()
        {
            foreach(var r in rigs)if(r!=null&&r.root.gameObject.activeSelf)r.root.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            foreach(var mesh in uniqueMeshes)Object.Destroy(mesh);
        }
    }
}
