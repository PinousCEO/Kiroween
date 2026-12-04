using UnityEngine;
using UnityEngine.XR.Hands;
using static BlackGate.Checks;

namespace UnityEngine.XR.Hands
{
    [Flags]
    internal enum MetaAimFlags { Valid=2, IndexPinching=4, MiddlePinching=8, SystemGesture=64 }
    internal enum XRHandJointID { IndexTip, ThumbTip, IndexProximal, MiddleTip }
    internal readonly record struct XRHandJoint(Pose? sample)
    {
        public bool TryGetPose(out Pose pose) { pose=sample.GetValueOrDefault(); return sample.HasValue; }
    }
    internal struct XRHand
    {
        public bool isTracked;
        public Dictionary<XRHandJointID,Pose> samples;
        public XRHandJoint GetJoint(XRHandJointID id)=>
            new(samples!=null && samples.TryGetValue(id,out var pose)?pose:null);
    }
    internal sealed class Button { public bool isPressed; }
    internal sealed class Control<T> { public T value; public T ReadValue()=>value; }
    internal sealed class MetaAimHand
    {
        public bool added=true;
        public static MetaAimHand left,right;
        public readonly Button isTracked=new(),indexPressed=new(),middlePressed=new();
        public readonly Control<long> aimFlags=new();
        public readonly Control<Vector3> devicePosition=new();
        public readonly Control<Quaternion> deviceRotation=new();
    }
}

namespace BlackGate
{
    internal static class HandPointerChecks
    {
        sealed class Rig
        {
            public readonly QuestHandPointer p=new();
            readonly Transform origin=new(),head=new();
            readonly bool left;
            public readonly MetaAimHand device=new();
            public XRHand hand=new(){samples=new()};
            public Rig(bool native=false,bool left=false)
            {
                this.left=left;
                MetaAimHand.left=MetaAimHand.right=null;
                if(native)
                {
                    if(left) MetaAimHand.left=device; else MetaAimHand.right=device;
                    device.deviceRotation.value=new(System.Numerics.Quaternion.Identity);
                    device.devicePosition.value=new(.17f,-.12f,.4f);
                    device.isTracked.isPressed=true;
                    device.aimFlags.value=(long)MetaAimFlags.Valid;
                }
                Time.unscaledTime=0;
            }
            public void Frame()
            {
                Time.unscaledTime+=Time.unscaledDeltaTime;
                p.Sample(left?1:0,hand,origin,head);
            }
            public void Joint(XRHandJointID id,float x,float y,float z)
            { hand.isTracked=true; hand.samples[id]=new Pose{position=new(x,y,z)}; }
        }

        internal static void Run(Action<string,Action> run)
        {
            run("hands / system aim stabilizes first pinch; hold emits once; reopen repeats",()=>{
                var r=new Rig(native:true); r.Frame();
                Expect(r.p.Native && r.p.Valid && r.p.CanPinch && !r.p.Pressed);
                Vector3 open=r.p.Position;
                r.device.devicePosition.value+=new Vector3(.03f,.04f,0);
                r.device.indexPressed.isPressed=true; r.Frame();
                Expect(r.p.Pressed && r.p.Pinched && Vector3.Distance(r.p.Position,open)<.0001f);
                Expect(Vector3.Distance(r.p.RawPosition,open)>.04f);
                for(int i=0;i<30;i++) { r.Frame(); Expect(r.p.Pinched && !r.p.Pressed); }
                r.device.indexPressed.isPressed=false; r.Frame();
                r.device.indexPressed.isPressed=true; r.Frame(); Expect(r.p.Pressed);
            });
            run("hands / stale valid native flags after tracking loss",()=>{
                var r=new Rig(native:true); r.Frame();
                r.device.isTracked.isPressed=false;
                r.device.indexPressed.isPressed=true; r.Frame();
                Expect(!r.p.Valid && !r.p.Pressed && !r.p.Pinched);
                r.device.isTracked.isPressed=true; r.Frame();
                Expect(r.p.Valid && r.p.Pinched && !r.p.Pressed);
                r.device.indexPressed.isPressed=false; r.Frame();
                r.device.indexPressed.isPressed=true; r.Frame(); Expect(r.p.Pressed);
            });
            run("hands / system gesture suppresses native and fingertip trigger",()=>{
                var r=new Rig(native:true);
                r.Joint(XRHandJointID.IndexTip,.2f,-.1f,.4f);
                r.Joint(XRHandJointID.ThumbTip,.25f,-.1f,.4f); r.Frame();
                r.device.aimFlags.value=(long)(MetaAimFlags.Valid|MetaAimFlags.SystemGesture|MetaAimFlags.IndexPinching);
                r.Joint(XRHandJointID.ThumbTip,.2f,-.1f,.405f); r.Frame();
                Expect(!r.p.Valid && !r.p.Pressed && !r.p.Pinched);
                r.device.aimFlags.value=(long)MetaAimFlags.Valid; r.Frame();
                Expect(r.p.Pinched && !r.p.Pressed);
            });
            run("hands / joint-only pinch with hysteresis and no wrist or knuckle",()=>{
                var r=new Rig(left:true); r.Joint(XRHandJointID.IndexTip,-.2f,-.1f,.4f);
                void Gap(float gap) { r.Joint(XRHandJointID.ThumbTip,-.2f+gap,-.1f,.4f); r.Frame(); }
                Gap(.05f); Expect(r.p.Valid && !r.p.Native && !r.p.Pinched);
                Gap(.021f); Expect(r.p.Pressed && r.p.Pinched);
                Gap(.032f); Expect(!r.p.Pressed && r.p.Pinched);
                Gap(.045f); Expect(!r.p.Pressed && !r.p.Pinched);
                Gap(.018f); Expect(r.p.Pressed);
            });
            run("hands / lost thumb or fingertip cannot synthesize a press",()=>{
                var r=new Rig();
                r.Joint(XRHandJointID.IndexTip,.2f,-.1f,.4f);
                r.Joint(XRHandJointID.IndexProximal,.2f,-.1f,.36f); r.Frame();
                Expect(r.p.Valid && !r.p.CanPinch && !r.p.Pressed);
                r.Joint(XRHandJointID.ThumbTip,.2f,-.1f,.41f); r.Frame();
                Expect(r.p.Pinched && !r.p.Pressed);
                r.Joint(XRHandJointID.ThumbTip,.28f,-.1f,.41f); r.Frame();
                r.hand.samples.Remove(XRHandJointID.ThumbTip); r.Frame();
                r.Joint(XRHandJointID.ThumbTip,.2f,-.1f,.41f); r.Frame();
                Expect(r.p.Pinched && !r.p.Pressed);
                r.hand.samples.Remove(XRHandJointID.IndexTip); r.Frame();
                Expect(!r.p.Valid && !r.p.Pressed);
                r.Joint(XRHandJointID.IndexTip,.2f,-.1f,.4f);
                r.Joint(XRHandJointID.ThumbTip,.2f,-.1f,.402f); r.Frame();
                Expect(r.p.Pinched && !r.p.Pressed);
            });
            run("hands / left system middle pinch is not an index press",()=>{
                var r=new Rig(native:true,left:true); r.Frame();
                r.device.middlePressed.isPressed=true; r.Frame();
                Expect(r.p.MiddlePinch && !r.p.Pressed && !r.p.Pinched);
                var other=new QuestHandPointer();
                other.Sample(0,default,new(),new());
                Expect(!other.Valid && !other.MiddlePinch && !other.Pressed);
            });
        }
    }
}
