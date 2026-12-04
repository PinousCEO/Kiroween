using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BlackGate {
public static class GateBuild {
    const string Root="Assets/BlackGate/";
    static void EmptyPc(){
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var c=new GameObject("Viewer"){tag="MainCamera"};
        var cam=c.AddComponent<Camera>();cam.nearClipPlane=.018f;cam.farClipPlane=36;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.015f,.023f,.025f);
        c.AddComponent<AudioListener>();
    }
    [MenuItem("Black Gate/Build Windows")]
    public static void Windows(){Build(false);}
    [MenuItem("Black Gate/Build Quest")]
    public static void Quest(){Build(true);}
    static void Build(bool quest){
        string scenePath=Root+(quest?"QuestGate":"BlackGate")+".unity";
        EditorSceneManager.OpenScene(scenePath);
        if(quest){
            var settings=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            foreach(var feature in settings.GetFeatures())if(feature.name.Contains("Touch")&&feature.name.Contains("ControllerProfile")){feature.enabled=true;EditorUtility.SetDirty(feature);}
            AssetDatabase.SaveAssets();
        }
        PlayerSettings.companyName="Black Gate";PlayerSettings.productName="Don't Look Away";
        PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution=true;
        var group=quest?UnityEditor.Build.NamedBuildTarget.Android:UnityEditor.Build.NamedBuildTarget.Standalone;
        PlayerSettings.SetApplicationIdentifier(group,quest?"com.pinous.blackgate.quest":"com.pinous.blackgate.pc");
        if(!quest)PlayerSettings.SetScriptingBackend(group,ScriptingImplementation.Mono2x);
        PlayerSettings.Android.forceInternetPermission=true;
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../..","Builds",quest?"Quest":"Windows"));
        Directory.CreateDirectory(folder);
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=quest?new[]{scenePath}:new[]{scenePath,Root+"BoundaryTest.unity"},target=quest?BuildTarget.Android:BuildTarget.StandaloneWindows64,locationPathName=Path.Combine(folder,quest?"BlackGate.apk":"BlackGate.exe")});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Black Gate build "+report.summary.result);
    }
    [MenuItem("Black Gate/Validate boundary")]
    public static void Probe(){
        EmptyPc();
        var frame=new GameObject("Boundary").transform;
        var gate=new GateBoundary(frame);
        if(!gate.Calibrate(new Vector3(-.28f,.16f,0),new Vector3(.28f,.16f,0),new Vector3(-.28f,-.16f,0),new Vector3(.28f,-.16f,0),Vector3.back*.65f))throw new Exception("Rectangle rejected");
        foreach(float x in new[]{-.1f,0,.1f}){
            var cam=Camera.main;gate.Project(cam,new Vector3(x,.035f,-.6f));
            var corner=cam.WorldToViewportPoint(new Vector3(-.28f,.16f,0));
            if(Vector2.Distance(new Vector2(corner.x,corner.y),Vector2.up)>.001f)throw new Exception("Off-axis registration failed "+corner);
        }
        if(gate.Crossing(.3f).z*gate.Crossing(.8f).z>=0)throw new Exception("Plane crossing failed");
        frame.gameObject.AddComponent<BoundaryProbe>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),Root+"BoundaryTest.unity");
        Debug.Log("BLACK GATE boundary tests passed");
    }
}
}
