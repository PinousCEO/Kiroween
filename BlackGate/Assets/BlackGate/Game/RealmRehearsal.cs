using System;
using System.Collections;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        // Fixed encounter layouts put the consequence in view; cards, simulation,
        // gestures, health, clocks, networking and both renderers remain live.
        void SetRealmEncounter(RogueRun run, RogueAugment card, float now)
        {
            Vector3[] positions = {
                new Vector3(-.294f,.046f,-.184f), new Vector3(.152f,.201f,-.164f),
                new Vector3(-.081f,.035f,.168f), new Vector3(.058f,-.014f,.211f)
            };
            for (int i=0; i<run.enemies.Length; i++)
            {
                var enemy=run.enemies[i];
                enemy.state=i<2?RogueEnemyState.Escaped:RogueEnemyState.Inside;
                enemy.seed=610+i; enemy.kind=i==0?RogueKind.Ghost:i==1?RogueKind.Wraith:RogueKind.Pumpkin;
                enemy.start=positions[i]; enemy.end=enemy.start+new Vector3(i%2==0?.013f:-.021f,.003f,.006f);
                enemy.at=now; enemy.duration=12; enemy.hitAt=-100; enemy.hp=enemy.maxHp=6;
                enemy.radius=i==0?.035f:i==1?.032f:.037f;
            }
            if (card==RogueAugment.Aegis)
            {
                var attacker=run.enemies[0];
                attacker.start=new Vector3(-.306f,.06f,-.124f);
                attacker.end=sim.eye+new Vector3(-.045f,-.067f,.23f);
                attacker.duration=2.06f;
            }
        }

        IEnumerator TestRealmMagic()
        {
            evidenceFolder="RealmMagic";Directory.CreateDirectory(Evidence);
            foreach(string name in new[]{"FAILED.txt","PASSED.txt"})File.Delete(Path.Combine(Evidence,name));
            motionStep=1f/30;yield return Until(()=>Rogue!=null,"room magic opening");
            roomView=true;roomCam.fieldOfView=48;sim.eye=sim.seat;SimLook(Vector3.zero);
            const int actFrames=146,castFrame=62;
            bool film=Arg("-gate-film");
            string frames=Path.Combine(Path.GetTempPath(),"blackgate-realm-"+System.Diagnostics.Process.GetCurrentProcess().Id);
            if(film){Directory.CreateDirectory(frames);Debug.Log("REALM MAGIC FRAMES "+frames);}
            int frame=0,maxPacket=0;
            var markers=new StringBuilder("startFrame\tcastFrame\tcard\tseed\troomView\n");
            var outcomes=new StringBuilder("card\ttransferredCreatures\tarchiveDamage\tpeakDatagram\n");
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                using(var host=new GateLink(false,0))
                using(var guest=new GateLink(true,host.BoundPort,IPAddress.Loopback))
                foreach(var card in new[]{RogueAugment.Lance,RogueAugment.Nova,RogueAugment.Chain,RogueAugment.Aegis,RogueAugment.Recall})
                {
                    var run=OpeningFor(card);roguePayload[0]=run;RecordRogueInput();s.Touch();
                    var spell=RogueRun.CardSpell((int)card);
                    int slot=Array.IndexOf(run.choices,(int)card);
                    Vector3 button=RogueDraft.Center(slot,sim.size);
                    RogueTestAim(button);sim.selectRayValid=false;
                    markers.AppendLine(frame+"\t"+(frame+castFrame)+"\t"+RogueRun.CardName((int)card)+"\t"+run.seed+"\tSimulated");
                    bool wireEffect=false,wireMove=false;
                    GateWire proof=null;
                    for(int local=0;local<actFrames;local++,frame++)
                    {
                        if(local==24)
                        {
                            Require(RogueAimedCard==slot,"physical card focus "+card);
                            sim.selectOrigin=sim.hand;sim.selectDirection=(button-sim.hand).normalized;
                            sim.selectRayValid=true;sim.selectSerial++;
                        }
                        if(local==26)
                        {
                            Require(run.phase==RoguePhase.Wave && run.Rank(card)==1,"physical card pick "+card);
                            SetRealmEncounter(run,card,s.cueTime);sim.selectRayValid=false;
                        }
                        if(local>=27 && local<=castFrame)
                        {
                            // A small real head translation around a fixed monitor
                            // shows the different depths before the player acts.
                            float lean=Mathf.Sin(Mathf.PI*(local-27)/(castFrame-27));
                            sim.eye=sim.seat+Vector3.right*(lean*.024f);SimLook(Vector3.zero);
                            Vector3 aim=card==RogueAugment.Lance || card==RogueAugment.Chain
                                ? run.enemies[0].Position(s.cueTime) : new Vector3(-.025f,.02f,.155f);
                            RogueTestAim(aim);
                            if(local==castFrame)
                            {
                                if(card==RogueAugment.Recall)sim.recallSerial++;
                                else FireAtRogue(aim);
                            }
                        }
                        host.Tick(null,Snapshot());guest.Tick(sim,null);
                        maxPacket=Math.Max(maxPacket,host.LastPacketSize);
                        if(guest.wire?.rogue is RogueRun copy && copy.seed==run.seed && copy.phase==RoguePhase.Wave)
                        {
                            var relay=RealmProofCast(copy,spell);
                            wireEffect |= card==RogueAugment.Recall?copy.recallAt>=run.phaseAt:relay!=null;
                            wireMove |= Array.Exists(copy.enemies,e=>e.seed>=610 && e.seed<=611 && e.state==RogueEnemyState.Returning);
                            if(proof==null && relay!=null && guest.wire.cueTime>=relay.realmAt)
                                proof=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(guest.wire));
                        }
                        yield return new WaitForEndOfFrame();
                        if(local==castFrame-4 && card!=RogueAugment.Aegis)
                        {
                            var outer=run.enemies[0];
                            var p=outer.Position(s.cueTime);
                            float U(Vector3 position)=>roomCam.WorldToViewportPoint(gate.frame.TransformPoint(position)).x;
                            float left=Mathf.Min(U(new Vector3(-sim.size.x*.5f,sim.size.y*.5f,0)),
                                U(new Vector3(-sim.size.x*.5f,-sim.size.y*.5f,0)));
                            float edge=U(p+Vector3.right*(outer.radius*1.2f));
                            Require(U(p-Vector3.right*outer.radius*1.2f)>.004f && edge<left-.009f,
                                "approaching ghost is wholly in room with free space to bezel "+card+" "+edge+"/"+left);
                        }
                        bool pair=local==castFrame-4 || local==castFrame+13 || local==castFrame+35;
                        if(film || pair)
                        {
                            byte[] data=RoguePicture(roomCam,target,image);
                            if(film)File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),data);
                            if(pair)
                            {
                                string path=Path.Combine(Evidence,card+"-"+local);
                                File.WriteAllBytes(path+"-room.jpg",data);
                                File.WriteAllBytes(path+"-monitor.jpg",RoguePicture(pcCam,target,image));
                            }
                        }
                        yield return null;
                    }
                    bool transfers=card==RogueAugment.Lance || card==RogueAugment.Nova || card==RogueAugment.Recall;
                    int moved=Array.FindAll(run.enemies,e=>(e.seed==610 || e.seed==611) && e.state==RogueEnemyState.Inside && e.Position(s.cueTime).z>0).Length;
                    int damage=12-run.enemies[2].hp-run.enemies[3].hp;
                    Require(wireEffect && maxPacket<8192,"visible event delivered to remote snapshot "+card);
                    if(transfers)Require(wireMove && moved>0,"room creature entered physical aperture then arena "+card);
                    if(card!=RogueAugment.Recall)Require(damage>0,"inside creatures received cross-pane hit "+card);
                    if(card==RogueAugment.Aegis)Require(run.boss.hearts==run.maxHearts && run.aegisBlockAt>run.phaseAt,"real contact intercepted");
                    if(proof!=null)CheckRelayPixels(proof,spell);
                    outcomes.AppendLine(card+"\t"+moved+"\t"+damage+"\t"+maxPacket);
                }
                File.WriteAllText(Path.Combine(Evidence,"chapters.tsv"),markers.ToString());
                File.WriteAllText(Path.Combine(Evidence,"effects.tsv"),outcomes.ToString());
                File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),frame+" simulated frames, 30 Hz, five MR picks. "+maxPacket+" bytes peak loopback.");
                Debug.Log("ROGUE REALM MAGIC PASSED "+frame+" frames");
            }
            finally{RenderTexture.ReleaseTemporary(target);Destroy(image);}
            Application.Quit();
        }

        static RogueCast RealmProofCast(RogueRun run,SpellKind spell)
        {
            if(spell==SpellKind.Aegis && run.seamWard?.hasSeam==true)return run.seamWard;
            return Array.Find(run.casts,c=>c.id>0 && c.spell==spell && c.hasSeam);
        }

        // Compare the normal spell to the same snapshot with just its relay removed.
        // Looking at the renderer names alone would also pass for a clipped-out beam.
        void CheckRelayPixels(GateWire w,SpellKind spell)
        {
            var cast=RealmProofCast(w.rogue,spell);
            Require(cast!=null,"serialized relay "+spell);
            var renderers=gate.frame.GetComponentsInChildren<MeshRenderer>(true);
            var room=Array.Find(renderers,r=>r.name=="Spell ribbons / Room");
            var screen=Array.Find(renderers,r=>r.name=="Spell ribbons / Monitor");
            Require(room && screen,"both spell renderers");
            const int width=400,height=225;
            var probe=new GameObject("Isolated relay probe").AddComponent<Camera>();
            probe.CopyFrom(roomCam);probe.enabled=false;probe.allowHDR=false;
            probe.transform.SetPositionAndRotation(roomCam.transform.position,roomCam.transform.rotation);
            probe.cullingMask=1<<30;probe.clearFlags=CameraClearFlags.SolidColor;probe.backgroundColor=Color.clear;
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(width,height,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;
            try
            {
                Color32[] Render(MeshRenderer r,int side)
                {
                    int layer=r.gameObject.layer;r.gameObject.layer=30;
                    try
                    {
                        gate.Clip(side);probe.targetTexture=target;probe.Render();RenderTexture.active=target;
                        pixels.ReadPixels(new Rect(0,0,width,height),0,0,false);pixels.Apply(false);
                        return pixels.GetPixels32();
                    }
                    finally{r.gameObject.layer=layer;}
                }
                int Changed(Color32[] off,Color32[] on)
                {
                    int count=0;
                    for(int i=0;i<off.Length;i++)
                        if(Math.Abs(off[i].r-on[i].r)+Math.Abs(off[i].g-on[i].g)+Math.Abs(off[i].b-on[i].b)>26)count++;
                    return count;
                }
                int bestRoom=0,bestScreen=0;
                foreach(float age in new[]{.11f,.26f,.46f,.72f})
                {
                    w.cueTime=cast.realmAt+age;cast.hasSeam=false;stage.Apply(w,0);
                    var offRoom=Render(room,-1);var offScreen=Render(screen,1);
                    cast.hasSeam=true;stage.Apply(w,0);
                    bestRoom=Math.Max(bestRoom,Changed(offRoom,Render(room,-1)));
                    bestScreen=Math.Max(bestScreen,Changed(offScreen,Render(screen,1)));
                }
                Require(bestRoom>8 && bestScreen>8,spell+" distinct relay effect drawn in both realms "+bestRoom+"/"+bestScreen);
                Debug.Log($"ROGUE REALM PIXELS {spell} room={bestRoom} monitor={bestScreen}");
            }
            finally
            {
                cast.hasSeam=true;stage.Apply(Snapshot(),0);gate.Clip(-1);RenderTexture.active=active;probe.targetTexture=null;
                RenderTexture.ReleaseTemporary(target);Destroy(pixels);Destroy(probe.gameObject);
            }
        }
    }
}
