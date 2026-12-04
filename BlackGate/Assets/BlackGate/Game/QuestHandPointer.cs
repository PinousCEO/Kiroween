using UnityEngine;
using UnityEngine.XR.Hands;

namespace BlackGate
{
    // The system pointer from Yonder's QuestApp.AimPose stays stable as the
    // index finger bends. Independent joint input also works when the runtime
    // supplies fingertips without a system pointer, wrist or index knuckle.
    internal sealed class QuestHandPointer
    {
        public bool Valid, Pinched, Pressed, Native, CanPinch, MiddlePinch;
        public Vector3 Position, RawPosition, Forward;
        bool armed;
        Vector3 openPosition, openForward;
        float lastOpen=-10f;

        public void Sample(int side,XRHand hand,Transform origin,Transform eye)
        {
            bool held=Pinched;
            Pressed=Pinched=Valid=Native=CanPinch=MiddlePinch=false;
            var device=side==0 ? MetaAimHand.right : MetaAimHand.left;
            MetaAimFlags flags=device!=null && device.added && device.isTracked.isPressed
                ? (MetaAimFlags)device.aimFlags.ReadValue() : 0;
            if((flags & MetaAimFlags.SystemGesture)!=0) { armed=false; lastOpen=-10; return; }
            bool isAim=(flags&MetaAimFlags.Valid)!=0;
            var tip=default(Pose);
            bool hasTip=hand.isTracked && hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out tip);
            float gap=float.PositiveInfinity;
            if(hasTip && hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb))
            {
                gap=Vector3.Distance(tip.position,thumb.position);
                CanPinch=true;
                if(hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out var middle))
                    MiddlePinch=gap>.035f && Vector3.Distance(thumb.position,middle.position)<.023f;
            }
            if(isAim)
            {
                var rot=device.deviceRotation.ReadValue();
                if(Quaternion.Dot(rot,rot)>.5f)
                {
                    Native=Valid=true;
                    Position=origin.TransformPoint(device.devicePosition.ReadValue());
                    Forward=origin.TransformDirection(rot*Vector3.forward).normalized;
                }
            }
            if(!Valid && hasTip)
            {
                Position=origin.TransformPoint(tip.position);
                Forward=hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out var joint)
                    ? origin.TransformDirection(tip.position-joint.position).normalized
                    : (Position-(eye.position-eye.up*.20f+eye.right*(side==0?.16f:-.16f))).normalized;
                Valid=Forward.sqrMagnitude>.5f;
            }
            if(!Valid) { armed=false; lastOpen=-10; return; }
            RawPosition=Position;
            CanPinch|=isAim;
            if(!CanPinch) { armed=false; lastOpen=-10; return; }
            MiddlePinch|=isAim && ((flags&MetaAimFlags.MiddlePinching)!=0 || device.middlePressed.isPressed);
            Pinched=(isAim && ((flags&MetaAimFlags.IndexPinching)!=0 || device.indexPressed.isPressed))
                || gap<(held?.036f:.024f);
            float now=Time.unscaledTime;
            if(Pinched)
            {
                Pressed=!held && armed;
                if(now-lastOpen<.25f) { Position=openPosition; Forward=openForward; }
            }
            else
            {
                armed=true;
                openPosition=Position;openForward=Forward;lastOpen=now;
            }
        }
    }
}
