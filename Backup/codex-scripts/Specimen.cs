using System;
using System.Collections.Generic;
using UnityEngine;
namespace BlackGate {
public sealed class Specimen {
    public readonly Transform root,neck;
    readonly Transform model;
    readonly int species;
    readonly Dictionary<string,Transform> bones=new Dictionary<string,Transform>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Transform,Quaternion> rest=new Dictionary<Transform,Quaternion>();
    readonly Transform[] marks=new Transform[3];
    readonly Transform[] pins=new Transform[2];
    readonly Vector3 modelHome;
    static readonly string[] files={"Sentinel","Witness","Rafter"};
    public static Transform Joint(Transform parent,string name,Vector3 pos){
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=pos;return t;
    }
    public Specimen(GateArt art,Transform parent,int index){
        species=index;root=Joint(parent,files[index],Vector3.zero);
        var resource=Resources.Load<GameObject>("Evidence/"+files[index]);
        if(!resource)throw new InvalidOperationException("Missing model: "+files[index]);
        model=UnityEngine.Object.Instantiate(resource,root,false).transform;
        foreach(var t in model.GetComponentsInChildren<Transform>(true))bones[t.name]=t;
        var renders=model.GetComponentsInChildren<Renderer>();Bounds bounds=renders[0].bounds;
        foreach(var r in renders){
            bounds.Encapsulate(r.bounds);
            var mats=r.sharedMaterials;
            for(int i=0;i<mats.Length;i++){
                string id=index==0?"griffin":index==2?"horror-monster":WitnessSurface(r.name,i,mats[i].name);
                mats[i]=art.Surface(id,false);
            }
            r.sharedMaterials=mats;
            if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=true;
        }
        float size=(index==0?1.04f:index==1?1.27f:.97f)/Mathf.Max(.01f,bounds.size.y);
        Vector3 pivot=bounds.center;
        if(index==1 && bones.TryGetValue("pelvis",out var pelvis)){
            pivot=pelvis.position;
            if(bones.TryGetValue("ball_l",out var ball)&&bones.TryGetValue("foot_l",out var foot)){
                var toe=ball.position-foot.position;float angle=Mathf.Atan2(toe.x,toe.z)*Mathf.Rad2Deg;
                model.RotateAround(pivot,Vector3.up,180-angle);
            }
        }
        else if(index==0)model.RotateAround(pivot,Vector3.up,152);
        else model.RotateAround(pivot,Vector3.up,180);
        model.position=root.position+(model.position-pivot)*size;model.localScale*=size;
        model.localPosition+=Vector3.up*(index==1?-.25f:0);
        modelHome=model.localPosition;
        neck=bones.TryGetValue("head",out var head)?head:model;
        foreach(string id in new[]{"neck_01","spine_02","spine_03","thigh_l","thigh_r","calf_l","calf_r","upperarm_l","upperarm_r","lowerarm_l","lowerarm_r","head"}){
            if(bones.TryGetValue(id,out var bone))rest[bone]=bone.localRotation;
        }
        for(int i=0;i<3;i++){
            var rune=Joint(root,"Archive incision",new Vector3(0,.05f,-.16f));marks[i]=rune;
            for(int j=0;j<i+3;j++){
                float a=j*2*Mathf.PI/(i+3),b=(j+1)*2*Mathf.PI/(i+3);
                art.Beam(rune,"Inlaid stroke",new Vector3(Mathf.Cos(a)*.056f,Mathf.Sin(a)*.056f,0),new Vector3(Mathf.Cos(b)*.056f,Mathf.Sin(b)*.056f,0),.005f,0xe8b461);
            }
        }
        for(int i=0;i<2;i++){
            var pin=Joint(root,"Collar engraving",new Vector3((i==0?-1:1)*.09f,.20f,-.12f));pins[i]=pin;
            art.Beam(pin,"Incision",Vector3.left*.016f,Vector3.up*.021f,.004f,0xf5ce84);
            art.Beam(pin,"Incision",Vector3.up*.021f,new Vector3(.018f,i==0?.036f:0,0),.004f,0xf5ce84);
        }
        Mark(0,0,false);
    }
    static string WitnessSurface(string part,int slot,string fallback){
        switch(part){
            case "Body":return "Skin";
            case "Eyes":return slot==0?"Eye":slot==1?"Iris":"Cornea";
            case "Eyebrows":return "Eyebrow";
            case "Eyelashes":return "Eyelash";
        }
        return part.StartsWith("Cloth_")||part.StartsWith("Hair_")?part:fallback;
    }
    void Aim(string parent,string child,Vector3 direction){
        if(!bones.TryGetValue(parent,out var p)||!bones.TryGetValue(child,out var c))return;
        p.rotation=Quaternion.FromToRotation(c.position-p.position,root.TransformDirection(direction))*p.rotation;
    }
    public void Mark(int progress,float lean,bool observed){
        for(int i=0;i<marks.Length;i++)marks[i].gameObject.SetActive(species==0&&observed&&i==progress);
        for(int i=0;i<2;i++)pins[i].gameObject.SetActive(species==1&&observed&&(i==0?lean<-.045f:lean>.045f));
    }
    public void Pose(float clock,float reach,Vector3 target){
        if(species!=1){
            if(species==2)model.localPosition=modelHome+Vector3.up*(Mathf.Sin(clock*2.8f)*.008f);
            return;
        }
        foreach(var item in rest)item.Key.localRotation=item.Value;
        var forward=root.InverseTransformDirection((target-neck.position).normalized);
        float yaw=Mathf.Clamp(Mathf.Atan2(-forward.x,-forward.z)*Mathf.Rad2Deg,-36,36);
        float pitch=Mathf.Clamp(Mathf.Asin(Mathf.Clamp(forward.y,-1,1))*Mathf.Rad2Deg,-16,17);
        void Rotate(string name,float x,float y){if(bones.TryGetValue(name,out var t))t.rotation=root.rotation*Quaternion.Euler(x,y,0)*Quaternion.Inverse(root.rotation)*t.rotation;}
        Rotate("spine_02",Mathf.Sin(clock*1.4f)*.6f-reach*15,yaw*.18f);
        Rotate("neck_01",pitch*.5f,yaw*.48f);Rotate("head",pitch*.5f,yaw*.35f);
        for(int j=0;j<2;j++){
            string side=j==0?"_l":"_r";float sign=bones.TryGetValue("hand"+side,out var hand)?Mathf.Sign(root.InverseTransformPoint(hand.position).x):1;
            Aim("thigh"+side,"calf"+side,new Vector3(sign*.16f,-.22f-reach*.8f,-1));
            Aim("calf"+side,"foot"+side,new Vector3(0,-1,.12f));
            float f=j==0?reach:reach*.76f;
            Aim("upperarm"+side,"lowerarm"+side,new Vector3(sign*.19f,-.93f+.97f*f,-.25f-f));
            Aim("lowerarm"+side,"hand"+side,new Vector3(-sign*.1f,-.4f+.58f*f,-1));
        }
    }
}
}
