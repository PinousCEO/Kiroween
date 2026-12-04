using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        void SimCast(Vector3 direction)
        {
            sim.castOrigin=sim.eye+Vector3.down*.075f;
            sim.castDirection=direction.normalized; sim.castSerial++;
        }
        void CastAt(Vector3 p) => SimCast(p-(sim.eye+Vector3.down*.075f));
        int NextGhost(GateWire scene)
        {
            int best=-1;float angle=181;
            for(int i=0;i<GhostPortal.Count;i++)
            {
                if(round.capture[i]>=0)continue;
                Vector3 p=GhostPortal.Position(scene,i,s.cueTime,out _);
                float a=Vector3.Angle(sim.forward,p-sim.eye);
                if(a<angle){angle=a;best=i;}
            }
            return best;
        }
        void FollowHunt(Vector3 p)
        {
            var rotation=Quaternion.LookRotation(p-sim.eye).eulerAngles;
            simYaw=Mathf.MoveTowardsAngle(simYaw,rotation.y,3.8f);
            simPitch=Mathf.MoveTowardsAngle(simPitch,Mathf.DeltaAngle(0,rotation.x),3.8f);
        }

        IEnumerator TestGhostHunt()
        {
            evidenceFolder="GhostHunt";Directory.CreateDirectory(Evidence);
            string failed=Path.Combine(Evidence,"FAILED.txt");
            if(File.Exists(failed))File.Delete(failed);
            var stroke=new PalmStroke();
            Vector3 eye=Vector3.zero, wrist=new Vector3(.12f,-.11f,.24f);
            int strokes=0;
            for(int i=0;i<36;i++)
                if(stroke.Sample(wrist+Vector3.forward*Mathf.Min(.18f,i*.014f),eye,i/72f,out _))strokes++;
            Require(strokes==1,"one advancing wrist stroke, no repeated casts on hold");
            stroke.Reset();strokes=0;
            for(int i=0;i<20;i++) if(stroke.Sample(wrist+Vector3.forward*i*.012f,Vector3.forward*i*.012f,1+i/72f,out _))strokes++;
            Require(strokes==0,"whole-body movement does not launch a cast");
            motionStep=1f/30;
            yield return Until(()=>s.cue==Cue.GhostHunt,"default hunt entry");
            var film=Arg("-gate-film");
            string frames=Path.Combine(Path.GetTempPath(),"blackgate-hunt-"+System.Diagnostics.Process.GetCurrentProcess().Id);
            RenderTexture target=null;Texture2D image=null;
            if(film)
            {
                Directory.CreateDirectory(frames);Debug.Log("HUNT FRAMES "+frames);
                target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            }
            roomView=true;roomCam.fieldOfView=65;
            bool checkedIdle=false,checkedHit=false,checkedEvade=false,checkedCrack=false;
            float next=1.55f;int frame=0, goal=-1;
            while(s.cueTime<85 && !(round.phase==HuntPhase.Won && s.cueTime-round.phaseAt>1.40f))
            {
                var phase=round.phase;float t=s.cueTime;
                if(phase==HuntPhase.Hunt)
                {
                    if(!checkedIdle && t>1){Require(round.caught==0,"no captures without a cast");SimCast(Vector3.down);checkedIdle=true;}
                    if(t>1.48f && round.caught==0)Require(!round.castHit,"miss leaves ghosts in the room");
                    if(goal<0 || round.capture[goal]>=0)goal=NextGhost(Snapshot());
                    if(goal>=0)
                    {
                        var p=GhostPortal.Position(Snapshot(),goal,t,out _);
                        FollowHunt(p);
                        if(t>next && Vector3.Angle(sim.forward,p-sim.eye)<9)
                        { CastAt(p);next=t+.78f; }
                    }
                    else FollowHunt(Vector3.zero);
                }
                else
                {
                    FollowHunt(Vector3.zero);
                    if(phase==HuntPhase.Windup && round.attacks>=2 && t-round.phaseAt>.26f)
                    {
                        float sign=round.target.x>0 ? -1 : 1;
                        sim.eye.x=Mathf.MoveTowards(sim.eye.x,sim.seat.x+sign*.19f,.014f);
                    }
                    if(phase==HuntPhase.Recover && t-round.phaseAt>.51f && t>next)
                    {
                        if(round.attacks==1){Require(round.hearts==2 && round.glassAt>=0,"glass breaks and one impact takes one heart");checkedHit=true;}
                        if(round.attacks==2){Require(round.hearts==2,"lean evades committed attack");checkedEvade=true;}
                        CastAt(round.BossPosition(sim.size,t));next=t+.5f;
                    }
                    if(phase==HuntPhase.Charge && round.glassAt>=round.phaseAt)checkedCrack=true;
                }
                yield return new WaitForEndOfFrame();
                if(film)
                {
                    pcCam.Render();var old=roomCam.targetTexture;var active=RenderTexture.active;
                    roomCam.targetTexture=target;roomCam.Render();RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);image.Apply(false);
                    roomCam.targetTexture=old;RenderTexture.active=active;
                    File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),image.EncodeToJPG(90));
                }
                frame++;yield return null;
            }
            if(film){target.Release();Destroy(target);Destroy(image);}
            Require(checkedHit && checkedEvade && checkedCrack && round.phase==HuntPhase.Won && round.caught==12 && round.bossHp==0,"hunt to boss victory");
            var remote=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(Snapshot()));
            var idleWire=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(new GateWire{cue=(int)Cue.GhostPortal}));
            Require(idleWire.hunt==null,"cinematic cue survives transport without a hunt");
            Require(remote.hunt.hearts==round.hearts && remote.hunt.capture[11]==round.capture[11],"late headset gets the same result and capture times");
            yield return LockKey(Key.R);
            Require(round.phase==HuntPhase.Hunt && round.caught==0 && round.hearts==3 && round.glassAt<0,"clean replay");
            sim.tracked=false;yield return null;float hold=s.cueTime;
            SimCast(Vector3.forward);yield return new WaitForSeconds(.20f);
            Require(s.cueTime==hold,"tracking loss freezes fight");sim.tracked=true;
            yield return null;yield return null;
            Require(round.castAt<0,"old gesture discarded on recovery");
            // Project a real target through the preview camera and feed a mouse press
            // into the same frame/device path a desktop player uses.
            SimCentre();
            yield return Until(()=>s.cueTime>1.2f,"second hunt ready");
            int clickTarget=NextGhost(Snapshot());
            Vector3 ghost=GhostPortal.Position(Snapshot(),clickTarget,s.cueTime,out _);
            SimLook(ghost);yield return null;yield return null;
            var pointer=InputSystem.AddDevice<Mouse>();pointer.MakeCurrent();
            var pixel=(Vector2)roomCam.WorldToScreenPoint(gate.frame.TransformPoint(ghost));
            void PressAtTarget()
            {
                if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
                pointer.MakeCurrent();
                InputState.Change(pointer,new MouseState{position=pixel}.WithButton(MouseButton.Left));
                InputSystem.onAfterUpdate-=PressAtTarget;
            }
            InputSystem.onAfterUpdate+=PressAtTarget;
            yield return Until(()=>round.caught==1,"click catches a ghost through the preview camera");
            InputSystem.RemoveDevice(pointer);
            // Play a second round at a faster simulation rate and let every attack land.
            motionStep=.095f;SimCentre();
            while(round.caught<GhostPortal.Count && s.cueTime<24f)
            {
                if(s.cueTime>1.1f && s.cueTime-round.castAt>.36f)
                {
                    int i=NextGhost(Snapshot());CastAt(GhostPortal.Position(Snapshot(),i,s.cueTime,out _));
                }
                yield return null;
            }
            yield return Until(()=>round.phase==HuntPhase.Lost,"three unblocked attacks end the run");
            Require(round.hearts==0 && round.attacks==3,"one damage per attack");
            File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),"Simulated hand casts, missed casts, full hunt, glass crossing, damage, dodge, victory, retry, tracking recovery, defeat and snapshot round trip passed.");
            Debug.Log("GHOST HUNT REHEARSAL PASSED");Application.Quit();
        }
    }
}
