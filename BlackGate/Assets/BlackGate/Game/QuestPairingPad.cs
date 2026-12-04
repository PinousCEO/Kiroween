using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace BlackGate
{
    /// <summary>World-anchored keypad. Gaze selects a digit; a controller trigger
    /// or a tracked thumb/index pinch enters it without a physical keyboard.</summary>
    public sealed class QuestPairingPad : IDisposable
    {
        readonly Camera eye;
        readonly GateLink link;
        readonly GameObject panel;
        readonly Font font;
        readonly TextMesh heading, instruction;
        readonly TextMesh[] keys = new TextMesh[12];
        readonly List<XRHandSubsystem> hands = new List<XRHandSubsystem>();
        static readonly string[] Keys = {"1","2","3","4","5","6","7","8","9","DEL","0","CLR"};
        static readonly Color Muted = new Color(.86f,.82f,1f);
        static readonly Color Selected = new Color(1f,.78f,.38f);
        const float StepX=.10f, StepY=.067f;
        string digits="";
        bool held;
        float nextHands;

        public QuestPairingPad(Camera camera, GateLink connection)
        {
            eye=camera;link=connection;
            panel=new GameObject("Quest Wi-Fi pairing");
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            heading=Label("Pair with your PC",0,.215f,.024f);
            instruction=Label("",0,.151f,.013f);
            for(int i=0;i<keys.Length;i++)
                keys[i]=Label(Keys[i],(i%3-1)*StepX,.062f-(i/3)*StepY,.025f);
            Label("Look at a digit, then pinch or press a trigger.",0,-.208f,.0125f);
            panel.SetActive(false);
        }

        TextMesh Label(string text,float x,float y,float size)
        {
            var go=new GameObject("Keypad label");
            go.layer=panel.layer=Realm.RoomLayer;
            go.transform.SetParent(panel.transform,false);
            go.transform.localPosition=new Vector3(x,y,0);
            var tm=go.AddComponent<TextMesh>(); tm.font=font; tm.text=text;
            tm.anchor=TextAnchor.MiddleCenter;tm.alignment=TextAlignment.Center;
            tm.fontSize=64;tm.characterSize=size*.13f;tm.color=Muted;
            go.GetComponent<MeshRenderer>().sharedMaterial=font.material;
            return tm;
        }

        public bool Tick()
        {
            if(link==null || !link.NeedsPairing)
            {
                if(panel.activeSelf){panel.SetActive(false);digits="";held=false;}
                return false;
            }
            bool pressed=Pressed();
            if(!panel.activeSelf)
            {
                panel.SetActive(true);
                var view=eye.transform;
                panel.transform.SetPositionAndRotation(view.position+view.forward*.76f,
                    Quaternion.LookRotation(view.forward,Vector3.up));
                digits="";held=pressed;
            }
            var ray=new Ray(eye.transform.position,eye.transform.forward);
            var plane=new Plane(panel.transform.forward,panel.transform.position);
            int selected=-1;
            if(plane.Raycast(ray,out var distance))
            {
                var point=panel.transform.InverseTransformPoint(ray.GetPoint(distance));
                for(int i=0;i<keys.Length;i++)
                {
                    var centre=keys[i].transform.localPosition;
                    if(Mathf.Abs(point.x-centre.x)<=StepX*.46f && Mathf.Abs(point.y-centre.y)<=StepY*.45f)
                    {selected=i;break;}
                }
            }
            for(int i=0;i<keys.Length;i++)
            {
                keys[i].color=i==selected?Selected:Muted;
                keys[i].text=i==selected?"[ "+Keys[i]+" ]":Keys[i];
            }
            if(pressed && !held && selected>=0)
            {
                if(selected==9){if(digits.Length>0)digits=digits.Substring(0,digits.Length-1);}
                else if(selected==11) digits="";
                else
                {
                    digits+=Keys[selected];
                    if(digits.Length==6){link.SubmitPairCode(digits);digits="";}
                }
            }
            held=pressed;
            heading.text=digits.PadRight(6,'_').Insert(3,"  ");
            instruction.text=link.TransportStatus;
            return true;
        }
        bool Pressed()
        {
            bool down=Controller(XRNode.RightHand)||Controller(XRNode.LeftHand);
            if(Time.unscaledTime>=nextHands)
            {
                nextHands=Time.unscaledTime+1;
                hands.Clear();SubsystemManager.GetSubsystems(hands);
            }
            foreach(var subsystem in hands)
                if(subsystem.running && (Pinch(subsystem.rightHand)||Pinch(subsystem.leftHand)))down=true;
            return down;
        }
        static bool Controller(XRNode node) => InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.triggerButton,out var down)&&down;
        static bool Pinch(XRHand hand) => hand.isTracked && hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var index)
            && hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb) && Vector3.Distance(index.position,thumb.position)<.022f;
        public void Dispose(){if(panel)UnityEngine.Object.Destroy(panel);}
    }
}
