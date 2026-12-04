using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace BlackGate {
public sealed class QuestSurvey {
    readonly GateBoundary gate;
    readonly Camera cam;
    readonly Vector3[] corners=new Vector3[4];
    readonly List<XRInputSubsystem> origins=new List<XRInputSubsystem>();
    int step;
    bool held,resetHeld;
    readonly TextMesh guide;
    public HeadSample sample=new HeadSample();
    static readonly string[] steps={"Upper left pixel","Upper right pixel","Lower left pixel","Lower right pixel","Desk contact","Your seated position","Behind: aim toward spawn","Ceiling: aim at overhead point","Landing: point in front of seat"};
    public QuestSurvey(GateBoundary gate,Camera cam){
        this.gate=gate;this.cam=cam;
        var label=new GameObject("Survey instructions");label.transform.SetParent(cam.transform,false);label.transform.localPosition=new Vector3(0,-.10f,.64f);
        guide=label.AddComponent<TextMesh>();guide.anchor=TextAnchor.MiddleCenter;guide.alignment=TextAlignment.Center;guide.fontSize=44;guide.characterSize=.008f;
        SubsystemManager.GetSubsystems(origins);foreach(var o in origins)o.trackingOriginUpdated+=OnOrigin;
    }
    void OnOrigin(XRInputSubsystem o){step=0;sample.tracked=false;}
    public void Dispose(){foreach(var o in origins)o.trackingOriginUpdated-=OnOrigin;}
    public void Tick(bool connected){
        var h=InputDevices.GetDeviceAtXRNode(XRNode.Head);
        var hand=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool valid=h.TryGetFeatureValue(CommonUsages.isTracked,out var tracked)&&tracked&&Application.isFocused;
        bool down=hand.TryGetFeatureValue(CommonUsages.triggerButton,out var trigger)&&trigger;
        bool reset=hand.TryGetFeatureValue(CommonUsages.secondaryButton,out var b)&&b;
        if(reset&&!resetHeld)step=0;resetHeld=reset;
        if(step<steps.Length && down&&!held && valid && hand.TryGetFeatureValue(CommonUsages.devicePosition,out var pos) && hand.TryGetFeatureValue(CommonUsages.deviceRotation,out var rot)){
            var origin=cam.transform.parent;
            Vector3 tip=origin.TransformPoint(pos);
            Vector3 aim=origin.TransformDirection(rot*Vector3.forward);
            if(step<4)corners[step]=tip;
            if(step==3&&!gate.Calibrate(corners[0],corners[1],corners[2],corners[3],cam.transform.position)){step=0;held=down;guide.text="Rectangle rejected. Measure lit corners again.";return;}
            Vector3 local=gate.frame.InverseTransformPoint(tip);
            switch(step){
                case 4:sample.desk=local;break;
                case 5:sample.seat=gate.frame.InverseTransformPoint(cam.transform.position);break;
                case 6:sample.behind=gate.frame.InverseTransformPoint(cam.transform.position+aim.normalized*.85f);break;
                case 7:sample.ceiling=gate.frame.InverseTransformPoint(cam.transform.position+aim.normalized*.8f);break;
                case 8:sample.landing=new Vector3(local.x,sample.desk.y,local.z);if(Vector3.Distance(sample.landing,sample.seat)<.3f){held=down;return;}break;
            }
            step++;
        }
        held=down;
        guide.text=step<steps.Length?"SURVEY  "+(step+1)+" / 9\n"+steps[step]+"\nRight trigger to capture":connected?"":"Searching for BLACK GATE on LAN";
        sample.size=gate.size;sample.tracked=valid&&step==steps.Length;
        sample.eye=gate.frame.InverseTransformPoint(cam.transform.position);
        sample.forward=gate.frame.InverseTransformDirection(cam.transform.forward);
    }
}
}