using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using BlackGate;

namespace KiroweenPackaging
{
    public static class QuestCourtPlayer
    {
        public static void Build()
        {
            var target=EditorUserBuildSettings.activeBuildTarget;
            bool quest=target==BuildTarget.Android;
            if(!quest && target!=BuildTarget.StandaloneWindows64)throw new Exception("Invalid build target");
            string scenePath=quest?"Assets/BlackGate/QuestGate.unity":"Assets/BlackGate/BlackGate.unity";
            var scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Single);
            var game=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BlackGateGame>(true)).Single();
            if(game.headset!=quest || !game.catalog)throw new Exception("Invalid game scene");
            string output=Environment.GetEnvironmentVariable("KIROWEEN_RELEASE");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            if(!quest)
            {
                BlackGate.EditorTools.RogueRuleChecks.Run();
                CheckFusion(game.catalog);
                CheckSoundBank(Path.GetDirectoryName(Path.GetDirectoryName(output)));
            }
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=new[]{scenePath},target=target,locationPathName=output });
            var summary = report.summary;
            Debug.Log("KIROWEEN QUEST REVIEW " + summary.result + " GUID=" + summary.guid + " errors=" + summary.totalErrors + " size=" + summary.totalSize);
            if (summary.result != BuildResult.Succeeded || summary.totalErrors != 0) throw new Exception("Quest package failed.");
        }
        static void CheckFusion(GateCatalog catalog)
        {
            var parent=new GameObject("Fusion check");
            var run=RogueRun.Create(10);
            run.phase=RoguePhase.Wave;
            var picks=new[]{RogueAugment.Ember,RogueAugment.Frost,RogueAugment.Chain};
            foreach(var pick in picks)run.ranks[(int)pick]=1;
            var shot=run.casts[0];
            shot.id=12;shot.spell=SpellKind.Chain;shot.from=new Vector3(0,0,-.25f);
            shot.to=new Vector3(0,0,.5f);shot.at=2;shot.travel=1;shot.hit=true;
            var wire=new GateWire{cue=(int)Cue.RogueRun,rogueRuns=new[]{run},size=new Vector2(.60f,.34f)};
            var type=typeof(RogueRun).Assembly.GetType("BlackGate.SpellRibbons",true);
            var obj=Activator.CreateInstance(type,new object[]{new Kit(catalog),parent.transform,true,true});
            var mesh=parent.GetComponentsInChildren<MeshFilter>()[0].sharedMesh;
            wire.cueTime=2.53f;
            int oldRoom=0,oldCourt=0;
            foreach(int round in new[]{1,4,7,10})
            {
                run.wave=round;
                type.GetMethod("Begin").Invoke(obj,new object[]{wire});
                type.GetMethod("Draw").Invoke(obj,new object[]{wire});
                var vertices=mesh.vertices;
                int room=vertices.Count(p=>p.z<-.0001f),court=vertices.Count(p=>p.z>.0001f);
                if(round>1 && (room<=oldRoom || court<=oldCourt))
                    throw new Exception("Missing spell bloom growth across glass at round "+round);
                oldRoom=room;oldCourt=court;
            }
            run.wave=1;
            Debug.Log("TEN ROUND BLOOM verified in room and court at rounds 1, 4, 7, 10");
            foreach(float age in new[]{.24f,.70f,1.13f})
            {
                wire.cueTime=2+age;
                type.GetMethod("Begin").Invoke(obj,new object[]{wire});type.GetMethod("Draw").Invoke(obj,new object[]{wire});
                var vs=mesh.vertices;var cs=mesh.colors32;
                foreach(var pick in picks)
                {
                    Color32 wanted=RogueRun.CardInk(pick);
                    if(!Enumerable.Range(0,vs.Length).Any(i=>(age<.3f?vs[i].z<-.02f:vs[i].z>.02f) &&
                        cs[i].r==wanted.r && cs[i].g==wanted.g && cs[i].b==wanted.b && cs[i].a>8))
                        throw new Exception("Missing fusion colour "+pick+" at age "+age);
                }
            }
            shot.id=0;
            run.spell=SpellKind.Echo;
            run.ranks[(int)RogueAugment.Chain]=0;
            run.ranks[(int)RogueAugment.Echo]=1;
            var bomb=run.soulBombs[0];
            foreach(var other in run.soulBombs) other.phase=SoulBombPhase.Recharging;
            bomb.shotId=1; bomb.start=new Vector3(0,0,-.28f); bomb.seam=Vector3.zero;
            bomb.end=new Vector3(0,.08f,.5f); bomb.at=2; bomb.duration=1;
            foreach(float age in new[]{.27f,.79f,1.13f})
            {
                bomb.phase=age<1 ? SoulBombPhase.Flying : SoulBombPhase.Recharging;
                bomb.impactAt=age<1 ? -100 : 3;
                wire.cueTime=2+age;
                type.GetMethod("Begin").Invoke(obj,new object[]{wire});type.GetMethod("Draw").Invoke(obj,new object[]{wire});
                var vs=mesh.vertices;var cs=mesh.colors32;
                foreach(var pick in new[]{RogueAugment.Ember,RogueAugment.Frost,RogueAugment.Echo})
                {
                    Color32 tint=RogueRun.CardInk(pick);
                    if(!Enumerable.Range(0,vs.Length).Any(i=>(age<.5f?vs[i].z<-.02f:vs[i].z>.02f) &&
                        cs[i].r==tint.r && cs[i].g==tint.g && cs[i].b==tint.b && cs[i].a>8))
                        throw new Exception("Soul bomb missing "+pick+" at "+age);
                }
            }
            Debug.Log("KIROWEEN SOUL BOMB three colours verified before glass, behind glass, and at detonation");
            UnityEngine.Object.DestroyImmediate(parent);
            Debug.Log("KIROWEEN FUSION VERIFIED room, monitor and impact: ember, frost, chain");
        }
        static void CheckSoundBank(string stage)
        {
            var root=new GameObject("Sound check");
            var sound=new Sound(root.transform,true);
            var run=RogueRun.Create(8);
            var w=new GateWire {cue=(int)Cue.RogueRun,rogueRuns=new[]{run}};
            sound.Tick(w,null,0,1,true);
            var sources=root.GetComponentsInChildren<AudioSource>();
            var mix=new RogueSound(sound);
            run.phase=RoguePhase.Boss;
            run.boss.Change(HuntPhase.Summon,1);
            w.cueTime=1;mix.Tick(w);
            if(!sources.Any(x=>x.clip && x.clip.name=="BossAppear"))throw new Exception("Missing boss entrance audio");
            w.cueTime=2;run.boss.hurtAt=2;mix.Tick(w);
            if(!sources.Any(x=>x.clip && x.clip.name=="PlayerHurt"))throw new Exception("Missing actual damage audio");
            w.cueTime=2.2f;run.boss.glassAt=w.cueTime;mix.Tick(w);
            if(!sources.Any(x=>x.clip && x.clip.name=="BossGlassBreak"))throw new Exception("Missing glass audio");
            string dir=Path.Combine(stage,"SFX");Directory.CreateDirectory(dir);
            foreach(Sound.Clip id in Enum.GetValues(typeof(Sound.Clip)))
            {
                if(id<Sound.Clip.TitleBeat)continue;
                sound.Play(id,Vector3.forward,false,.8f);
                var clip=sources.First(x=>x.clip && x.clip.name==id.ToString()).clip;
                if(!AssetDatabase.GetAssetPath(clip).Contains("/Resources/RogueFoley/"))
                    throw new Exception("Played synthetic fallback instead of packaged recording: "+id);
                float[] data=new float[clip.samples];
                if(!clip.GetData(data,0) || !data.Any(x=>Math.Abs(x)>.02f))throw new Exception("Silent clip "+id);
                using(var writer=new BinaryWriter(File.Create(Path.Combine(dir,id+".wav"))))
                {
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+2*data.Length);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);
                    writer.Write(clip.frequency);writer.Write(clip.frequency*2);writer.Write((short)2);writer.Write((short)16);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(data.Length*2);
                    foreach(float sample in data)writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-1,1)*32767));
                }
            }
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("KIROWEEN SOUND BANK VERIFIED "+Directory.GetFiles(dir,"*.wav").Length);
        }
    }

}
