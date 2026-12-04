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
        readonly QuestHandPointer[] pointers={new QuestHandPointer(),new QuestHandPointer()};
        int activeHand;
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
            Label("Point at a digit and pinch. You can also look and pinch.",0,-.208f,.0125f);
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
            var pointer=pointers[activeHand];
            int selected=pointer.Valid ? KeyHit(new Ray(pointer.Position,pointer.Forward)) : -1;
            if(selected<0)selected=KeyHit(new Ray(eye.transform.position,eye.transform.forward));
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
        int KeyHit(Ray ray)
        {
            var plane=new Plane(panel.transform.forward,panel.transform.position);
            if(!plane.Raycast(ray,out var distance))return -1;
            var point=panel.transform.InverseTransformPoint(ray.GetPoint(distance));
            for(int i=0;i<keys.Length;i++)
            {
                var centre=keys[i].transform.localPosition;
                if(Mathf.Abs(point.x-centre.x)<=StepX*.46f && Mathf.Abs(point.y-centre.y)<=StepY*.45f)return i;
            }
            return -1;
        }
        bool Pressed()
        {
            bool down=Controller(XRNode.RightHand)||Controller(XRNode.LeftHand);
            if(Time.unscaledTime>=nextHands)
            {
                nextHands=Time.unscaledTime+1;
                hands.Clear();SubsystemManager.GetSubsystems(hands);
            }
            XRHand right=default,left=default;
            foreach(var subsystem in hands)
            {
                if(!subsystem.running)continue;
                right=subsystem.rightHand;left=subsystem.leftHand;
                if(right.isTracked || left.isTracked)break;
            }
            pointers[0].Sample(0,right,eye.transform.parent,eye.transform);
            pointers[1].Sample(1,left,eye.transform.parent,eye.transform);
            if(pointers[1-activeHand].Pressed || (!pointers[activeHand].Valid && pointers[1-activeHand].Valid))
                activeHand=1-activeHand;
            return down || pointers[activeHand].Pinched;
        }
        static bool Controller(XRNode node) => InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.triggerButton,out var down)&&down;
        public void Dispose(){if(panel)UnityEngine.Object.Destroy(panel);}
    }
}
