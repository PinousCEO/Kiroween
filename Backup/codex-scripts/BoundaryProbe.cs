using UnityEngine;
namespace BlackGate {
public sealed class BoundaryProbe : MonoBehaviour {
    Camera cam;
    GateBoundary gate;
    GameObject rod;
    public bool roomSide;
    void Start(){
        cam=Camera.main;
        gate=new GateBoundary(transform);
        rod=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rod.name="Registration rod";
        rod.transform.localScale=new Vector3(.035f,.11f,.035f);
        rod.transform.rotation=Quaternion.Euler(63,0,18);
        rod.GetComponent<Renderer>().sharedMaterial=new Material(Resources.Load<Shader>("GateBody")){color=new Color(.7f,.87f,.65f)};
    }
    void Update(){
        float phase=.5f+.5f*Mathf.Sin(Time.time*1.4f);
        rod.transform.position=gate.Crossing(phase);
        gate.Project(cam,new Vector3(.045f*Mathf.Sin(Time.time*.43f),0,-.6f));
        gate.Clip(roomSide?-1:1);
    }
    void OnGUI(){if(GUI.Button(new Rect(18,18,210,42),roomSide?"Room half  /  switch":"Screen half  /  switch"))roomSide=!roomSide;}
    void OnDisable(){Shader.SetGlobalFloat("_GateSide",0);}
}
}