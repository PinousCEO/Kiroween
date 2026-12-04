using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
namespace BlackGate {
public static class GateRenderCheck {
    public static void BuildArtWindows(){
        Run();
        GateBuild.Windows();
    }
    [MenuItem("Black Gate/Render both sides of glass")]
    public static void Run(){
        GateTransportChecks.Run();
        GateBuild.Probe();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Test camera").AddComponent<Camera>();
        camera.nearClipPlane=.01f;camera.farClipPlane=5;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
        var gate=new GateBoundary(new GameObject("Glass").transform);
        var render=new RenderTexture(640,360,24);render.Create();camera.targetTexture=render;
        gate.Project(camera,new Vector3(.065f,.015f,-.60f));
        var art=new GateArt();var actor=new Specimen(art,gate.frame,1);
        actor.root.localScale=Vector3.one*.25f;actor.root.localPosition=new Vector3(0,0,.024f);
        actor.Pose(0,.8f,camera.transform.position);
        string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../QA/Boundary"));Directory.CreateDirectory(output);
        int[] counts=new int[3];
        for(int i=0;i<3;i++){
            gate.Clip(i==0?0:i==1?1:-1);
            camera.Render();
            RenderTexture.active=render;
            var image=new Texture2D(640,360,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,640,360),0,0);image.Apply();
            foreach(var c in image.GetPixels32())if(c.r>12||c.g>12||c.b>12)counts[i]++;
            File.WriteAllBytes(Path.Combine(output,new[]{"whole","pc-inside","mr-outside"}[i]+".png"),image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }
        gate.Clip(0);
        actor.root.gameObject.SetActive(false);
        var stage=new GateStage(gate,art);
        camera.ResetProjectionMatrix();camera.fieldOfView=48;camera.farClipPlane=30;
        camera.targetTexture=render;camera.transform.SetPositionAndRotation(new Vector3(.15f,1.02f,.60f),Quaternion.Euler(0,-3,0));
        for(int i=0;i<3;i++){
            var w=new GateWire{entity=i,elapsed=2,eye=new Vector3(.06f,0,-.66f),intensity=1,observed=true,lean=.065f};
            stage.Draw(w,false,true,true,new Vector3(0,.94f,3.4f),.56f);
            if(i==2){w.target=new Vector3(0,.95f,3.35f);w.glyph=12;stage.Draw(w,true,true,false,Vector3.zero,.56f);stage.chamber.gameObject.SetActive(true);}
            camera.Render();RenderTexture.active=render;
            var shot=new Texture2D(640,360,TextureFormat.RGB24,false);shot.ReadPixels(new Rect(0,0,640,360),0,0);shot.Apply();
            File.WriteAllBytes(Path.Combine(output,"cell-"+(i+1)+".png"),shot.EncodeToPNG());UnityEngine.Object.DestroyImmediate(shot);
        }
        RenderTexture.active=null;camera.targetTexture=null;render.Release();UnityEngine.Object.DestroyImmediate(render);
        gate.Clip(0);
        Debug.Log("BLACK GATE cut pixels (whole, PC, MR): "+string.Join(", ",counts));
        if(counts[1]<100||counts[2]<100||counts[1]>=counts[0]||counts[2]>=counts[0])throw new Exception("Missing complementary cut");
    }
}
}
