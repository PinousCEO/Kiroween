using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
namespace BlackGate {
public partial class BlackGateGame : MonoBehaviour {
    public bool headset;
    Story script;Session s;
    GateBoundary gate;GateStage stage;GateArt art;GateLink link;QuestSurvey survey;
    Camera cam;HeadSample head,sim;GateWire wire;
    readonly ObservationLatch gaze=new ObservationLatch();
    Vector3 walk, smoothEye;
    float yaw,pitch,simYaw,simPitch,dwell,saveAt,transition,frameMs;
    bool live,paused,debug,panel=true,returnAfter,simRoom,backFold,hasEye,textFocus,rehearsal,lab;
    int selected,opening=-1;
    string feedback="",answer="";
    float volume=.7f,intensity=.9f,flash=.3f;
    static readonly Vector3 Prison=new Vector3(0,.92f,3.4f);
    string SavePath=>Path.GetFullPath(Path.Combine(Application.dataPath,"../UserData",lab?"black-gate-lab.json":"black-gate-v1.json"));
    CellRecord C=>s.cells[s.active];
    CellFile FileDef=>script.cells[s.active];
    bool Active=>s.active>=0&&s.active<s.cells.Length;
    bool Frozen=>paused||!head.tracked;
    static Keyboard Keys=>Keyboard.current;
    bool Press(Key k)=>Keys!=null&&Keys[k].wasPressedThisFrame;
    bool Hold(Key k)=>Keys!=null&&Keys[k].isPressed;
    void Awake(){
        cam=Camera.main;Application.runInBackground=true;Application.targetFrameRate=headset?72:60;
        script=JsonUtility.FromJson<Story>(Resources.Load<TextAsset>("Casefile").text);
        gate=new GateBoundary(Specimen.Joint(null,"Physical display",Vector3.zero));
        art=new GateArt();stage=new GateStage(gate,art);
        sim=new HeadSample{eye=new Vector3(0,0,-.68f),seat=new Vector3(0,0,-.68f),forward=Vector3.forward,size=gate.size,tracked=true,
            desk=new Vector3(.17f,-.21f,-.2f),behind=new Vector3(0,-.11f,-1.55f),ceiling=new Vector3(.03f,.82f,-.65f),landing=new Vector3(.14f,-.33f,-.25f)};
        head=sim;wire=new GateWire{entity=-1,paused=true};s=new Session();
        try{link=new GateLink(headset);}catch(Exception e){feedback="LAN unavailable: "+e.Message;}
        if(headset){survey=new QuestSurvey(gate,cam);return;}
        rehearsal=Array.IndexOf(Environment.GetCommandLineArgs(),"-gate-rehearsal")>=0;
        lab=Application.isEditor||Array.IndexOf(Environment.GetCommandLineArgs(),"-gate-dev")>=0;
        try{if(!rehearsal&&File.Exists(SavePath)){var loaded=JsonUtility.FromJson<Session>(File.ReadAllText(SavePath));if(loaded!=null&&loaded.cells?.Length==3)s=loaded;}}catch(Exception e){Debug.LogWarning(e.Message);}
        live=PlayerPrefs.GetInt("gateQuest",0)==1;
        if(s.history.Count==0)Say(script.operatorName,script.mission);
        ResetCamera();
        if(rehearsal){live=false;StartCoroutine(Rehearse());}
    }
    void Save(){
        if(headset||s==null||rehearsal)return;
        try{Directory.CreateDirectory(Path.GetDirectoryName(SavePath));string tmp=SavePath+".pending";File.WriteAllText(tmp,JsonUtility.ToJson(s));if(File.Exists(SavePath))File.Replace(tmp,SavePath,null);else File.Move(tmp,SavePath);}
        catch(Exception e){Debug.LogWarning(e.Message);}
    }
    void OnApplicationPause(bool p){if(p){Save();paused=true;}}
    void OnApplicationQuit(){Save();}
    void OnDestroy(){link?.Dispose();survey?.Dispose();art?.Dispose();Shader.SetGlobalFloat("_GateSide",0);}
    void Say(string who,string body){s.history.Add(new Dispatch{sender=who,body=body,delay=.55f,stamp=DateTime.Now.ToString("HH:mm")});chatScroll.y=100000;s.version++;}
    void Log(string text){feedback=text;Say("SYSTEM",text);}
    void ResetCamera(){walk=new Vector3(0,1.03f,.1f);yaw=pitch=0;simRoom=false;gaze.Reset();dwell=0;answer="";}
    void Open(int i){
        if(i<0||i>3||!s.Unlocked(i)||transition>0)return;
        selected=i;opening=i;backFold=false;transition=.72f;
    }
    void Enter(int i){
        s.active=i==3?s.reverseIndex:i;ResetCamera();
        if(i==3){s.page=Page.Recovery;Say("SYSTEM",script.repair);}
        else{s.page=Page.Cell;C.visited=true;Say(script.operatorName,FileDef.task);}
        s.narrativePhase=Mathf.Max(s.narrativePhase,i+1);s.version++;Save();
    }
    void Network(){
        if(s.cue!=Cue.Still)return;
        if(s.active==0&&C.Verified&&C.entityLocation==Place.Prison){returnAfter=true;s.Cross(0);return;}
        backFold=true;transition=.55f;opening=-1;
    }
    void Verify(){
        s.Verify(s.active);Say(script.operatorName,script.breach);feedback="Record accepted.";
        if(s.active==1)s.Cross(1);
        if(s.active==2)s.Begin(Cue.Drop);
        Save();
    }
    void Update(){
        float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
        frameMs=Mathf.Lerp(frameMs,Time.unscaledDeltaTime*1000,.08f);
        if(headset){
            survey.Tick(link!=null&&link.Fresh);link?.Tick(survey.sample,null);
            var remote=link?.wire;
            if(remote!=null){var copy=remote;float saved=copy.elapsed;copy.elapsed=link.DisplayTime;
                stage.Desk(survey.sample.desk);
                if(!survey.sample.tracked)copy=new GateWire{entity=-1,paused=true};
                stage.Draw(copy,true,false,false,Prison,gate.size.x);remote.elapsed=saved;
            }else stage.Draw(wire,true,false,false,Prison,gate.size.x);
            return;
        }
        if(lab&&Press(Key.F1)){debug=!debug;}
        if(Press(Key.Escape)){if(debug)debug=false;else paused=!paused;}
        if(!textFocus&&Press(Key.Tab))panel=!panel;
        if(!live&&!paused&&!textFocus){
            simYaw+=((Hold(Key.RightArrow)?1:0)-(Hold(Key.LeftArrow)?1:0))*100*dt;
            simPitch=Mathf.Clamp(simPitch+((Hold(Key.DownArrow)?1:0)-(Hold(Key.UpArrow)?1:0))*85*dt,-89,89);
            sim.forward=Quaternion.Euler(simPitch,simYaw,0)*Vector3.forward;
            sim.eye.x=Mathf.Clamp(sim.eye.x+((Hold(Key.Period)?1:0)-(Hold(Key.Comma)?1:0))*.22f*dt,-.21f,.21f);
            if(Press(Key.Home)){simYaw=simPitch=0;sim.forward=Vector3.forward;sim.eye.x=0;}
            if(Press(Key.V))simRoom=!simRoom;
        }
        head=live?(link?.head??new HeadSample()):sim;
        if(live && (link==null||!link.Fresh))head.tracked=false;
        if(head.tracked){
            gate.size=head.size;
            smoothEye=hasEye?Vector3.Lerp(smoothEye,head.eye,1-Mathf.Exp(-dt*19)):head.eye;hasEye=true;
        }
        if(!paused){
            foreach(var m in s.history){if(m.delay>0)m.delay-=dt;else m.typed=Mathf.Min(m.body.Length,m.typed+dt*42);}
        }
        if(!Frozen){
            if(transition>0){transition-=dt;if(transition<=0){transition=0;if(backFold){s.page=Page.Network;s.active=-1;ResetCamera();Save();}else Enter(opening);}}
            if(s.page==Page.Cell&&!textFocus&&!debug&&!simRoom&&s.cue==Cue.Still)Explore(dt);
        }
        bool cross=s.cue==Cue.Exit||s.cue==Cue.Return;
        bool roomView=!live&&simRoom;
        cam.rect=cross||roomView?new Rect(0,0,1,1):new Rect(0,.14f,panel?.70f:1,.74f);
        cam.ResetProjectionMatrix();
        if(cross&&!roomView){
            gate.Project(cam,smoothEye);
            if(s.cue==Cue.Exit && s.elapsed<.55f){
                float f=Mathf.SmoothStep(0,1,s.elapsed/.55f);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(walk,smoothEye,f),Quaternion.Slerp(Quaternion.Euler(pitch,yaw,0),Quaternion.identity,f));
                var archive=Matrix4x4.Perspective(cam.fieldOfView,cam.aspect,cam.nearClipPlane,cam.farClipPlane);
                var projection=cam.projectionMatrix;
                for(int j=0;j<16;j++)projection[j]=Mathf.Lerp(archive[j],projection[j],f);
                cam.projectionMatrix=projection;
            }
        }
        else if(roomView)cam.transform.SetPositionAndRotation(head.eye,Quaternion.LookRotation(head.forward));
        else cam.transform.SetPositionAndRotation(walk,Quaternion.Euler(pitch,yaw,0));
        if(!Frozen){s.elapsed+=dt;PlayTick(dt,!debug&&!textFocus&&Press(Key.E));}
        wire=Snapshot();link?.Tick(null,wire);
        stage.Desk(head.desk);stage.Draw(wire,roomView,!live,s.page==Page.Cell,PrisonPosition(),gate.size.x);
        if(Time.unscaledTime>saveAt){saveAt=Time.unscaledTime+2;Save();}
    }
    void Explore(float dt){
        if(Mouse.current!=null&&Mouse.current.rightButton.isPressed){
            Vector2 look=Mouse.current.delta.ReadValue()*.14f;yaw+=look.x;pitch=Mathf.Clamp(pitch-look.y,-70,70);
        }
        var dir=new Vector3((Hold(Key.D)?1:0)-(Hold(Key.A)?1:0),0,(Hold(Key.W)?1:0)-(Hold(Key.S)?1:0));
        walk+=Quaternion.Euler(0,yaw,0)*dir.normalized*dt*1.4f;
        walk.x=Mathf.Clamp(walk.x,-2.8f,2.8f);walk.z=Mathf.Clamp(walk.z,-.36f,5.5f);
    }
    Vector3 PrisonPosition()=>Prison+(s.active==0&&Active?new Vector3(.17f*C.breaks,-.04f,-.32f*C.breaks):Vector3.zero);
    Vector3 RoomPoint(){
        if(s.active==0)return head.behind;
        if(s.active==1)return head.desk+Vector3.up*.19f;
        if(s.cue==Cue.Drop){
            Vector3 landing=head.landing+Vector3.up*.14f;
            Vector3 above=new Vector3(landing.x,head.ceiling.y,landing.z);
            if(s.elapsed<.98f)return Vector3.Lerp(head.ceiling,above,Mathf.SmoothStep(0,1,(s.elapsed-.68f)/.3f));
            return Vector3.Lerp(above,landing,Mathf.SmoothStep(0,1,(s.elapsed-.98f)/.39f));
        }
        if(s.page==Page.Recovery||C.Verified)return head.landing+Vector3.up*.14f;
        if(C.puzzleState==0)return new Vector3(gate.size.x*.48f,.02f,-.025f);
        if(C.puzzleState==1)return Vector3.Lerp(head.desk,head.ceiling,.38f)+Vector3.right*.23f;
        return head.ceiling;
    }
    bool Faces(Vector3 point,float cone)=>Vector3.Angle(head.forward,point-head.eye)<cone;
    bool Observe(){
        if(!Active)return false;
        if(C.entityLocation==Place.Room||s.page==Page.Recovery)return Faces(RoomPoint(),20);
        if(simRoom)return false;
        var vp=cam.WorldToViewportPoint(PrisonPosition()+Vector3.up*.1f);
        if(vp.z<=0||vp.x<0||vp.x>1||vp.y<0||vp.y>1)return false;
        var rect=cam.rect;
        var pixel=new Vector3((rect.x+rect.width*vp.x-.5f)*gate.size.x,(rect.y+rect.height*vp.y-.5f)*gate.size.y,0);
        return Faces(pixel,13);
    }
    void PlayTick(float dt,bool record){
        if(s.cue==Cue.Fracture && s.elapsed>2.2f){s.page=Page.Network;s.Begin(Cue.Still);Say("SYSTEM",script.connected);return;}
        if(!Active)return;
        if(s.cue==Cue.Exit){
            if(s.active==1&&s.elapsed>.95f)s.scar=true;
            if(s.elapsed>3){s.Arrive(s.active);if(returnAfter){returnAfter=false;Network();}Save();}return;
        }
        if(s.cue==Cue.Return){
            if(s.elapsed>3){s.Restore(s.active);s.reverseIndex++;if(s.reverseIndex==3){s.page=Page.Result;s.active=-1;s.scar=false;s.cracked=false;s.narrativePhase=6;}
                else{s.active=s.reverseIndex;gaze.Reset();feedback=script.repair;}Save();}return;
        }
        if(s.cue==Cue.Drop||s.cue==Cue.Edge||s.cue==Cue.Desk){if(s.elapsed>2.4f){s.Begin(Cue.Still);C.threat=Threat.Dormant;}return;}
        if(s.page==Page.Recovery){
            if(record&&Faces(RoomPoint(),23)){C.entityLocation=Place.Returning;C.threat=Threat.Recovering;s.Begin(Cue.Return);Save();}
            else if(record)feedback="Face the subject, then press E.";return;
        }
        if(s.page!=Page.Cell)return;
        bool changed=gaze.Step(Observe(),dt);
        dwell=gaze.seen?dwell+dt:0;
        if(s.active==0){
            if(changed&&gaze.seen)C.learned=true;
            if(changed&&!gaze.seen&&C.learned&&C.entityLocation==Place.Prison){
                C.breaks++;feedback="Stone displaced.";if(C.breaks>=2)s.Cross(0);
            }
            if(record&&!C.Verified){
                if(!gaze.seen||dwell<.85f){feedback="Keep the effigy in view until the mark clears.";return;}
                feedback="Recorded "+FileDef.glyphs[C.puzzleState];dwell=0;
                if(++C.puzzleState>=3)Verify();
            }
        }
        if(s.active==1&&!C.Verified && gaze.seen){
            float lean=head.eye.x-head.seat.x;
            int clue=lean<-.045f?1:lean>.045f?2:0;
            if(clue!=0&&(C.clues&clue)==0){if(C.clues==0)Say("UNKNOWN",script.follow);C.clues|=clue;C.puzzleState=C.clues==3?2:1;}
        }
        if(s.active==2&&!C.Verified&&record){
            if(C.entityLocation==Place.Prison){
                var plate=new Vector3(0,.64f,2.6f);var v=cam.WorldToViewportPoint(plate);
                if(Vector3.Distance(walk,plate)>1.5f||v.z<0||Mathf.Abs(v.x-.5f)>.32f){feedback="Approach the marked plate and face it.";return;}
                s.Arrive(2);s.Begin(Cue.Trail);Say("UNKNOWN",script.unknown);return;
            }
            if(!Faces(RoomPoint(),19)){feedback="Turn toward the contact sound.";return;}
            feedback="Recorded "+FileDef.glyphs[C.puzzleState];
            if(++C.puzzleState>=3)Verify();else s.Begin(Cue.Trail);
        }
    }
    void Submit(string value){
        if(!Active||s.active!=1||C.Verified)return;
        if(C.clues!=3){feedback="Read both collar marks first.";return;}
        if(value.Trim().ToUpperInvariant()!=string.Join(" ",FileDef.glyphs)){feedback="Order mismatch. Review left, then right.";return;}
        Say("YOU",value);Verify();GUI.FocusControl(null);
    }
    GateWire Snapshot(){
        Vector3 target=Active?RoomPoint():Vector3.zero;
        if(s.cue==Cue.Edge)target=new Vector3(gate.size.x*.52f,0,-.06f);
        if(s.cue==Cue.Desk)target=head.desk+new Vector3(Mathf.Sin(s.elapsed*2)*.11f,.13f,0);
        int resident=0,restored=0;
        for(int i=0;i<s.cells.Length;i++){if(s.cells[i].entityLocation==Place.Room)resident|=1<<i;if(s.cells[i].containmentState==Seal.Restored)restored|=1<<i;}
        return new GateWire{roomMask=resident,restoredMask=restored,behind=head.behind,desk=head.desk,landing=head.landing,entity=s.active,cue=(int)s.cue,version=s.version,glyph=Active?C.puzzleState+(C.entityLocation==Place.Room?10:0):0,cracked=s.cracked,scar=s.scar,
            elapsed=s.elapsed,paused=Frozen,target=target,eye=smoothEye,intensity=intensity,volume=volume,observed=gaze.seen,lean=head.eye.x-head.seat.x};
    }
}
}
