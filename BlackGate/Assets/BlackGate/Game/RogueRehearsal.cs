using System;
using System.Collections;
using System.IO;
using System.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        void CheckPullGesture()
        {
            var pull = new RecallPull();
            var start = new Vector3(.13f, -.11f, .34f);
            var inward = new Vector3(-.13f, 0, -.34f).normalized;
            int count = 0;
            for (int i=0; i<32; i++)
                if (pull.Sample(start + inward * Mathf.Min(.16f,i*.008f),Vector3.zero,i/72f,true)) count++;
            Require(count==1,"one recall from one held pinch and inward stroke");
            pull.Reset();
            for (int i=0; i<32; i++)
            {
                var delta = inward*i*.009f;
                Require(!pull.Sample(start+delta,delta,1+i/72f,true),"a head lean cannot fake a pull");
            }
            pull.Reset();
            for (int i=0;i<32;i++)
                Require(!pull.Sample(start+inward*i*.009f,Vector3.zero,2+i/72f,false),"open hand cannot recall");
            var stroke = new PalmStroke();
            count=0;
            for(int i=0;i<42;i++)
                if(stroke.Sample(start+Vector3.forward*Mathf.Min(.2f,i*.015f),Vector3.zero,i/72f,out _)) count++;
            Require(count==1,"one push, one cast, no autofire while holding");
        }

        void RogueTestAim(Vector3 point)
        {
            simAimSet=true; simAim=point;
        }

        IEnumerator RogueClick(Mouse mouse, Vector2 pixel)
        {
            bool sent = false;
            var state = new MouseState { position = pixel };
            void Report()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                mouse.MakeCurrent(); InputState.Change(mouse,state);
                sent = true; InputSystem.onAfterUpdate -= Report;
            }
            foreach (bool down in new[] { false, true, false })
            {
                sent=false; state = new MouseState { position = pixel }.WithButton(MouseButton.Left,down);
                InputSystem.onAfterUpdate += Report;
                yield return Until(()=>sent,"desktop pointer report");
            }
        }

        void FireAtRogue(Vector3 point)
        {
            RogueTestAim(point);
            sim.castOrigin=sim.palm; sim.castDirection=(point-sim.palm).normalized;
            sim.castSerial++;
        }

        void ReadRoguePicture(Camera shown, RenderTexture target, Texture2D buffer)
        {
            if(shown==roomCam) pcCam.Render();
            var old=shown.targetTexture;
            var active=RenderTexture.active;
            try
            {
                shown.targetTexture=target; shown.Render(); RenderTexture.active=target;
                buffer.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false); buffer.Apply(false);
            }
            finally { shown.targetTexture=old; RenderTexture.active=active; }
        }

        byte[] RoguePicture(Camera shown, RenderTexture target, Texture2D buffer)
        {
            ReadRoguePicture(shown,target,buffer);
            return buffer.EncodeToJPG(91);
        }

        void CourtReviewStill(string name)
        {
            var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try
            {
                ReadRoguePicture(pcCam,target,pixels);
                File.WriteAllBytes(Path.Combine(Evidence,name+".jpg"),pixels.EncodeToJPG(96));
            }
            finally{RenderTexture.ReleaseTemporary(target);Destroy(pixels);}
        }

        void ProveRogueCrossing(RogueCast shot)
        {
            // Render only the spell using the same vertices, materials and per-camera clipping as gameplay.
            // A baseline with no shot removes hand runes and idle reticles from the comparison.
            var w=Snapshot(); w.palmValid=false; w.cueTime=shot.at+shot.travel*(-shot.from.z/(shot.to.z-shot.from.z))+.045f;
            var fx=gate.frame.GetComponentsInChildren<MeshRenderer>(true);
            var probe = new GameObject("Both sides of a live hand spell").AddComponent<Camera>();
            probe.CopyFrom(roomCam); probe.enabled=false; probe.clearFlags=CameraClearFlags.SolidColor;
            probe.backgroundColor=Color.clear; probe.allowHDR=false;
            probe.transform.SetPositionAndRotation(roomCam.transform.position,roomCam.transform.rotation);
            probe.cullingMask=1<<30;
            var target=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(640,360,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;
            try
            {
                int CapturePixels(int side,MeshRenderer renderer)
                {
                    int layer=renderer.gameObject.layer;renderer.gameObject.layer=30;
                    try
                    {
                        gate.Clip(side);probe.targetTexture=target;probe.Render();RenderTexture.active=target;
                        image.ReadPixels(new Rect(0,0,640,360),0,0,false); image.Apply(false);
                        int lit=0;foreach(var p in image.GetPixels32()) if(p.r+p.g+p.b>65) lit++;
                        File.WriteAllBytes(Path.Combine(Evidence,side>0?"spell-inside.png":"spell-outside.png"),image.EncodeToPNG());
                        return lit;
                    }
                    finally { renderer.gameObject.layer=layer; }
                }
                var outside=Array.Find(fx,r=>r.name=="Spell ribbons / Room");
                var inside=Array.Find(fx,r=>r.name=="Spell ribbons / Monitor");
                Require(outside && inside,"normal runtime has both calibrated spell renderers");
                var saved=w.rogue.casts;
                try
                {
                    w.rogue.casts=Array.Empty<RogueCast>();
                    stage.Apply(w,0);
                    int baseRoom=CapturePixels(-1,outside), basePC=CapturePixels(1,inside);
                    w.rogue.casts=new[]{shot};
                    stage.Apply(w,0);
                    int room=CapturePixels(-1,outside)-baseRoom, pc=CapturePixels(1,inside)-basePC;
                    Require(pc>6 && room>6,"visible spell on both sides of real aperture: PC "+pc+" room "+room);
                    Debug.Log($"ROGUE CROSSING PC +{pc} pixels / room +{room} pixels above idle on transparent 640x360 renders");
                    CheckQuestSpellLayer(w,probe,target,image);
                    if(Arg("-gate-court-review"))CheckCourtSpellLight(w,shot,target,image);
                }
                finally { w.rogue.casts=saved;stage.Apply(Snapshot(),0); }
            }
            finally
            {
                RenderTexture.active=active; probe.targetTexture=null; RenderTexture.ReleaseTemporary(target);
                Destroy(probe.gameObject); Destroy(image); gate.Clip(-1);
            }
        }

        void CheckCourtSpellLight(GateWire w,RogueCast shot,RenderTexture target,Texture2D image)
        {
            float previous=w.cueTime;
            var path=gate.frame.Find("Halloween spell run/Lantern Court/"+LanternCourt.PathMeshName);
            var material=path.GetComponent<MeshRenderer>().sharedMaterial;
            int property=Shader.PropertyToID("_CourtSpellPoint");
            try
            {
                w.cueTime=shot.at+shot.travel;
                stage.Apply(w,0);
                var point=material.GetVector(property);
                Require(point.z>0 && point.w>0,"real crossing spell illuminates stone behind the glass");
                ReadRoguePicture(pcCam,target,image);
                var lit=image.GetPixels32();
                File.WriteAllBytes(Path.Combine(Evidence,"court-spell-lit.png"),image.EncodeToPNG());
                material.SetVector(property,new Vector4(point.x,point.y,point.z,0));
                ReadRoguePicture(pcCam,target,image);
                var dark=image.GetPixels32();
                File.WriteAllBytes(Path.Combine(Evidence,"court-spell-unlit.png"),image.EncodeToPNG());
                int changed=0;
                for(int i=0;i<lit.Length;i++)
                    if(lit[i].r>=dark[i].r+3 || lit[i].g>=dark[i].g+3 || lit[i].b>=dark[i].b+3)changed++;
                Require(changed>24 && changed<lit.Length*.6f,"localized court bounce pixels "+changed);
                Debug.Log($"ROGUE COURT BOUNCE: {changed}/{lit.Length} pixels gained at least three RGB levels with the same shot, view and clock");
            }
            finally {w.cueTime=previous;stage.Apply(w,0);}
        }

        void CheckQuestSpellLayer(GateWire snapshot, Camera probe, RenderTexture target, Texture2D image)
        {
            var frame=new GameObject("Headset spell rehearsal").transform;
            frame.SetPositionAndRotation(gate.frame.position,gate.frame.rotation);
            var measured=new GateBoundary(frame){size=gate.size};
            var actual=new StageView(measured,catalog,true,casualLaunch:true);
            try
            {
                // Use a round-tripped snapshot; local desktop stand-ins must never be sent to Quest.
                var received=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(snapshot));
                Require(!received.simulatedPalm && actual.preview==null,"wire and headset scene exclude simulated hand and room");
                actual.Apply(received,0);
                foreach(var r in frame.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Require(r.gameObject.layer!=Realm.ScreenLayer,"headset has no inner-display rendering geometry: "+r.name);
                    r.gameObject.layer=30;
                }
                for(int side=-1;side<=1;side+=2)
                {
                    measured.Clip(-1);
                    probe.transform.position=roomCam.transform.position+roomCam.transform.right*(side*.032f);
                    probe.targetTexture=target;probe.Render();RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);image.Apply(false);
                    int clear=0,lit=0;
                    foreach(var c in image.GetPixels32())
                    { if(c.a<3)clear++; if(c.a>10 && c.r+c.g+c.b>65)lit++; }
                    Require(clear>target.width*target.height*.80f && lit>12,"headset-only eye "+side+" clear="+clear+" spell="+lit);
                }
                Debug.Log("ROGUE XR LAYER PASSED: transparent left/right room-only renders from headset snapshot");
            }
            finally {frame.gameObject.SetActive(false);actual.Dispose();Destroy(frame.gameObject);}
        }

        void ReadRoyalPalms(out Vector3 striking,out Vector3 bracing)
        {
            var parts=gate.frame.GetComponentsInChildren<Transform>();
            Vector3 Palm(int layer,string label)
            {
                string rootName=layer==Realm.ScreenLayer ? "Bone King / Monitor" : "Bone King / Room";
                var king=Array.Find(parts,p=>p.name==rootName);
                Require(king,"active "+rootName);
                var marker=Array.Find(king.GetComponentsInChildren<Transform>(true),p=>p.name==label);
                Require(marker,rootName+" / "+label);
                return gate.frame.InverseTransformPoint(marker.position);
            }
            striking=Palm(Realm.RoomLayer,"Striking palm");bracing=Palm(Realm.RoomLayer,"Bracing palm");
            Require(Vector3.Distance(striking,Palm(Realm.ScreenLayer,"Striking palm"))<.002f &&
                Vector3.Distance(bracing,Palm(Realm.ScreenLayer,"Bracing palm"))<.002f,"same skeleton hand pose on both sides of glass");
        }

        Transform RoyalRoot(bool monitor)
        {
            string label=monitor ? "Bone King / Monitor" : "Bone King / Room";
            return Array.Find(gate.frame.GetComponentsInChildren<Transform>(true),part=>part.name==label);
        }

        // Isolate the real runtime meshes under their normal aperture shader. The monitor camera
        // uses the same off-axis projection as the physical display. A room-camera screenshot
        // includes the surround and cannot tell us how much of that display the skull occupies.
        Rect RoyalMask(Camera source, bool monitor, Predicate<MeshRenderer> include, out int count, bool visibleOnly=false, bool beyondBezel=false)
        {
            var root=RoyalRoot(monitor);
            Require(root,"calibrated royal rig");
            var whole=root.GetComponentsInChildren<MeshRenderer>(true);
            var parts=visibleOnly?whole:Array.FindAll(whole,include);
            var layers=new int[parts.Length];
            var probe=new GameObject("Royal silhouette probe").AddComponent<Camera>();
            probe.CopyFrom(source);probe.enabled=false;probe.allowHDR=false;probe.cullingMask=1<<30;
            probe.clearFlags=CameraClearFlags.SolidColor;probe.backgroundColor=Color.clear;
            probe.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            var rt=RenderTexture.GetTemporary(480,270,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            var previous=RenderTexture.active;
            for(int i=0;i<parts.Length;i++){layers[i]=parts[i].gameObject.layer;parts[i].gameObject.layer=30;}
            try
            {
                gate.Clip(monitor?1:-1);probe.targetTexture=rt;
                probe.projectionMatrix=source.projectionMatrix;probe.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);image.Apply(false);
                var pixels=image.GetPixels32();
                Color32[] without=null;
                if(visibleOnly)
                {
                    // Keep the chest, shoulder, and other hand in the depth buffer. An isolated
                    // palm can have a large silhouette while being entirely hidden in the game.
                    for(int i=0;i<parts.Length;i++)
                        if(include(parts[i]))parts[i].gameObject.layer=layers[i];
                    probe.Render();RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);image.Apply(false);
                    without=image.GetPixels32();
                }
                int x0=rt.width,y0=rt.height,x1=-1,y1=-1;count=0;
                Vector2[] aperture=null;
                if(beyondBezel)
                {
                    var half=gate.size*.5f;
                    Vector2 Corner(float x,float y)=>probe.WorldToViewportPoint(gate.frame.TransformPoint(new Vector3(x,y,0)));
                    aperture=new[]{Corner(-half.x,-half.y),Corner(half.x,-half.y),Corner(half.x,half.y),Corner(-half.x,half.y)};
                }
                for(int y=0;y<rt.height;y++)
                for(int x=0;x<rt.width;x++)
                {
                    int index=y*rt.width+x;
                    var p=pixels[index];
                    if(p.a<16 || p.r+p.g+p.b<36)continue;
                    if(without!=null)
                    {
                        var q=without[index];
                        if(Math.Abs(p.a-q.a)<16 && Math.Abs(p.r-q.r)+Math.Abs(p.g-q.g)+Math.Abs(p.b-q.b)<18)continue;
                    }
                    if(aperture!=null)
                    {
                        Vector2 point=new Vector2((x+.5f)/rt.width,(y+.5f)/rt.height);
                        bool inside=true;
                        for(int edge=0;edge<4;edge++)
                        {
                            var a=aperture[edge];var direction=aperture[(edge+1)%4]-a;
                            if(direction.x*(point.y-a.y)-direction.y*(point.x-a.x)<0){inside=false;break;}
                        }
                        if(inside)continue;
                    }
                    count++;x0=Math.Min(x,x0);x1=Math.Max(x,x1);y0=Math.Min(y,y0);y1=Math.Max(y,y1);
                }
                return count==0 ? Rect.zero : Rect.MinMaxRect(x0/(float)rt.width,y0/(float)rt.height,
                    (x1+1)/(float)rt.width,(y1+1)/(float)rt.height);
            }
            finally
            {
                for(int i=0;i<parts.Length;i++)parts[i].gameObject.layer=layers[i];
                probe.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
                Destroy(image);Destroy(probe.gameObject);gate.Clip(-1);
            }
        }

        Rect VisiblePalm(bool monitor,bool striking,out int pixels)
        {
            string label=striking?"Striking palm":"Bracing palm";
            return RoyalMask(monitor?pcCam:roomCam,monitor,r=>r.transform.parent.name==label,out pixels,true);
        }

        void CheckRoyalPortrait()
        {
            var w=Snapshot();
            stage.Apply(w,0);
            var root=RoyalRoot(true);
            Require(root && root.gameObject.activeInHierarchy,"portrait active at glass");
            var figure=RoyalMask(pcCam,true,r=>true,out int lit);
            var skull=RoyalMask(pcCam,true,r=>r.name=="Atlas"||r.name=="Mandible",out _);
            var ribs=RoyalMask(pcCam,true,r=>r.name=="Sternum",out _);
            RoyalMask(roomCam,false,r=>true,out int roomPixels);
            Require(figure.height>=.63f && skull.height>=.20f && ribs.height>=.22f &&
                Mathf.Abs(skull.center.x-.5f)<.18f && skull.center.y>ribs.center.y,
                $"head and chest fill the physical monitor: silhouette={figure:F2} skull={skull:F2} ribs={ribs:F2}");
            Require(roomPixels==0,"complete poised skeleton behind intact glass; room="+roomPixels);
            Rect CheckPalm(bool striking,out int pixels)
            {
                var hand=VisiblePalm(true,striking,out pixels);
                Require(pixels>=48 && hand.width>.020f && hand.width<.26f && hand.height>.035f && hand.height<.40f,
                    $"readable hand with visible fingers in held pose: striking={striking} pixels={pixels} rect={hand:F3}");
                Require(hand.xMin>.008f && hand.xMax<.992f && hand.yMin>.008f && hand.yMax<.992f,
                    $"idle palm and fingertips fit in the monitor: striking={striking} rect={hand:F3}");
                return hand;
            }
            var strikingPalm=CheckPalm(true,out int strikingPixels);
            var bracingPalm=CheckPalm(false,out int bracingPixels);
            float chestX=ribs.center.x;
            Require((strikingPalm.center.x-chestX)*(bracingPalm.center.x-chestX)<0 &&
                Mathf.Abs(strikingPalm.center.x-bracingPalm.center.x)>.18f && !strikingPalm.Overlaps(bracingPalm),
                $"idle hands separate on opposite sides of chest: {strikingPalm:F3} / {bracingPalm:F3}");
            Debug.Log($"ROGUE KING PORTRAIT: monitor heights figure {figure.height:P0} skull {skull.height:P0} ribs {ribs.height:P0}; "+
                $"skull centre {skull.center}; silhouette {lit} pixels; room {roomPixels}; visible striking palm {strikingPixels}px {strikingPalm:F3}; bracing palm {bracingPixels}px {bracingPalm:F3}");
        }

        void CheckRoyalCrossing(HuntRound king)
        {
            var w=Snapshot();
            var root=RoyalRoot(true);
            var chest=root.Find("Sternum").GetComponent<MeshFilter>();
            var brace=root.Find("Sternum/Arms/Bracing palm/Carpal fan").GetComponent<MeshFilter>();
            var thorax=chest.sharedMesh.vertices;
            var lowerRibs=Array.FindAll(thorax,p=>p.y<=-.08f);
            var fingers=brace.sharedMesh.vertices;
            Require(lowerRibs.Length>100 && fingers.Length>100,"anchorage measured on anatomical meshes");
            float MinDepth(Transform part,Vector3[] vertices)
            {
                Matrix4x4 matrix=gate.frame.worldToLocalMatrix*part.localToWorldMatrix;
                float z=float.PositiveInfinity;
                foreach(var v in vertices)z=Mathf.Min(z,matrix.MultiplyPoint3x4(v).z);
                return z;
            }
            try
            {
                float ribGap=float.PositiveInfinity,braceGap=float.PositiveInfinity;
                for(int step=0;step<=32;step++)
                {
                    w.cueTime=king.phaseAt+HuntRound.SwipeEnd*step/32;
                    stage.Apply(w,0);
                    ribGap=Mathf.Min(ribGap,MinDepth(chest.transform,lowerRibs));
                    braceGap=Mathf.Min(braceGap,MinDepth(brace.transform,fingers));
                }
                Require(ribGap>=-.001f && braceGap>=-.001f,
                    $"lower ribs and all bracing fingers remain inside through the whole swing: ribs={ribGap:F4}m fingers={braceGap:F4}m");
                bool Trunk(MeshRenderer part)=>part.name=="Sternum"||part.name=="Mandible"||part.name=="Atlas";
                foreach(float age in new[]{HuntRound.BurstDuration,HuntRound.SwipeContact,HuntRound.SwipeRelease})
                {
                    w.cueTime=king.phaseAt+age;
                    stage.Apply(w,0);ReadRoyalPalms(out _,out _);
                    var chestToGlass=gate.frame.worldToLocalMatrix*chest.transform.localToWorldMatrix;
                    int retained=0;
                    foreach(var v in thorax)if(chestToGlass.MultiplyPoint3x4(v).z>=0)retained++;
                    RoyalMask(pcCam,true,r=>r.name=="Sternum",out int inside);
                    RoyalMask(roomCam,false,Trunk,out int outside);
                    VisiblePalm(false,true,out int roomHandPixels);
                    string sample=$"split upper body at {age:F3}s: {retained/(float)thorax.Length:P0} of thorax vertices inside, PC ribs={inside}px, room face/chest={outside}px, visible striking hand={roomHandPixels}px";
                    Require(retained>thorax.Length/2 && inside>180 && outside>180 && roomHandPixels>12,sample);
                    Debug.Log("ROGUE KING "+sample);
                }
                int minimumStrike=int.MaxValue,minimumBrace=int.MaxValue;
                for(int step=0;step<=8;step++)
                {
                    w.cueTime=king.phaseAt+HuntRound.SwipeDraw*step/8;
                    stage.Apply(w,0);
                    for(int side=0;side<2;side++)
                    {
                        bool striking=side==0;
                        VisiblePalm(true,striking,out int inGlass);
                        VisiblePalm(false,striking,out int inRoom);
                        int visible=inGlass+inRoom;
                        Require(visible>12,$"hand stays visible across the aperture: t={w.cueTime-king.phaseAt:F3} striking={striking} PC={inGlass} room={inRoom}");
                        if(striking)minimumStrike=Math.Min(minimumStrike,visible);
                        else minimumBrace=Math.Min(minimumBrace,visible);
                    }
                }
                VisiblePalm(false,true,out int hand);
                Require(hand>12,"striking hand visible in player's room at swipe draw: "+hand+" pixels");
                foreach(float age in new[]{HuntRound.SwipeDraw,HuntRound.SwipeRelease})
                {
                    w.cueTime=king.phaseAt+age;stage.Apply(w,0);
                    RoyalMask(roomCam,false,r=>r.transform.parent.name=="Striking palm",out int outsideBezel,true,true);
                    Require(outsideBezel>=12,$"visible swinging fingers extend past the monitor silhouette at {age:F3}s: {outsideBezel}px");
                    Debug.Log($"ROGUE KING striking fingers beyond real bezel at {age:F3}s: {outsideBezel}px");
                }
                Debug.Log($"ROGUE KING CROSSING: minimum depth inside across 33 poses, lower ribs {ribGap:F4}m, bracing fingers {braceGap:F4}m; "+
                    $"visible palm minima through launch-to-draw: striking {minimumStrike}px and bracing {minimumBrace}px; room striking hand at draw {hand}px");
            }
            finally {gate.Clip(-1);stage.Apply(Snapshot(),0);}
        }

        void CheckCastingHand(RenderTexture target,Texture2D image)
        {
            var live=Snapshot();
            var w=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(live));
            w.simulatedPalm=live.simulatedPalm;
            var run=w.rogue;
            // Pose samples share the camera, the aim and the run clock. Work on a
            // transport copy so the boss and the real input stream keep their state.
            var rig=GameObject.Find("Simulated casting hand");
            Require(rig!=null,"casting-hand rig visible in PC room preview");
            var pivot=rig.transform.Find("Casting wrist");
            var skin=rig.GetComponentInChildren<SkinnedMeshRenderer>();
            Require(skin!=null && pivot!=null,"caster uses a weighted hand mesh");
            var sampled=new Mesh();
            Vector3[] Sample(string pose)
            {
                stage.Apply(w,0);
                float error=Vector3.Distance(pivot.TransformPoint(PreviewGauntlet.PalmSurface),gate.frame.TransformPoint(w.palm));
                Require(error<.002f,"spell origin coincides with the hand in "+pose);
                skin.BakeMesh(sampled);
                var points=sampled.vertices;
                var toWrist=pivot.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                for(int i=0;i<points.Length;i++) points[i]=toWrist.MultiplyPoint3x4(points[i]);
                File.WriteAllBytes(Path.Combine(Evidence,"hand-"+pose+"-room.jpg"),RoguePicture(roomCam,target,image));
                return points;
            }
            try
            {
                Vector3[] idle=Sample("rest");
                void CheckGesture(string pose)
                {
                    var posed=Sample(pose);
                    int moved=0;
                    for(int i=0;i<idle.Length;i++)
                        if((posed[i]-idle[i]).sqrMagnitude>.003f*.003f) moved++;
                    Require(moved>idle.Length*.015f,"weighted finger vertices change inside the wrist frame for "+pose);
                    Debug.Log($"ROGUE HAND {pose}: {moved}/{idle.Length} weighted vertices move >3mm relative to wrist");
                }
                var shot=run.casts[0];
                shot.id=1; shot.from=w.palm; shot.to=w.palm+w.palmForward*.55f;
                shot.at=w.cueTime-.085f; shot.travel=.19f; shot.spell=SpellKind.Bolt;
                CheckGesture("release");
                shot.id=0;
                run.boss.hurtAt=w.cueTime-.11f;
                CheckGesture("ward-hit");
                run.boss.hurtAt=-100;
                run.phase=RoguePhase.Wave; run.recallAt=w.cueTime-.29f;
                CheckGesture("recall");
                w.simulatedPalm=false; stage.Apply(w,0);
                Require(!rig.activeInHierarchy,"real tracked hands use passthrough without the simulated hand overlay");
            }
            finally {Destroy(sampled);stage.Apply(live,0);}
        }

        void CheckPanelDamage(RenderTexture target,Texture2D image)
        {
            // Use the gameplay cameras and grade. For each pose change only the pane's
            // damage input between exposures, so bone motion is never counted as damage.
            var live=Snapshot();
            var w=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(live));
            w.simulatedPalm=live.simulatedPalm;
            var strike=w.rogue.boss;
            float hitAt=strike.glassAt;
            Vector2 site=strike.glassPoint;
            var ages=new[]{-1f/60f,.016f,.075f,.45f};
            var names=new[]{"before","contact","spread","settled"};
            try
            {
                for(int i=0;i<ages.Length;i++)
                {
                    w.cueTime=hitAt+ages[i]; w.time=live.time+w.cueTime-live.cueTime;
                    stage.Apply(w,0);
                    string path=Path.Combine(Evidence,"fracture-"+names[i]);
                    strike.glassAt=-1;
                    glassPane.Apply(w,ui.Opacity,intensity,flash);
                    ReadRoguePicture(pcCam,target,image);
                    Color32[] clean=image.GetPixels32();
                    if(i==ages.Length-1) File.WriteAllBytes(path+"-intact.png",image.EncodeToPNG());
                    strike.glassAt=hitAt;
                    glassPane.Apply(w,ui.Opacity,intensity,flash);
                    ReadRoguePicture(pcCam,target,image);
                    Color32[] damaged=image.GetPixels32();
                    File.WriteAllBytes(path+"-monitor.png",image.EncodeToPNG());
                    File.WriteAllBytes(path+"-room.jpg",RoguePicture(roomCam,target,image));

                    int close=0,outerFissures=0,totalChanged=0,distant=0,distantPixels=0;
                    for(int y=0;y<image.height;y++)
                    {
                        float dy=((y+.5f)/image.height-.5f)*w.size.y-site.y;
                        for(int x=0;x<image.width;x++)
                        {
                            float dx=((x+.5f)/image.width-.5f)*w.size.x-site.x;
                            float distanceSq=dx*dx+dy*dy;
                            bool remote=distanceSq>.17f*.17f;
                            if(remote) distantPixels++;
                            int index=y*image.width+x;
                            var a=clean[index]; var b=damaged[index];
                            if(Math.Abs(a.r-b.r)<12 && Math.Abs(a.g-b.g)<12 && Math.Abs(a.b-b.b)<12) continue;
                            totalChanged++;
                            if(distanceSq<.025f*.025f) close++;
                            if(distanceSq>.04f*.04f && distanceSq<.15f*.15f) outerFissures++;
                            if(remote) distant++;
                        }
                    }
                    Debug.Log($"ROGUE LCD {names[i]} age={ages[i]:F3}s, point={site}, near={close}, outer={outerFissures}, distant={distant}/{distantPixels}, changed={totalChanged}/{clean.Length}");
                    Require(distantPixels>0 && distant<=distantPixels*.002f,"panel outside the impact stays visible without a full-frame flash");
                    if(i==0) Require(totalChanged<=clean.Length*.00004f,"panel is intact before first physical contact");
                    else Require(close>=Math.Max(3,clean.Length/60000) && totalChanged<clean.Length*.12f,"localised panel damage is visible at the measured impact through "+names[i]);
                    if(i==ages.Length-1) Require(outerFissures>=Math.Max(4,clean.Length/60000),"fissures still extend beyond the LCD pressure mark after settling");
                }
            }
            finally
            {
                stage.Apply(live,0);
                glassPane.Apply(live,ui.Opacity,intensity,flash);
            }
        }

        void CheckRoyalContact(HuntRound king,Action<string,Camera> still)
        {
            var contact=Snapshot();contact.cueTime=king.phaseAt+HuntRound.SwipeContact;
            try
            {
                stage.Apply(contact,0);
                glassPane.Apply(contact,ui.Opacity,intensity,flash);
                ReadRoyalPalms(out var wrist,out _);
                float offset=Vector3.Distance(wrist,king.SwipeGuard(sim.size));
                Require(offset<.024f,"rendered attacking palm meets ward at contact, error "+offset+" m");
                still?.Invoke("bone-king-contact-monitor",pcCam);
                still?.Invoke("bone-king-contact-room",roomCam);
                if(still!=null)
                {
                    contact.cueTime=king.phaseAt+HuntRound.SwipeRelease;
                    stage.Apply(contact,0);
                    glassPane.Apply(contact,ui.Opacity,intensity,flash);
                    still("bone-king-follow-monitor",pcCam);
                    still("bone-king-follow-room",roomCam);
                }
                Debug.Log("ROGUE SWIPE sampled wrist-to-ward metres "+offset);
            }
            finally
            {
                var live=Snapshot();
                stage.Apply(live,0); glassPane.Apply(live,ui.Opacity,intensity,flash);
            }
        }

        void CheckRoyalWithdrawal(HuntRound king)
        {
            Require(king.phase==HuntPhase.Recover,"withdrawal follows the committed swipe");
            var w=Snapshot();w.cueTime=king.phaseAt+1.4f;
            try
            {
                stage.Apply(w,0);
                RoyalMask(roomCam,false,r=>true,out int outside);
                VisiblePalm(true,true,out int returned);
                Require(outside==0 && returned>=24,
                    $"striking hand and bust withdraw behind glass after a dodge: room={outside}px, monitor hand={returned}px");
            }
            finally {stage.Apply(Snapshot(),0);}
        }

        void CheckSpatialDraft(int selected)
        {
            var snapshot=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(Snapshot()));
            Require(snapshot.draftFocus==selected,"selected hand target round-trips");
            var court=gate.frame.Find("Halloween spell run/Lantern Court");
            Require(court,"physical arena exists behind glass");
            foreach(var part in court.GetComponentsInChildren<MeshRenderer>())
                Require(part.gameObject.layer==Realm.ScreenLayer,"set dressing stays inside monitor");
            Vector3 DepthPoint(string name,bool front)
            {
                var part=court.Find(name);
                Require(part,"arena depth marker "+name);
                var b=part.GetComponent<MeshFilter>().sharedMesh.bounds;
                var p=b.center;
                p.z=front?b.min.z:b.max.z;
                return gate.frame.InverseTransformPoint(part.TransformPoint(p));
            }
            var near=DepthPoint(LanternCourt.PathMeshName,true);
            var far=DepthPoint(LanternCourt.HouseMeshName,false);
            var paint=court.Find(LanternCourt.PathMeshName).GetComponent<MeshRenderer>().sharedMaterial;
            Require(paint.shader.isSupported && paint.shader.name=="BlackGate/CourtSurface","court paint is available on the monitor renderer");
            foreach(var slot in new[]{"_Floor","_FloorRelief","_Wall","_WallRelief","_Carving","_CarvingRelief"})
                Require(paint.HasProperty(slot) && paint.GetTexture(slot) is Texture2D map && map.width>=256,
                    "court renderer received imported surface map "+slot);
            var moonMap=paint.GetTexture("_MoonDepth") as RenderTexture;
            Require(moonMap && moonMap.IsCreated(),"court shadow map is resident");
            var shadowCheck=RenderTexture.GetTemporary(160,160,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var previousTarget=RenderTexture.active;
            var depths=new Texture2D(160,160,TextureFormat.RGBA32,false,true);
            try
            {
                Graphics.Blit(moonMap,shadowCheck);
                RenderTexture.active=shadowCheck;
                depths.ReadPixels(new Rect(0,0,160,160),0,0,false);depths.Apply(false);
                int structure=0,openSky=0;
                foreach(var pixel in depths.GetPixels32()){if(pixel.r<155)structure++;if(pixel.r>250)openSky++;}
                Require(structure>100 && openSky>200,"moonlight depth contains solid architecture and clear sky: "+structure+" / "+openSky);
                Debug.Log($"ROGUE COURT SHADOWS: {structure} architectural samples, {openSky} open sky.");
            }
            finally{RenderTexture.active=previousTarget;RenderTexture.ReleaseTemporary(shadowCheck);Destroy(depths);}
            float Disparity(Vector3 point)=>.064f/(point.z-sim.eye.z);
            Require(near.z>0 && near.z<.12f && far.z>2.5f && Disparity(near)>Disparity(far)*3,
                "foreground causeway and distant sanctuary preserve stereo parallax: "+near.z+" / "+far.z);
            var anchor=new GameObject("Isolated headset draft").transform;
            anchor.SetPositionAndRotation(gate.frame.position,gate.frame.rotation);
            var measured=new GateBoundary(anchor){size=gate.size};
            var headsetStage=new StageView(measured,catalog,true,casualLaunch:true);
            var camera=new GameObject("Draft eye").AddComponent<Camera>();
            camera.CopyFrom(roomCam);camera.enabled=false;camera.allowHDR=false;camera.cullingMask=1<<30;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
            var target=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var buffer=new Texture2D(640,360,TextureFormat.RGBA32,false);
            var previous=RenderTexture.active;
            try
            {
                headsetStage.Apply(snapshot,0);
                var cards=anchor.Find("Floating augment hand");
                Require(cards && !anchor.Find("Halloween spell run/Lantern Court"),"cards in passthrough with no virtual arena backdrop");
                for(int i=0;i<3;i++)
                {
                    var point=RogueDraft.Center(i,sim.size);
                    Require(point.z<-.02f && RogueDraft.Hit(sim.hand,point-sim.hand,sim.size)==i,"physical hand ray hits card "+i);
                }
                Require(RogueDraft.Hit(sim.hand,Vector3.back,sim.size)==-1,"ray away from cards misses");
                foreach(var r in cards.GetComponentsInChildren<Renderer>())
                {
                    Require(r.gameObject.layer==Realm.RoomLayer,"card exclusively in headset layer: "+r.name);
                    r.gameObject.layer=30;
                }
                for(int eye=-1;eye<=1;eye+=2)
                {
                    camera.transform.SetPositionAndRotation(roomCam.transform.position+roomCam.transform.right*(eye*.032f),roomCam.transform.rotation);
                    measured.Clip(-1);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                    buffer.ReadPixels(new Rect(0,0,640,360),0,0,false);buffer.Apply(false);
                    int lit=0,empty=0;
                    foreach(var p in buffer.GetPixels32())
                    {if(p.a<4)empty++;else if(p.r+p.g+p.b>80)lit++;}
                    Require(empty>640*360*.27f && lit>1200,"transparent eye with physical cards "+eye+" lit="+lit+" clear="+empty);
                    if(eye<0)File.WriteAllBytes(Path.Combine(Evidence,"quest-draft-layer.png"),buffer.EncodeToPNG());
                }
                Debug.Log("ROGUE DRAFT PASSED: physical hand rays, left and right transparent eyes, arena layer isolation");
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
                anchor.gameObject.SetActive(false);headsetStage.Dispose();Destroy(anchor.gameObject);Destroy(camera.gameObject);Destroy(buffer);
                gate.Clip(-1);
            }
        }

        IEnumerator FilmRoyalFromSide()
        {
            evidenceFolder="KingBurstOblique";
            string frames=Path.Combine(Evidence,"frames");
            Directory.CreateDirectory(frames);
            bool capturePanel=Arg("-gate-panel-film");
            string panelFrames=Path.Combine(Evidence,"monitor-frames");
            if(capturePanel)Directory.CreateDirectory(panelFrames);
            foreach(string name in new[]{"PASSED.txt","FAILED.txt"})File.Delete(Path.Combine(Evidence,name));
            motionStep=1f/30;roomView=true;
            yield return Until(()=>Rogue!=null && Rogue.phase==RoguePhase.Boss,"direct royal encounter");
            sim.eye=sim.seat+Vector3.left*.14f;
            SimLook(Vector3.zero);hasEye=false;
            var king=Rogue.boss;int hearts=king.hearts;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            int frame=0;bool contact=false,follow=false,windup=false;
            var audioEvents=new System.Collections.Generic.List<string>();
            HuntPhase lastPhase=HuntPhase.Hunt;
            float lastHurt=-100;int lastBolt=0;
            bool cracked=false,swung=false;
            try
            {
                yield return null;
                while(frame<470)
                {
                    yield return new WaitForEndOfFrame();
                    Vector3 eye=gate.frame.TransformPoint(sim.eye);
                    Require(Vector3.Distance(roomCam.transform.position,eye)<.002f && Vector3.Distance(pcCam.transform.position,eye)<.002f,
                        "physical screen and room camera share the offset tracked eye");
                    byte[] room=RoguePicture(roomCam,target,image);
                    File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),room);
                    if(capturePanel)
                        File.WriteAllBytes(Path.Combine(panelFrames,frame.ToString("D4")+".jpg"),RoguePicture(pcCam,target,image));
                    float age=s.cueTime-king.phaseAt;
                    void Note(Sound.Clip cue)=>audioEvents.Add(frame+"\t"+cue);
                    if(king.phase!=lastPhase)
                    {
                        if(king.phase==HuntPhase.Summon)Note(Sound.Clip.BossAppear);
                        if(king.phase==HuntPhase.Windup)Note(Sound.Clip.BossWindup);
                        lastPhase=king.phase;
                    }
                    if(!cracked && king.glassAt>=0){Note(Sound.Clip.BossGlassBreak);cracked=true;}
                    if(!swung && !king.CastingStorm && king.phase==HuntPhase.Charge && age>=HuntRound.SwipeDraw)
                    {Note(Sound.Clip.BossSwipe);swung=true;}
                    if(king.thunderJudged>lastBolt){Note(Sound.Clip.CrownThunder);lastBolt=king.thunderJudged;}
                    if(king.hurtAt>=0 && king.hurtAt!=lastHurt){Note(Sound.Clip.PlayerHurt);lastHurt=king.hurtAt;}
                    string label=null;
                    if(!windup && king.phase==HuntPhase.Windup && age>.5f){windup=true;label="windup";}
                    if(!contact && king.phase==HuntPhase.Charge && age>=HuntRound.SwipeContact)
                    {
                        Require(king.hearts==hearts-1,"directed side swipe removed one ward");
                        ReadRoyalPalms(out var palm,out _);
                        Require(Vector3.Distance(palm,king.SwipeGuard(sim.size))<.085f,"visible striking hand crosses the offset player's ward");
                        contact=true;label="contact";
                    }
                    if(!follow && king.phase==HuntPhase.Charge && age>=HuntRound.SwipeRelease){follow=true;label="follow";}
                    if(label!=null)
                    {
                        File.WriteAllBytes(Path.Combine(Evidence,label+"-room.jpg"),room);
                        File.WriteAllBytes(Path.Combine(Evidence,label+"-monitor.jpg"),RoguePicture(pcCam,target,image));
                    }
                    frame++;
                    if(king.attacks==2 && king.phase==HuntPhase.Charge && king.thunderJudged>0 &&
                        age-HuntRound.StrikeTime(king.thunderJudged-1)<1f/30)
                        File.WriteAllBytes(Path.Combine(Evidence,"thunder-"+king.thunderJudged+"-room.jpg"),room);
                    if(king.attacks==2 && king.phase==HuntPhase.Recover && age>.45f)break;
                    yield return null;
                }
                Require(windup && contact && follow && king.thunderJudged==5 && king.phase==HuntPhase.Recover,"offset clip covers hold, lunge, damage, swipe and withdrawal");
                File.WriteAllText(Path.Combine(Evidence,"frames.txt"),frame.ToString());
                File.WriteAllLines(Path.Combine(Evidence,"audio-frames.tsv"),audioEvents);
                File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),"14 cm left of seat. Both cameras use that eye. Native frames at 30 Hz through recovery.");
                Debug.Log("ROGUE KING OBLIQUE PASSED "+frame+" frames");Application.Quit();
            }
            finally {RenderTexture.ReleaseTemporary(target);Destroy(image);}
        }

        IEnumerator TestRoyalCheckpoint()
        {
            if(Arg("-gate-film")){yield return FilmRoyalFromSide();yield break;}
            evidenceFolder="KingBurstQuick";Directory.CreateDirectory(Evidence);
            foreach(string name in new[]{"PASSED.txt","FAILED.txt"})File.Delete(Path.Combine(Evidence,name));
            motionStep=1f/30;
            yield return Until(()=>Rogue!=null && Rogue.phase==RoguePhase.Boss,"direct royal encounter");
            roomView=true;roomCam.fieldOfView=41;SimLook(Vector3.zero);
            var king=Rogue.boss;
            int hearts=king.hearts;
            Require(king.phase==HuntPhase.Summon,"checkpoint starts with an intact monitor");
            yield return Until(()=>king.phase==HuntPhase.Windup && s.cueTime-king.phaseAt>HuntRound.RoyalWindupHold*.55f,"poised bust and hands");
            CheckRoyalPortrait();
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            void Still(string name,Camera shown)=>File.WriteAllBytes(Path.Combine(Evidence,name+".jpg"),RoguePicture(shown,target,image));
            try
            {
                Still("bone-king-at-glass",pcCam);Still("bone-king-windup",roomCam);
                CheckCastingHand(target,image);
                yield return Until(()=>king.phase==HuntPhase.Charge && king.glassAt>=king.phaseAt,"first frame of impact");
                Require(king.hearts==hearts,"initial glass burst is separate from damage");
                float firstBreak=king.glassAt;
                Vector2 firstSite=king.glassPoint;
                CheckPanelDamage(target,image);
                CheckRoyalCrossing(king);Still("bone-king-crossing",roomCam);
                yield return Until(()=>s.cueTime-king.phaseAt>=HuntRound.BurstDuration,"burst arrival");
                Still("bone-king-breach",roomCam);
                yield return Until(()=>king.phase==HuntPhase.Charge && king.judgedSwipe==king.attacks,"ward struck");
                CheckRoyalContact(king,Still);
                Require(king.hearts==hearts-1,"first swipe costs exactly one heart");
                Still("bone-king-swipe",roomCam);
                yield return Until(()=>king.phase==HuntPhase.Recover,"counter window");
                yield return Until(()=>s.cueTime-king.phaseAt>.44f,"recovering target");
                int health=king.bossHp;FireAtRogue(king.RoyalAimCenter(sim.size,s.cueTime,true));
                yield return Until(()=>king.bossHp<health,"counterspell hits actual skull");
                Require(king.hearts==hearts-1,"continued contact does not double damage");
                yield return Until(()=>king.attacks==2 && king.phase==HuntPhase.Windup,"second aimed swipe");
                sim.eye.x=king.target.x+(king.target.x>sim.seat.x?-.20f:.20f);
                yield return Until(()=>king.phase==HuntPhase.Recover,"second swipe finished");
                Require(king.hearts==hearts-1,"second swipe misses a player who leaned out of its path");
                Require(king.glassAt==firstBreak && king.glassPoint==firstSite,"the second swing retains the first panel wound");
                Still("fracture-after-second-swipe-monitor",pcCam);
                CheckRoyalWithdrawal(king);
                File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),"Boss checkpoint: both hands visible at rest. Lower ribs and bracing fingers remain inside for the entire swipe. Matched contact and follow-through images, one lost ward, skull counter, dodge and full withdrawal checked.");
                Debug.Log("ROGUE KING CHECKPOINT PASSED");Application.Quit();
            }
            finally {RenderTexture.ReleaseTemporary(target);Destroy(image);}
        }

        // QA uses the same shuffled offers as a normal run. Find openings that
        // exercise the portal and the mouse probe without replacing any card.
        static bool DirectRehearsalCard(int card)
        {
            SpellKind spell=RogueRun.CardSpell(card);
            return RogueRun.IsCastCard(card) && spell!=SpellKind.Aegis && spell!=SpellKind.Mine &&
                spell!=SpellKind.Nova && spell!=SpellKind.Echo && spell!=SpellKind.Glaive;
        }

        static int RogueTestSeed(int sequence)
        {
            int start=1+sequence*512;
            for(int seed=start;seed<start+512;seed++)
            {
                int[] offers=RogueRun.Create(seed).choices;
                if(sequence==0 ? Array.IndexOf(offers,(int)RogueAugment.Ember)>=0 : Array.Exists(offers,DirectRehearsalCard))
                    return seed;
            }
            throw new InvalidOperationException("No rehearsal opening in seed range "+start);
        }

        static RogueRun OpeningFor(RogueAugment card)
        {
            for(int seed=1;seed<=512;seed++)
            {
                var run=RogueRun.Create(seed);
                if(Array.IndexOf(run.choices,(int)card)>=0)return run;
            }
            throw new InvalidOperationException("Never offered "+card);
        }

        Vector3 SpellbookTargets(RogueRun run,SpellKind spell,float time)
        {
            Vector3 centre=new Vector3(-.018f,.016f,.16f);
            Vector3 direction=(centre-sim.palm).normalized;
            for(int i=0;i<run.enemies.Length;i++)
            {
                var e=run.enemies[i];
                Vector3 point=centre+new Vector3((i==3?-1:i)*.087f,i%2*.043f,i*.026f);
                if(spell==SpellKind.Lance)point=centre+direction*(i*.12f);
                if(spell==SpellKind.Fan && i<3)
                {
                    Vector3 ray=Quaternion.AngleAxis((i==0?0:i==1?-13:13),Vector3.up)*direction;
                    point=sim.palm+ray*((centre.z-sim.palm.z)/ray.z);
                }
                if(spell==SpellKind.Mine)point=new Vector3((i-1)*.066f,.012f,.027f+i*.014f);
                e.state=RogueEnemyState.Inside;e.start=e.end=point;e.at=time;e.duration=25;
                e.kind=(RogueKind)(i%3);e.seed=240+i;e.hp=e.maxHp=4;e.radius=.033f;
            }
            if(spell==SpellKind.Leech)
            {
                run.boss.hearts=run.maxHearts-1;
                run.enemies[0].hp=1;
            }
            if(spell==SpellKind.Aegis)
            {
                var attacker=run.enemies[3];
                attacker.state=RogueEnemyState.Escaped;attacker.duration=1.08f;
                attacker.start=new Vector3(-.17f,.045f,-.13f);
                attacker.end=sim.eye+new Vector3(0,-.07f,.20f);
            }
            return spell==SpellKind.Mine?new Vector3(0,0,.012f):centre;
        }

        IEnumerator TestSpellbook()
        {
            evidenceFolder="Spellbook";Directory.CreateDirectory(Evidence);
            foreach(string stamp in new[]{"FAILED.txt","PASSED.txt"})File.Delete(Path.Combine(Evidence,stamp));
            motionStep=1f/30;yield return Until(()=>Rogue!=null,"spellbook opening");
            roomView=true;roomCam.fieldOfView=41;SimLook(Vector3.zero);
            bool film=Arg("-gate-film");
            string frames=Path.Combine(Path.GetTempPath(),"blackgate-spellbook-"+System.Diagnostics.Process.GetCurrentProcess().Id);
            if(film){Directory.CreateDirectory(frames);Debug.Log("SPELLBOOK FRAMES "+frames);}
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            var markers=new System.Text.StringBuilder("startFrame\tcastFrame\tcard\tseed\troomView\n");
            int frame=0;
            try
            {
                foreach(var card in new[]{RogueAugment.Lance,RogueAugment.Fan,RogueAugment.Nova,RogueAugment.Echo,
                    RogueAugment.Mine,RogueAugment.Leech,RogueAugment.Aegis})
                {
                    var run=OpeningFor(card);roguePayload[0]=run;RecordRogueInput();s.Touch();
                    int slot=Array.IndexOf(run.choices,(int)card);
                    var spell=RogueRun.CardSpell((int)card);
                    Vector3 centre=RogueDraft.Center(slot,sim.size), aim=default;
                    RogueTestAim(centre);sim.selectRayValid=false;
                    markers.AppendLine(frame+"\t"+(frame+26)+"\t"+RogueRun.CardName((int)card)+"\t"+run.seed+"\tSimulated");
                    for(int local=0;local<71;local++,frame++)
                    {
                        if(local==17)
                        {
                            Require(RogueAimedCard==slot,"spellbook physical card focus "+card);
                            sim.selectOrigin=sim.hand;sim.selectDirection=(centre-sim.hand).normalized;
                            sim.selectRayValid=true;sim.selectSerial++;
                        }
                        if(local==20)
                        {
                            Require(run.phase==RoguePhase.Wave && run.spell==spell,"spellbook card pick "+card);
                            sim.selectRayValid=false;aim=SpellbookTargets(run,spell,s.cueTime);RogueTestAim(aim);
                        }
                        if(spell==SpellKind.Echo && local==22)
                        {
                            Vector3 orb=run.SoulBombPosition(0,s.cueTime,sim);
                            sim.gripSequence++;
                            sim.gripPhase=GripPhase.Holding;
                            sim.gripStart=sim.gripPalm=orb-Vector3.forward*.025f;
                            sim.gripStartAim=sim.gripAim=Vector3.forward;
                        }
                        if(spell==SpellKind.Echo && local==25)
                        {
                            Require(run.HoldingSoulBomb,"pinch caught an orbiting bomb");
                            sim.gripPalm=sim.palm;
                            sim.gripAim=(aim-sim.palm).normalized;
                        }
                        if(local==26)
                        {
                            if(spell==SpellKind.Echo) sim.gripPhase=GripPhase.Released;
                            else FireAtRogue(aim);
                        }
                        yield return new WaitForEndOfFrame();
                        if(film || local==15 || local==34 || local==51)
                        {
                            byte[] photo=RoguePicture(roomCam,target,image);
                            if(film)File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),photo);
                            if(local==15 || local==34 || local==51)
                            {
                                string shot=local==15?"offer":local==34?"flight":"impact";
                                string path=Path.Combine(Evidence,((int)card).ToString("D2")+"-"+card+"-"+shot);
                                File.WriteAllBytes(path+"-room.jpg",photo);
                                File.WriteAllBytes(path+"-monitor.jpg",RoguePicture(pcCam,target,image));
                            }
                        }
                        yield return null;
                    }
                    if(spell==SpellKind.Echo)
                        Require(!run.HoldingSoulBomb && Array.Exists(run.soulBombs,b=>b.impactAt>=run.phaseAt),
                            "thrown soul bomb hit inside the monitor");
                    else Require(Array.Exists(run.casts,c=>c.id>0 && c.spell==spell),"released from palm "+card);
                    if(spell==SpellKind.Aegis) Require(run.aegisBlockAt>run.phaseAt && run.boss.hearts==run.maxHearts,"shield intercepted contact");
                    else if(spell==SpellKind.Mine) Require(run.mineBurstAt>run.phaseAt,"rune detonated near monitor");
                    else if(spell==SpellKind.Leech) Require(run.boss.hearts==run.maxHearts,"kill restored heart");
                    else Require(Array.Exists(run.enemies,e=>e.hp<e.maxHp),"spell dealt damage "+card);
                }
                File.WriteAllText(Path.Combine(Evidence,"chapters.tsv"),markers.ToString());
                File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),frame+" simulated frames at 30 Hz. Seven seeded MR picks, hand releases and distinct combat effects.");
                Debug.Log("ROGUE SPELLBOOK PASSED");
            }
            finally { RenderTexture.ReleaseTemporary(target);Destroy(image); }
            Application.Quit();
        }

        IEnumerator ReviewCourtEntrance()
        {
            evidenceFolder="CourtEntrance";Directory.CreateDirectory(Evidence);
            foreach(var stamp in new[]{"PASSED.txt","FAILED.txt"})File.Delete(Path.Combine(Evidence,stamp));
            motionStep=1f/30;
            roomView=false;
            yield return Until(()=>Rogue!=null && Rogue.phase==RoguePhase.Title && Rogue.titleReady,"title plaque ready",60);
            var pointer=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return RogueClick(pointer,new Vector2(Screen.width*.24f,Screen.height*.50f));
                Require(Rogue.phase==RoguePhase.Title,"an off-plaque click stays on the title");
                CourtReviewStill("title-ready");
                Vector2 marker=RogueOpening.StartPlaque.center-Vector2.one*.5f;
                Vector2 fit=RogueOpening.TitleUVScale(sim.size.x/sim.size.y);
                var plaque=new Vector3(marker.x*sim.size.x/fit.x,marker.y*sim.size.y/fit.y,0);
                yield return RogueClick(pointer,pcCam.WorldToScreenPoint(gate.frame.TransformPoint(plaque)));
                yield return Until(()=>Rogue.phase==RoguePhase.Opening && Rogue.openingReady,"one click opens prepared arena");
                yield return Until(()=>s.cueTime-Rogue.phaseAt>.26f,"opening crossfade");
                CourtReviewStill("opening");
                if(Arg("-gate-portal-review") || Arg("-gate-portal-film")) CapturePortalViews();
                yield return Until(()=>Rogue.phase==RoguePhase.Draft,"opening reveals first world-space draft",90);
                Require(Rogue.wave==0 && Rogue.choices.Length==3,"three initial draft options before combat");
                CourtReviewStill("court-ready");
                roomView=true;SimLook(Vector3.zero);
                yield return null;yield return null;
                var card=gate.frame.TransformPoint(RogueDraft.Center(1,sim.size));
                yield return RogueClick(pointer,roomCam.WorldToScreenPoint(card));
                yield return Until(()=>Rogue.phase==RoguePhase.Wave && Rogue.wave==1,"floating card click starts first wave");
                string result="Off-plaque click ignored, title plaque clicked, opening completed, three physical offers drawn and selected, first wave started.";
                File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),result);
                Debug.Log("ROGUE COURT ENTRANCE PASSED "+result);
            }
            finally {InputSystem.RemoveDevice(pointer);}
            Application.Quit();
        }

        static int PixelChange(Color32 a,Color32 b) =>
            Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);

        // Take controls without advancing the simulation or removing the portal, trails, other
        // ghosts or courtyard. A body hidden behind an opaque portal produces no difference.
        int CheckLandedVisitor(int slot,float age,Camera eye,RenderTexture target,Texture2D pixels)
        {
            var figure=gate.frame.Find("Lantern house visitors/Lantern spirit "+(slot+1));
            Require(figure && figure.gameObject.activeInHierarchy,"court visitor root alive after crossing");
            var court=figure.Find("Court half").GetComponent<MeshRenderer>();
            var room=figure.Find("Room half").GetComponent<MeshRenderer>();
            Require(court.enabled && !room.enabled && court.sharedMaterial==room.sharedMaterial,
                "one continuous visitor is now wholly inside the monitor");
            string id="visitor-"+(slot+1)+"-"+Mathf.RoundToInt(100*age).ToString("D3");
            string path=Path.Combine(Evidence,id);
            Color32[] Capture(Camera cam,string suffix)
            {
                ReadRoguePicture(cam,target,pixels);
                File.WriteAllBytes(path+suffix+".png",pixels.EncodeToPNG());
                return pixels.GetPixels32();
            }
            gate.Clip(1);
            var normal=Capture(pcCam,"-monitor");
            Color32[] empty;
            court.enabled=false;
            try { empty=Capture(pcCam,"-without-body"); }
            finally { court.enabled=true; }
            gate.Clip(-1);
            var roomNormal=Capture(eye,"-room");
            // Hide the shared transform so the comparison can detect a duplicate room draw.
            figure.gameObject.SetActive(false);
            Color32[] roomEmpty;
            try { roomEmpty=Capture(eye,"-room-without-body"); }
            finally { figure.gameObject.SetActive(true); }

            int xMin=target.width,xMax=-1,yMin=target.height,yMax=-1,bodyPixels=0,roomChanged=0;
            for(int y=0,n=0;y<target.height;y++)
            for(int x=0;x<target.width;x++,n++)
            {
                if(PixelChange(roomNormal[n],roomEmpty[n])>24)roomChanged++;
                if(PixelChange(normal[n],empty[n])>45)
                {
                    bodyPixels++;
                    xMin=Mathf.Min(xMin,x); xMax=Mathf.Max(xMax,x);
                    yMin=Mathf.Min(yMin,y); yMax=Mathf.Max(yMax,y);
                }
            }
            int width=xMax-xMin+1,height=yMax-yMin+1;
            float towardViewer=Vector3.Dot(figure.forward,(pcCam.transform.position-figure.position).normalized);
            string metrics=$"{id} {width}x{height} bodyPixels={bodyPixels} depth={figure.localPosition.z:F2} faceToViewer={towardViewer:F2} roomPixels={roomChanged}";
            File.AppendAllText(Path.Combine(Evidence,"landed-visitors.txt"),metrics+Environment.NewLine);
            Debug.Log("COURT VISITOR "+metrics);
            Require(width>=9 && height>=9 && bodyPixels>=55 && bodyPixels>.22f*width*height,
                "recognizable silhouette missing from the real PC camera: "+metrics);
            Require(towardViewer<.15f,"departing visitor turned back towards the player: "+metrics);
            Require(roomChanged<=2,"a second copy stayed in the simulated room after crossing: "+metrics);
            return bodyPixels;
        }

        void CapturePortalViews()
        {
            var w=Snapshot();
            float liveTime=w.cueTime;
            var eye=new GameObject("Opening review / room objects only").AddComponent<Camera>();
            eye.enabled=false; eye.cullingMask=1<<Realm.RoomLayer;
            eye.clearFlags=CameraClearFlags.SolidColor; eye.backgroundColor=Color.clear;
            eye.fieldOfView=78; eye.nearClipPlane=.025f;
            eye.transform.SetPositionAndRotation(gate.frame.TransformPoint(w.eye),gate.frame.rotation);
            var target=RenderTexture.GetTemporary(768,432,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            try
            {
                void StageAt(float age,float dt)
                {
                    w.cueTime=w.rogue.phaseAt+age;
                    stage.Apply(w,dt);
                    CompositeCourtCapture();
                }
                foreach(float age in new[]{.1f,.9f,1.55f,2.10f,2.65f,3.18f,3.8f,4.16f,4.65f,5.3f,6.45f})
                {
                    StageAt(age,1/72f);
                    string prefix="portal-"+Mathf.RoundToInt(age*100).ToString("D3");
                    gate.Clip(1); ReadRoguePicture(pcCam,target,pixels);
                    File.WriteAllBytes(Path.Combine(Evidence,prefix+"-monitor.png"),pixels.EncodeToPNG());
                    if(age==.9f || age==2.10f)
                    {
                        var mouth=gate.frame.Find("Lantern house threshold");
                        Require(mouth && mouth.gameObject.activeInHierarchy,"visible opening portal owns a live renderer");
                        var withMouth=pixels.GetPixels32();
                        mouth.gameObject.SetActive(false);
                        try { ReadRoguePicture(pcCam,target,pixels); }
                        finally { mouth.gameObject.SetActive(true); }
                        var withoutMouth=pixels.GetPixels32();
                        Vector3 aperture=GhostHouseFlight.PortalCentre(w.size);
                        Vector3 center=pcCam.WorldToViewportPoint(gate.frame.TransformPoint(aperture));
                        Vector3 rim=pcCam.WorldToViewportPoint(gate.frame.TransformPoint(aperture+Vector3.right*GhostHouseMouth.Radius(w.size)));
                        float x=center.x*target.width,y=center.y*target.height,radius=(rim.x-center.x)*target.width;
                        int changed=0,ring=0,occluded=0,core=0;
                        for(int j=0;j<target.height;j++)
                        for(int i=0;i<target.width;i++)
                        {
                            float rr=((i-x)*(i-x)+(j-y)*(j-y))/(radius*radius);
                            bool different=PixelChange(withMouth[j*target.width+i],withoutMouth[j*target.width+i])>18;
                            if(rr<=.45f*.45f){core++;if(different)occluded++;}
                            if(rr>=.80f*.80f && rr<=1.15f*1.15f){ring++;if(different)changed++;}
                        }
                        Debug.Log($"COURT PORTAL at {age:F2}s ring changed {changed}/{ring}; clear centre {core-occluded}/{core}");
                        Require(ring>200 && changed>ring*.40f && core>100 && occluded<core*.05f,
                            "PC portal must have a visible rim and an open view into the live courtyard");
                    }
                    gate.Clip(-1);ReadRoguePicture(eye,target,pixels);
                    File.WriteAllBytes(Path.Combine(Evidence,prefix+"-room.png"),pixels.EncodeToPNG());
                }
                File.WriteAllText(Path.Combine(Evidence,"landed-visitors.txt"),"");
                foreach(int slot in new[]{0,GhostHouseFlight.Count-1})
                {
                    float cross=GhostHouseFlight.CrossAge(slot);
                    float first=cross+.45f,second=cross+1.58f;
                    StageAt(first,1/72f);
                    var before=CheckLandedVisitor(slot,first,eye,target,pixels);
                    StageAt(second,1/72f);
                    var after=CheckLandedVisitor(slot,second,eye,target,pixels);
                    Debug.Log($"COURT VISITOR {slot+1} receded from {before} to {after} visible monitor pixels");
                    Require(before>=410 && after<before*.49f,"visitor did not recede into the courtyard");
                }
                if(Arg("-gate-portal-film"))
                {
                    string film=Path.Combine(Evidence,"film");
                    Directory.CreateDirectory(film);
                    const int fps=24;
                    int count=1+Mathf.CeilToInt((RogueOpening.Duration+.05f)*fps);
                    var monitor=RenderTexture.GetTemporary(target.width,target.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var preview=stage.preview;
                    Require(preview!=null && !preview.root.Find("Archive preview scenery"),"measured screen without desktop scenery");
                    var previousFeed=preview.screen.GetTexture("_MainTex");
                    bool previousVisible=preview.root.gameObject.activeSelf;
                    try
                    {
                        // In the simulation the actual monitor feed is a measured plane.
                        // Room-side meshes occlude it in the same depth buffer.
                        eye.fieldOfView=55;eye.aspect=(float)target.width/target.height;
                        eye.backgroundColor=new Color(.025f,.030f,.042f,1);
                        eye.transform.LookAt(gate.frame.position,gate.frame.up);
                        preview.Show(true,monitor);
                        string corners="";
                        foreach(var uv in new[]{new Vector2(-.5f,.5f),new Vector2(.5f,.5f),new Vector2(.5f,-.5f),new Vector2(-.5f,-.5f)})
                        {
                            var p=eye.WorldToViewportPoint(gate.frame.TransformPoint(new Vector3(uv.x*w.size.x,uv.y*w.size.y,-.0012f)));
                            corners+=System.FormattableString.Invariant($"{p.x:F7} {p.y:F7}")+Environment.NewLine;
                        }
                        File.WriteAllText(Path.Combine(film,"screen-quad.txt"),corners);
                        var visitors=gate.frame.Find("Lantern house visitors");
                        float maxError=0;
                        int poseSamples=0,quartersSeen=0;
                        var priorPositions=new Vector3[GhostHouseFlight.Count];
                        var priorCrowns=new Vector3[GhostHouseFlight.Count];
                        var valid=new bool[GhostHouseFlight.Count];
                        var quadrants=new int[GhostHouseFlight.Count];
                        for(int i=0;i<count;i++)
                        {
                            float age=(float)i/fps;
                            StageAt(age,1f/fps);
                            for(int slot=0;slot<GhostHouseFlight.Count;slot++)
                            {
                                var figure=visitors.GetChild(slot);
                                if(figure.gameObject.activeInHierarchy && valid[slot])
                                {
                                    // Compare the previous mesh crown with the actual displacement
                                    // between rendered frames, independently of the animation's derivative.
                                    var travel=figure.position-priorPositions[slot];
                                    Require(travel.sqrMagnitude>1e-9f,"visitor stalled on the filmed spiral");
                                    maxError=Mathf.Max(maxError,Vector3.Angle(priorCrowns[slot],travel));
                                    poseSamples++;
                                    if(age<GhostHouseFlight.CrossAge(slot))
                                    {
                                        var offset=figure.localPosition-GhostHouseFlight.PortalCentre(w.size);
                                        quadrants[slot]|=1<<((offset.x<0?1:0)+(offset.y<0?2:0));
                                    }
                                }
                                priorPositions[slot]=figure.position;
                                priorCrowns[slot]=figure.up;
                                valid[slot]=figure.gameObject.activeInHierarchy && GhostHouseFlight.FollowsTangent(slot,age);
                            }
                            string prefix=Path.Combine(film,i.ToString("D3"));
                            gate.Clip(1); ReadRoguePicture(pcCam,monitor,pixels);
                            File.WriteAllBytes(prefix+"-monitor.jpg",pixels.EncodeToJPG(92));
                            gate.Clip(-1); ReadRoguePicture(eye,target,pixels);
                            File.WriteAllBytes(prefix+"-room.jpg",pixels.EncodeToJPG(92));
                        }
                        foreach(int mask in quadrants)if(mask==15)quartersSeen++;
                        Debug.Log($"COURT CROWN LEAD {poseSamples} frame steps; maximum error to next frame {maxError:F2} degrees; all quadrants {quartersSeen} visitors");
                        Require(quartersSeen==GhostHouseFlight.Count && poseSamples>500 && maxError<16,
                            "the crown must lead the travel direction through all four quarters and into the courtyard");
                    }
                    finally
                    {
                        preview.Show(previousVisible,previousFeed);
                        preview.screen.SetTexture("_MainTex",previousFeed);
                        RenderTexture.ReleaseTemporary(monitor);
                    }
                    File.WriteAllText(Path.Combine(film,"timing.txt"),$"{fps} {count}");
                }
            }
            finally
            {
                w.cueTime=liveTime; gate.Clip(1);stage.Apply(w,0);CompositeCourtCapture();
                RenderTexture.ReleaseTemporary(target);Destroy(pixels);Destroy(eye.gameObject);
            }
        }

        IEnumerator TestRogueRun()
        {
            if(Arg("-gate-title-review")){yield return ReviewCourtEntrance();yield break;}
            if(Arg("-gate-realm-test")){yield return TestRealmMagic();yield break;}
            if(Arg("-gate-spellbook-test")){yield return TestSpellbook();yield break;}
            if(RoyalPreview){yield return TestRoyalCheckpoint();yield break;}
            evidenceFolder="RogueRun";Directory.CreateDirectory(Evidence);
            foreach(var stamp in new[]{"PASSED.txt","FAILED.txt"}) File.Delete(Path.Combine(Evidence,stamp));
            CheckPullGesture();motionStep=1f/30;
            yield return Until(()=>Rogue!=null && Rogue.phase==RoguePhase.Draft,"default spell draft");
            roomView=true;roomCam.fieldOfView=41;SimLook(Vector3.zero);
            bool courtReview=Arg("-gate-court-review");
            bool film=Arg("-gate-film") || courtReview;
            string frames=Path.Combine(Path.GetTempPath(),"blackgate-spells-"+System.Diagnostics.Process.GetCurrentProcess().Id);
            if(film){Directory.CreateDirectory(frames);Debug.Log("ROGUE FRAMES "+frames);}
            string monitorFrames=Path.Combine(frames,"monitor");
            string handFrames=Path.Combine(frames,"hand");
            if(courtReview){Directory.CreateDirectory(monitorFrames);Directory.CreateDirectory(handFrames);}
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            var pixelProbe=new Texture2D(1,1,TextureFormat.RGBA32,false);
            var renderTimer=new System.Diagnostics.Stopwatch();
            var run=Rogue;
            bool proved=false,hit=false,evaded=false,net=false;
            var roundLog=new System.Collections.Generic.List<string>();
            var lastPhase=(RoguePhase)(-1);
            float firstDraftTime=s.cueTime, victoryTime=0;
            bool recordRounds=Arg("-gate-record-rounds");
            string roundFrames=Path.Combine(Evidence,"round-frames");
            var soundEvents=new System.Collections.Generic.List<string>();
            if(recordRounds)
            {
                Directory.CreateDirectory(roundFrames);
                Volume=.78f;
                sound.CaptureOneShot=(clip,gain,pitch)=>soundEvents.Add(FormattableString.Invariant(
                    $"{s.cueTime-firstDraftTime:F4}\t{clip.name}\t{gain:F4}\t{pitch:F4}"));
            }
            int seenKinds=0, snapshots=0, maxPacket=0, lastHp=run.boss.hearts, draftAt=-1;
            bool emberFrame=false, chainFrame=false, checkedDraft=false, focusReceived=false;
            Vector3 drawnPalm=default,bracedPalm=default;
            bool drawn=false,swept=false,splitKing=false,spawnPortrait=false,portrait=false,photographedPortrait=false;
            float previousChargeAge=-1;
            byte[] finalWindup=null;
            int finalWindupFrame=-1;
            var timings = new System.Collections.Generic.List<float>();
            int frame=0, crossings=0;float next=0;
            using(var host=new GateLink(false,0))
            using(var guest=new GateLink(true,host.BoundPort,IPAddress.Loopback))
            {
                while(s.cueTime-firstDraftTime<360 && !(run.Over && s.cueTime-run.phaseAt>1.5f))
                {
                    float t=s.cueTime;
                    if(lastPhase!=run.phase)
                    {
                        lastPhase=run.phase;
                        roundLog.Add($"{t-firstDraftTime:F2}\t{run.phase}\t{run.wave}\t{run.kills}\t{run.boss.hearts}");
                        if(run.phase==RoguePhase.Won)victoryTime=t-firstDraftTime;
                    }
                    if(recordRounds && frame%2==0)
                    {
                        var camera=run.phase==RoguePhase.Draft || run.phase==RoguePhase.Boss ||
                            (run.phase==RoguePhase.Wave && (t-run.phaseAt)%7<2.6f)?roomCam:pcCam;
                        File.WriteAllBytes(Path.Combine(roundFrames,(frame/2).ToString("D5")+".jpg"),RoguePicture(camera,target,image));
                    }
                    string still=null;
                    var enemy=Array.Find(run.enemies,e=>e.Active);
                    foreach(var e in run.enemies) if(e.Active)seenKinds|=1<<(int)e.kind;
                    if(run.phase==RoguePhase.Draft)
                    {
                        if(draftAt!=run.wave){draftAt=run.wave;next=t+2.65f;}
                        int slot=run.wave==0?Array.IndexOf(run.choices,(int)RogueAugment.Ember):
                            Array.FindIndex(run.choices,id=>DirectRehearsalCard(id) && run.Rank((RogueAugment)id)==0);
                        if(slot<0)slot=Array.FindIndex(run.choices,DirectRehearsalCard);
                        if(slot<0)slot=Array.FindIndex(run.choices,id=>!RogueRun.IsCastCard(id));
                        if(slot<0)slot=Array.IndexOf(run.choices,(int)RogueAugment.Nova);
                        if(slot<0)slot=Array.IndexOf(run.choices,(int)RogueAugment.Glaive);
                        if(slot<0)slot=0;
                        RogueTestAim(RogueDraft.Center(slot,sim.size));
                        if(next-t>1.17f && next-t<1.23f && RogueAimedCard==slot)
                        {
                            still="draft-"+(run.wave+1);
                            if(!checkedDraft)
                            {
                                CheckSpatialDraft(slot);
                                if(film)File.WriteAllBytes(Path.Combine(Evidence,"arena-monitor.jpg"),RoguePicture(pcCam,target,image));
                                if(courtReview)
                                {
                                    CourtReviewStill("court-neutral");
                                    try
                                    {
                                        gate.Project(pcCam,smoothEye+Vector3.right*.065f);
                                        CourtReviewStill("court-lean");
                                    }
                                    finally {gate.Project(pcCam,smoothEye);}
                                }
                                checkedDraft=true;
                            }
                        }
                        if(t>=next && RogueAimedCard==slot)
                        {
                            sim.selectOrigin=sim.hand;
                            sim.selectDirection=(RogueDraft.Center(slot,sim.size)-sim.hand).normalized;
                            sim.selectRayValid=true;
                            sim.selectSerial++;
                            next=t+.75f;
                        }
                    }
                    else if(run.phase==RoguePhase.Wave)
                    {
                        sim.selectRayValid=false;
                        if((run.spell==SpellKind.Echo || run.spell==SpellKind.Aegis || run.spell==SpellKind.Mine) && run.HasOtherSpell)
                            sim.spellSwitchSerial++;
                        if(run.wave==2)
                        {
                            // A measured head lean in the preview shows the parallax of the tower and the near railing.
                            float arc=Mathf.Clamp01((t-run.phaseAt-.3f)/3.4f);
                            sim.eye.x=sim.seat.x+.068f*Mathf.Sin(Mathf.PI*arc);
                            SimLook(Vector3.zero);
                        }
                        if(t>=next && enemy!=null)
                        {
                            FireAtRogue(enemy.Position(t)); next=t+.53f;
                        }
                        if(!proved)
                        {
                            var shot=Array.Find(run.casts,c=>c.id>0 && c.hit && c.from.z<-.02f && c.to.z>.02f);
                            if(shot!=null && t>shot.at+.1f)
                            {
                                Require((sim.palm-shot.from).sqrMagnitude<.0001f,"cast begins at simulated palm");
                                ProveRogueCrossing(shot);proved=true;still="hand-cast";
                            }
                        }
                        foreach(var cast in run.casts)
                        {
                            if(!cast.hit || cast.to.z<.04f || t-cast.at<cast.travel*.76f || t-cast.at>cast.travel)continue;
                            if(cast.spell==SpellKind.Ember && !emberFrame) {still="cinder-cast";emberFrame=true;}
                            if(cast.spell==SpellKind.Chain && !chainFrame) {still="lightning-cast";chainFrame=true;}
                        }
                        if(run.wave==2 && t-run.phaseAt>3 && t-run.phaseAt<3.05f)still="wave-two";
                    }
                    else if(run.phase==RoguePhase.Boss)
                    {
                        var king=run.boss;
                        if(king.phase==HuntPhase.Summon && t-king.phaseAt>HuntRound.RoyalSummonHold-.18f && !spawnPortrait)
                        {
                            CheckRoyalPortrait();
                            spawnPortrait=true;
                        }
                        if(king.phase==HuntPhase.Windup && king.attacks>=2 && t-king.phaseAt>.22f)
                        {
                            float sign=king.target.x>0?-1:1;
                            sim.eye.x=Mathf.MoveTowards(sim.eye.x,sim.seat.x+sign*.20f,.013f);
                        }
                        if(king.attacks==1 && king.phase==HuntPhase.Windup && !portrait && t-king.phaseAt>.25f)
                        {
                            CheckRoyalPortrait();
                            portrait=true;
                        }
                        if(king.phase==HuntPhase.Charge)
                        {
                            float age=t-king.phaseAt;
                            if(king.RoyalBrow(sim.size,t).z<0)crossings++;
                            if(king.attacks==1)
                            {
                                bool Reached(float mark)=>previousChargeAge<mark && age>=mark;
                                if(age<HuntRound.SwipeContact)
                                    Require(king.hearts==lastHp,"breaking the monitor cannot deal sweep damage");
                                if(!splitKing && king.glassAt>=king.phaseAt)
                                {
                                    CheckRoyalCrossing(king);splitKing=true;still="bone-king-crossing";
                                }
                                if(Reached(HuntRound.BurstDuration))still="bone-king-breach";
                                if(Reached(HuntRound.SwipeDraw))
                                {
                                    still="bone-king-draw";
                                    ReadRoyalPalms(out drawnPalm,out bracedPalm);
                                    drawn=true;
                                }
                                if(Reached(HuntRound.SwipeContact))
                                {
                                    Require(king.hearts==lastHp-1,"one ward lost when the fist crosses the player");
                                    void Photograph(string name,Camera shown)=>File.WriteAllBytes(Path.Combine(Evidence,name+".jpg"),RoguePicture(shown,target,image));
                                    CheckRoyalContact(king,film?(Action<string,Camera>)Photograph:null);
                                    still="bone-king-swipe";
                                }
                                if(Reached(HuntRound.SwipeRelease))
                                {
                                    still="bone-king-follow";
                                    ReadRoyalPalms(out var follow,out var brace);
                                    float travel=Vector3.Distance(drawnPalm,follow),support=Vector3.Distance(bracedPalm,brace);
                                    Require(drawn && travel>.09f && travel>support*1.8f,"one-arm follow-through; swinging "+travel+" bracing "+support);
                                    swept=true;
                                }
                                previousChargeAge=age;
                            }
                        }
                        if(king.attacks==1 && king.phase==HuntPhase.Recover && t-king.phaseAt>.11f && t-king.phaseAt<.17f)still="ward-hit";
                        if(king.phase==HuntPhase.Recover)
                        {
                            if(king.attacks==1 && king.hearts==lastHp-1)hit=true;
                            if(king.attacks>=2 && hit && king.hearts==lastHp-1 && !evaded)
                            {
                                CheckRoyalWithdrawal(king);evaded=true;
                            }
                            if(t-king.phaseAt>.54f && t>next && king.attacks>=2)
                            {FireAtRogue(king.RoyalAimCenter(sim.size,t,true));next=t+.42f;}
                        }
                    }
                    else if(run.phase==RoguePhase.Won)still=frame%18==0?"victory":null;
                    if(run.phase==RoguePhase.Wave)lastHp=run.boss.hearts;
                    host.Tick(null,Snapshot()); guest.Tick(sim,null);
                    maxPacket=Math.Max(maxPacket,host.LastPacketSize);
                    var copy=guest.wire?.rogue;
                    if(copy!=null && copy.phase==RoguePhase.Draft && guest.wire.draftFocus>=0 && guest.wire.draftFocus==RogueAimedCard)focusReceived=true;
                    if(copy!=null && copy.wave>=1 && copy.seed==run.seed && guest.wire.hunt!=null)
                    { snapshots++; if(Array.Exists(copy.casts,c=>c!=null && c.id>0)) net=true; }
                    yield return new WaitForEndOfFrame();
                    if(film)
                    {
                        var shown=run.Over ? pcCam : roomCam;
                        bool firstWindup=run.phase==RoguePhase.Boss && run.boss.phase==HuntPhase.Windup && run.boss.attacks==1;
                        byte[] bytes=null;
                        if(!courtReview || still!=null || firstWindup)
                            bytes=RoguePicture(shown,target,image);
                        if(!courtReview)File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),bytes);
                        if(courtReview)
                        {
                            float age=t-run.phaseAt;
                            bool record=run.phase==RoguePhase.Wave && (run.wave==1 && age<7 || run.wave==2 && age<4);
                            if(record && frame%2==0)
                            {
                                File.WriteAllBytes(Path.Combine(monitorFrames,frame.ToString("D4")+".jpg"),RoguePicture(pcCam,target,image));
                                if(run.wave==1 && age<5)
                                    File.WriteAllBytes(Path.Combine(handFrames,frame.ToString("D4")+".jpg"),bytes??RoguePicture(roomCam,target,image));
                            }
                            if(still=="hand-cast" || still=="wave-two" || still=="bone-king-breach")
                                CourtReviewStill("court-"+still);
                        }
                        if(firstWindup)
                        {
                            finalWindup=bytes;finalWindupFrame=frame;
                            if(!photographedPortrait && s.cueTime-run.boss.phaseAt>=HuntRound.RoyalWindupHold-2*motionStep)
                            {
                                File.WriteAllBytes(Path.Combine(Evidence,"bone-king-at-glass.jpg"),RoguePicture(pcCam,target,image));
                                photographedPortrait=true;
                            }
                        }
                        else if(finalWindup!=null)
                        {
                            Require(finalWindupFrame==frame-1 && run.boss.phase==HuntPhase.Charge,"last held portrait leads directly to explosion");
                            File.WriteAllBytes(Path.Combine(Evidence,"bone-king-windup.jpg"),finalWindup);
                            Debug.Log("ROGUE FILM bone-king-windup frame "+finalWindupFrame);
                            finalWindup=null;
                        }
                        if(still!=null && still.StartsWith("bone-king-"))Debug.Log("ROGUE FILM "+still+" frame "+frame);
                        if(still!=null)File.WriteAllBytes(Path.Combine(Evidence,still+".jpg"),bytes);
                        if(still=="wave-two")
                            File.WriteAllBytes(Path.Combine(Evidence,"wave-two-monitor.jpg"),RoguePicture(pcCam,target,image));
                    }
                    else if (frame>15 && (run.phase==RoguePhase.Wave || run.phase==RoguePhase.Boss))
                    {
                        // A minimized player can skip presentation entirely. Explicitly draw the physical
                        // screen followed by the room view and wait for one GPU pixel before stopping time.
                        var previous=roomCam.targetTexture;
                        var active=RenderTexture.active;
                        renderTimer.Restart();
                        try
                        {
                            pcCam.Render();roomCam.targetTexture=target;roomCam.Render();
                            RenderTexture.active=target;pixelProbe.ReadPixels(new Rect(0,0,1,1),0,0,false);
                        }
                        finally {roomCam.targetTexture=previous;RenderTexture.active=active;renderTimer.Stop();}
                        timings.Add((float)renderTimer.Elapsed.TotalMilliseconds);
                    }
                    frame++; yield return null;
                }
            }
            RenderTexture.ReleaseTemporary(target);Destroy(image);Destroy(pixelProbe);
            File.WriteAllLines(Path.Combine(Evidence,"round-times.tsv"),roundLog);
            if(recordRounds)
            {
                sound.CaptureOneShot=null;
                File.WriteAllLines(Path.Combine(Evidence,"round-sounds.tsv"),soundEvents);
            }
            Require(run.phase==RoguePhase.Won && run.kills==80 && run.wave==10 && run.boss.bossHp==0,"normal draft + ten rounds + boss victory; phase="+run.phase+" kills="+run.kills);
            Require(proved && hit && evaded && crossings>0 && seenKinds==7,"cast, damage, dodge, boss crossing, three monster species");
            Require(checkedDraft && focusReceived && spawnPortrait && portrait && swept && splitKing,"world-space card focus, network state, two visible idle palms from spawn, split body and unilateral swipe");
            Require(!film || photographedPortrait,"actual monitor-only portrait recorded before the first lunge");
            Require(net && snapshots>8 && maxPacket<8192,"actual UDP state and cast received by headset client");
            int seed=run.seed; yield return LockKey(Key.R);
            Require(Rogue.phase==RoguePhase.Draft && Rogue.seed!=seed && Rogue.MonstersDefeated==0 &&
                Rogue.roomReturns==0 && Rogue.swipesDodged==0 && Array.TrueForAll(Rogue.ranks,rank=>rank==0),
                "replay clears kills, returns, dodges and learned ranks");
            sim.eye=sim.seat; SimLook(Vector3.zero);
            simAimSet=false; yield return null; yield return null;
            var pointer=InputSystem.AddDevice<Mouse>();
            int restartSlot=Array.FindIndex(Rogue.choices,DirectRehearsalCard);
            Require(restartSlot>=0,"fresh seed contains a direct-hit spell for the mouse probe");
            var cardPoint=RogueDraft.Center(restartSlot,sim.size);
            yield return RogueClick(pointer,roomCam.WorldToScreenPoint(gate.frame.TransformPoint(cardPoint)));
            Require(Rogue.wave==1,"mouse ray picks the floating card in front of the simulated monitor");
            sim.tracked=false;yield return null;float held=s.cueTime;sim.castSerial++;sim.recallSerial++;
            yield return new WaitForSeconds(.2f); Require(s.cueTime==held,"tracking loss freezes whole run");
            sim.tracked=true;yield return null;yield return null;
            Require(Array.TrueForAll(Rogue.casts,c=>c.id==0),"gestures during freeze discarded on relink");
            yield return Until(()=>Array.Exists(Rogue.enemies,e=>e.Active),"room-preview enemy for mouse");
            var targetEnemy=Array.Find(Rogue.enemies,e=>e.Active);
            var projected=roomCam.WorldToScreenPoint(gate.frame.TransformPoint(targetEnemy.Position(s.cueTime)));
            yield return RogueClick(pointer,projected);
            yield return Until(()=>Array.Exists(Rogue.casts,c=>c.id>0 && c.hit),"desktop pointer casts from hand and hits");
            InputSystem.RemoveDevice(pointer);
            motionStep=.095f; yield return Until(()=>Rogue.phase==RoguePhase.Lost,"persistent enemy contact ends second run",60);
            if (!film && timings.Count>100)
            {
                timings.Sort();
                float mean=0;foreach(float ms in timings)mean+=ms;
                File.WriteAllText(Path.Combine(Evidence,"timing.txt"),
                    $"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {Screen.width}x{Screen.height} / vSync {QualitySettings.vSyncCount}\n"+
                    $"Windows offscreen monitor + simulated room render at combat frames, synchronized one-pixel GPU readback. Excludes gameplay tick, display present, JPEG and disk I/O. {timings.Count} frames; mean {mean/timings.Count:F2} ms, median {timings[timings.Count/2]:F2} ms, p95 {timings[(int)(.95f*timings.Count)]:F2} ms.\n");
            }
            string result=$"Rendered Windows run with simulated hands. Ten world-space drafts and ten rounds, 80 monsters, Bone King defeated at {victoryTime:F2}s from first draft. Verified hand focus, spell crossing, contact damage, dodge, victory, defeat, replay and tracking recovery. Loopback delivered {snapshots} sampled states, largest packet {maxPacket} bytes. {frame} frames at 30 simulation steps/s.";
            File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),result);
            Debug.Log("ROGUE REHEARSAL PASSED "+result);Application.Quit();
        }
    }
}
