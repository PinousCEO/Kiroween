using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BlackGate {
public partial class BlackGateGame {
    string Evidence=>Path.GetFullPath(Path.Combine(Application.dataPath,"../QA"));
    readonly List<float> frameSamples=new List<float>();
    void LateUpdate(){if(rehearsal)frameSamples.Add(Time.unscaledDeltaTime*1000);}
    IEnumerator Capture(string label){
        Directory.CreateDirectory(Evidence);
        yield return new WaitForEndOfFrame();
        var image=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Evidence,label+".png"),image.EncodeToPNG());Destroy(image);
    }
    void Require(bool check,string reason){
        if(check)return;
        Debug.LogError("GATE REHEARSAL FAILED "+reason);Application.Quit(3);throw new InvalidOperationException(reason);
    }
    void LookAt(Vector3 point){
        Vector3 a=Quaternion.LookRotation(point-sim.eye).eulerAngles;
        simYaw=a.y;simPitch=Mathf.DeltaAngle(0,a.x);sim.forward=(point-sim.eye).normalized;
    }
    IEnumerator Until(Func<bool> condition,string reason){
        float limit=Time.realtimeSinceStartup+15;
        while(!condition()&&Time.realtimeSinceStartup<limit)yield return null;
        Require(condition(),reason);
    }
    IEnumerator Rehearse(){
        yield return new WaitForSeconds(1);
        yield return Capture("01-cipher");
        for(int i=0;i<3;i++)s.rings[i]=script.key[i];
        Handshake();yield return new WaitForSeconds(2.5f);
        Require(s.page==Page.Network,"handshake");
        yield return Capture("02-network");Open(0);yield return Until(()=>Active&&gaze.seen&&dwell>=.9f,"statue ready");yield return Capture("02b-gargoyle");
        Require(gaze.seen,"initial statue visibility");PlayTick(0,true);
        yaw=150;yield return new WaitForSeconds(.75f);Require(C.breaks==1,"PC camera loss");
        yaw=0;yield return new WaitForSeconds(1.5f);PlayTick(0,true);
        sim.tracked=false;float before=s.elapsed;simYaw=175;yield return new WaitForSeconds(.75f);Require(s.elapsed==before&&C.breaks==1,"tracking freeze");
        sim.tracked=true;yield return new WaitForSeconds(4);
        Require(C.entityLocation==Place.Room&&C.puzzleState==2,"head turn invasion independent from verification");
        LookAt(RoomPoint());yield return new WaitForSeconds(1.4f);PlayTick(0,true);Require(C.Verified,"room glyph");
        Network();yield return Until(()=>s.page==Page.Network,"return from statue");simYaw=simPitch=0;Open(1);yield return Until(()=>s.active==1&&gaze.seen,"enter interview");
        sim.eye.x=-.065f;yield return new WaitForSeconds(.6f);sim.eye.x=.065f;yield return new WaitForSeconds(.6f);
        Require(C.clues==3,"both collar marks");yield return Capture("03-watcher");
        Submit("WRONG");Require(!C.Verified,"wrong answer");
        Submit(string.Join(" ",FileDef.glyphs));yield return new WaitForSeconds(1.65f);yield return Capture("04-crossing");
        yield return new WaitForSeconds(1.8f);Require(C.Verified&&C.entityLocation==Place.Room,"empty chair");
        Network();yield return Until(()=>s.page==Page.Network,"return from interview");Open(2);yield return Until(()=>s.active==2,"open service void");
        walk.z=1.65f;yield return null;PlayTick(0,true);Require(s.cue==Cue.Trail,"trace inspection");
        for(int i=0;i<3;i++){LookAt(RoomPoint());yield return new WaitForSeconds(.15f);PlayTick(0,true);}
        Require(s.cue==Cue.Drop,"overhead record");yield return Until(()=>s.cue==Cue.Still,"landing");
        Network();yield return Until(()=>s.page==Page.Network,"return from trail");Open(3);yield return Until(()=>s.page==Page.Recovery,"open reverse node");
        for(int i=0;i<3;i++){LookAt(RoomPoint());yield return new WaitForSeconds(.15f);PlayTick(0,true);Require(s.cue==Cue.Return,"reversal "+i);yield return Until(()=>s.cue==Cue.Still,"complete reverse "+i);}
        Require(s.page==Page.Result&&Array.TrueForAll(s.cells,c=>c.containmentState==Seal.Restored),"final seal");
        yield return Capture("05-result");Restart();Require(s.page==Page.Cipher&&s.history.Count==1,"restart");
        frameSamples.Sort();
        float sum=0;foreach(float ms in frameSamples)sum+=ms;
        File.WriteAllText(Path.Combine(Evidence,"timing.txt"),$"PC simulated walkthrough, including capture stalls, frame cap {Application.targetFrameRate}\n{SystemInfo.graphicsDeviceName} / {Screen.width}x{Screen.height}\nFrames {frameSamples.Count}, mean {sum/frameSamples.Count:F2} ms, p95 {frameSamples[(int)(frameSamples.Count*.95f)]:F2} ms\n");
        Debug.Log("GATE REHEARSAL PASSED");Application.Quit();
    }
}
}
