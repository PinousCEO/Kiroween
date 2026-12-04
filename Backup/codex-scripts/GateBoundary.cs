using LivingPartner.Shared;
using UnityEngine;
using N = System.Numerics.Vector3;

namespace BlackGate {
public sealed class GateBoundary {
    public Transform frame;
    public Vector2 size = new Vector2(.56f,.315f);
    public GateBoundary(Transform frame) { this.frame=frame; }
    static N Num(Vector3 p) => new N(p.x,p.y,p.z);
    static Vector3 Vec(N p) => new Vector3(p.X,p.Y,p.Z);
    public bool Calibrate(Vector3 tl, Vector3 tr, Vector3 bl, Vector3 br, Vector3 eye) {
        var f=MonitorFrame.FromCorners(Num(tl),Num(tr),Num(bl),Num(br));
        if (!(f.widthM>.15f && f.widthM<2 && f.heightM>.09f && f.heightM<1.6f &&
            f.Residual(Num(tl),Num(tr),Num(bl),Num(br))<.018f && f.ToLocal(Num(eye)).Z<-.05f)) return false;
        frame.SetPositionAndRotation(Vec(f.origin),Quaternion.LookRotation(Vec(f.z),Vec(f.y)));
        size=new Vector2(f.widthM,f.heightM);
        return true;
    }
    public void Clip(int side) {
        Shader.SetGlobalMatrix("_GateInverse",frame.worldToLocalMatrix);
        Shader.SetGlobalVector("_GateSize",new Vector4(size.x,size.y,0,0));
        Shader.SetGlobalFloat("_GateSide",side);
    }
    public void Project(Camera cam,Vector3 eye) {
        float w=size.x*.5f,h=size.y*.5f,n=cam.nearClipPlane;
        ScreenMath.OffAxis(Num(eye),-w,w,-h,h,n,out var l,out var r,out var b,out var t);
        cam.transform.SetPositionAndRotation(frame.TransformPoint(eye),frame.rotation);
        cam.projectionMatrix=Matrix4x4.Frustum(l,r,b,t,n,cam.farClipPlane);
    }
    public static float Phase(float elapsed) => Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-.55f)/2.3f));
    public Vector3 Crossing(float phase) => new Vector3(0,-size.y*.045f,Mathf.Lerp(.31f,-.32f,phase));
}
}