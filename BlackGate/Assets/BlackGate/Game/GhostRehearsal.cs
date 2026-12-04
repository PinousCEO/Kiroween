using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using LivingPartner.Shared;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        IEnumerator TestMonsterDefense()
        {
            evidenceFolder="MonsterDefense"; Directory.CreateDirectory(Evidence);
            motionStep=.10f;
            yield return Until(()=>s.cue==Cue.GhostPortal,"launch with room ghosts");
            yield return Until(()=>s.cue==Cue.MonsterDefense,"portal leads into defense");
            Require(defense.alive==8 && defense.phase==SwarmPhase.Intro,"eight original arrivals");
            sim.tracked=false;
            var held=defense.IntroLeft;
            yield return new WaitForSeconds(.25f);
            Require(Mathf.Approximately(held,defense.IntroLeft),"freeze on lost tracking"); sim.tracked=true;
            simAimSet=true; simAim=sim.hand+new Vector3(1,0,0);
            motionStep=1f/24; roomView=true;
            roomCam.fieldOfView=59;
            bool film=Arg("-gate-film");
            var target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            string frames=Path.Combine(Path.GetTempPath(),"blackgate-defense-"+System.Diagnostics.Process.GetCurrentProcess().Id);
            if(film) { Directory.CreateDirectory(frames); Debug.Log("DEFENSE FRAMES "+frames); }
            bool crossed=false,inside=false,bolt=false,received=false;
            for(int frame=0;frame<155;frame++)
            {
                if(defense.phase==SwarmPhase.Choosing) PickDefenseCard(0);
                for(int i=0;i<defense.monsters.Length;i++)
                {
                    var m=defense.monsters[i]; if(!m.alive) continue;
                    inside|=m.pos.Z>.01f;
                    crossed|=m.state==SwarmState.Chase && m.pos.Z<-.02f;
                    if(frame>=70) { simAim=UnityPoint(m.pos); break; }
                }
                foreach(var b in defense.bolts) if(b.alive) bolt=true;
                if(!string.IsNullOrEmpty(swarmPicture))
                {
                    var packet=Snapshot();
                    var restored=JsonUtility.FromJson<GateWire>(JsonUtility.ToJson(packet));
                    received|=restored.swarm==swarmPicture && System.Convert.FromBase64String(restored.swarm).Length%SwarmPicture.Stride==0;
                    Require(System.Text.Encoding.UTF8.GetByteCount(JsonUtility.ToJson(packet))<8100,"transport snapshot size");
                }
                yield return new WaitForEndOfFrame();
                if(film || frame==27 || frame==83)
                {
                    pcCam.Render();
                    var old=roomCam.targetTexture; var active=RenderTexture.active;
                    roomCam.targetTexture=target; roomCam.Render(); RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false); image.Apply(false);
                    roomCam.targetTexture=old; RenderTexture.active=active;
                    var jpg=image.EncodeToJPG(92);
                    if(film) File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),jpg);
                    if(frame==27 || frame==83) File.WriteAllBytes(Path.Combine(Evidence,"wave-"+frame+".jpg"),jpg);
                }
                yield return null;
            }
            target.Release(); Destroy(target); Destroy(image);
            Require(inside && crossed && bolt && defense.kills>0,"inside, crossed glass, shot and defeated by pointing");
            Require(received,"active wave snapshot round trip");
            motionStep=.075f;
            defense.GiveXp(defense.XpNeed);
            yield return Until(()=>defense.phase==SwarmPhase.Choosing,"charm offer");
            int charm=defense.choices[1],rank=defense.aug[charm];
            yield return LockKey(Key.Digit2);
            Require(defense.aug[charm]==rank+1,"keyboard charm pick");
            while(defense.phase==SwarmPhase.Choosing) PickDefenseCard(0);
            defense.GiveXp(defense.XpNeed);
            yield return Until(()=>defense.phase==SwarmPhase.Choosing,"hand selection offer");
            yield return null;
            Vector2 choicePoint=Vector2.zero; int points=0;
            for(int y=1;y<40;y++) for(int x=1;x<40;x++)
            {
                var uv=new Vector2(x/40f,y/40f);
                if(ui.DefenseCardAt(uv)==2) { choicePoint+=uv; points++; }
            }
            Require(points>0,"third charm visible at calibrated screen position");
            choicePoint/=points;
            var hit=new Vector3((choicePoint.x-.5f)*sim.size.x,(.5f-choicePoint.y)*sim.size.y,0);
            sim.fingerValid=true; sim.finger=sim.hand; sim.fingerForward=(hit-sim.finger).normalized;
            yield return Until(()=>AimedCard==2,"index ray highlights third charm");
            int handCharm=defense.choices[2],oldRank=defense.aug[handCharm]; sim.selectSerial++;
            yield return Until(()=>defense.aug[handCharm]==oldRank+1,"pinch accepts highlighted charm");
            sim.fingerValid=false;
            while(defense.phase==SwarmPhase.Choosing) PickDefenseCard(0);
            // Move only the long wave timer and boss HP to exercise the actual
            // emergence, targeting, collision, victory and HUD in a short rehearsal.
            defense.SkipTo(SwarmSim.BossAt-.1f);
            yield return Until(()=>defense.bossOut,"150 second boss arrival");
            defense.monsters[defense.bossIndex].hp=1;
            simAim=UnityPoint(defense.monsters[defense.bossIndex].pos);
            yield return Until(()=>defense.phase==SwarmPhase.Over && defense.won,"boss defeated by pointed bolt");
            yield return LockKey(Key.R);
            Require(defense.phase==SwarmPhase.Intro && defense.kills==0 && defense.hearts==5,"fresh replay");
            yield return Until(()=>defense.phase==SwarmPhase.Play,"second defense");
            simAim=sim.hand+Vector3.left;
            for(int i=5;i>0;i--)
            {
                yield return Until(()=>defense.iframes<=0,"damage cooldown");
                defense.Put(SwarmKind.Mini,Num(sim.eye+Vector3.down*.20f));
                yield return Until(()=>defense.hearts<i,"heart lost");
            }
            Require(defense.phase==SwarmPhase.Over && !defense.won,"loss at zero hearts");
            yield return LockKey(Key.Enter);
            Require(s.cue==Cue.None && s.page==Page.Network,"return to originating map");
            File.WriteAllText(Path.Combine(Evidence,"PASSED.txt"),"PC simulated. Ghost and skeleton transition, tracking loss, eight arrivals, inside/outside, pointing, kill, XP offer, keyboard and simulated finger/pinch selection, timed boss checkpoint, win, retry, damage, loss and return passed.");
            Debug.Log("MONSTER DEFENSE REHEARSAL PASSED"); Application.Quit();
        }
        // Render the measured room half over transparent black, then isolate the
        // effects from the actors and test visibility beyond the physical rectangle.
        void CheckRoomEffects(Camera camera,RenderTexture target)
        {
            var data=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var background=camera.backgroundColor;
            var eye=camera.transform.position;
            bool post=data.renderPostProcessing;
            var rgba=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
            var muted=new System.Collections.Generic.List<Renderer>();
            var frame=new GameObject("Headset rendering check").transform;
            frame.SetPositionAndRotation(gate.frame.position,gate.frame.rotation);
            var surveyed=new GateBoundary(frame){size=gate.size};
            var xrStage=new StageView(surveyed,catalog,true,casualLaunch:true);
            bool wasVisible=gate.frame.gameObject.activeSelf;
            try
            {
                gate.frame.gameObject.SetActive(false);
                xrStage.Apply(Snapshot(),0);
                var intake=frame.Find("Spectral intake");
                Require(intake && !intake.Find("Measured portal mouth/Aperture inside the glass"),
                    "headset stage leaves the physical display visible");
                camera.backgroundColor=Color.clear; data.renderPostProcessing=false;
                void Read()
                {
                    camera.Render(); RenderTexture.active=target;
                    rgba.ReadPixels(new Rect(0,0,rgba.width,rgba.height),0,0,false); rgba.Apply(false);
                }
                Read();
                File.WriteAllBytes(Path.Combine(Evidence,"room-effects.png"),rgba.EncodeToPNG());
                foreach(var r in intake.GetComponentsInChildren<Renderer>(true))
                {
                    if(r.gameObject.layer!=Realm.RoomLayer || !r.enabled) continue;
                    if(r.name=="Portal rim" || r.name=="Infall trails and cinders") continue;
                    muted.Add(r); r.enabled=false;
                }
                for(int side=-1;side<=1;side+=2)
                {
                    camera.transform.position=eye+camera.transform.right*(side*.032f);
                    Read();
                    var pixels=rgba.GetPixels32();
                    var lo=new Vector2(1,1); var hi=Vector2.zero;
                    for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2)
                    {
                        Vector2 q=camera.WorldToViewportPoint(gate.frame.TransformPoint(new Vector3(x*gate.size.x*.5f,y*gate.size.y*.5f,0)));
                        lo=Vector2.Min(lo,q); hi=Vector2.Max(hi,q);
                    }
                    int lit=0,offScreen=0,clear=0;
                    int x0=Mathf.FloorToInt(lo.x*rgba.width), x1=Mathf.CeilToInt(hi.x*rgba.width);
                    int y0=Mathf.FloorToInt(lo.y*rgba.height), y1=Mathf.CeilToInt(hi.y*rgba.height);
                    for(int y=0;y<rgba.height;y++) for(int x=0;x<rgba.width;x++)
                    {
                        var pixel=pixels[y*rgba.width+x];
                        if(pixel.a==0) clear++;
                        if(pixel.a<24 || pixel.r<45) continue;
                        lit++;
                        if(x<x0 || x>x1 || y<y0 || y>y1) offScreen++;
                    }
                    Debug.Log($"PORTAL ROOM FX eye {side}: {lit} lit pixels, {offScreen} outside monitor, {clear} transparent / {pixels.Length}");
                    Require(lit>pixels.Length/900 && offScreen>pixels.Length/25000 && clear>pixels.Length/2,
                        "room sparks and portal sleeve visible beyond glass on transparent field");
                }
            }
            finally
            {
                foreach(var r in muted) r.enabled=true;
                camera.transform.position=eye; camera.backgroundColor=background; data.renderPostProcessing=post;
                frame.gameObject.SetActive(false);
                xrStage.Dispose(); Destroy(frame.gameObject);
                gate.frame.gameObject.SetActive(wasVisible); Destroy(rgba);
            }
        }

        IEnumerator TestGhostPortal()
        {
            evidenceFolder = "GhostPortal";
            Directory.CreateDirectory(Evidence);
            yield return Until(() => s.cue == Cue.GhostPortal, "portal launcher");
            int version = s.version;
            yield return LockKey(Key.G);
            Require(s.version == version, "one intake for repeated input");
            sim.tracked = false;
            float heldAt = s.cueTime;
            yield return new WaitForSeconds(.4f);
            Require(Mathf.Approximately(heldAt, s.cueTime), "portal freezes on lost tracking");
            sim.tracked = true;

            var snapshot = Snapshot();
            Require(snapshot.casual && snapshot.cell == -1 && stage.cells == null, "archive excluded on the monitor");
            Require(!stage.preview.root.Find("Archive preview scenery"), "no simulated room in casual preview");
            foreach (var size in new[] { new Vector2(.21f, .11f), snapshot.size, new Vector2(1.4f, .81f) })
            {
                snapshot.size = size;
                for (int i = 0; i < GhostPortal.Count; i++)
                {
                    int entries = 0;
                    float crownAt = -1, hemAt = -1;
                    float prevZ = -1;
                    for (float time = 0; time < GhostPortal.Duration; time += .01f)
                    {
                        Vector3 p = GhostPortal.Position(snapshot, i, time, out float u);
                        if (u > .29f && u < .98f)
                        {
                            Vector3 axis = GhostPortal.Heading(snapshot,i,time,p,u)*Vector3.up;
                            Vector3 velocity = GhostPortal.Position(snapshot,i,time+.005f,out _) - GhostPortal.Position(snapshot,i,time-.005f,out _);
                            Require(Vector3.Dot(axis,velocity.normalized)>.97f,"crown follows flight tangent");
                            float extent = GhostPortal.BodySize(snapshot,i,time,u);
                            Vector3 crown = p+axis*(extent*.80f), hem=p-axis*(extent*(.65f+.52f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.07f,.58f,u))));
                            if (crownAt<0 && crown.z>=0) crownAt=time;
                            if (hemAt<0 && hem.z>=0) hemAt=time;
                        }
                        if (prevZ < 0 && p.z >= 0)
                        {
                            entries++;
                            Require(Mathf.Abs(p.x) < size.x * .38f && Mathf.Abs(p.y) < size.y * .38f, "portal throat within glass");
                        }
                        prevZ = p.z;
                    }
                    Require(crownAt>0 && hemAt>crownAt+.02f,"head enters the glass before trailing hem");
                    Require(entries == 1 && prevZ > .5f, "ghost enters once and recedes");
                }
            }
            if (portalVisitor)
            {
                simYaw = 110;
                yield return Until(() => visitorLookingForPlayer, "visitor waits while player looks away");
                float peekAt = s.cueTime;
                yield return new WaitForSeconds(.26f);
                Require(Mathf.Approximately(s.cueTime, peekAt) && Snapshot().paused, "both displays hold the peek");
                simYaw = 0;
                yield return Until(() => s.cueTime > peekAt + .1f, "visitor reacts when player turns back");
            }
            yield return Until(() => s.cue == Cue.None, "portal closes");
            motionStep = 1f / 30;
            yield return LockKey(Key.G);
            Require(s.cue == Cue.GhostPortal && s.cueTime < .25f, "replay starts clean");
            bool film = Arg("-gate-film");
            var filmTarget = film ? new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) : null;
            var image = film ? new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false) : null;
            string frames = Path.Combine(Path.GetTempPath(), "blackgate-portal-" + System.Diagnostics.Process.GetCurrentProcess().Id);
            if (film) { Directory.CreateDirectory(frames); Debug.Log("PORTAL FRAMES " + frames); }
            int shot = 0;
            bool checkedRoom = false;
            float oldFov = roomCam.fieldOfView;
            while (s.cue == Cue.GhostPortal)
            {
                float time = s.cueTime;
                // On the monitor-only cut, record the actual projected PC picture.
                // On the room cut, turn the simulated head to follow the flock.
                roomView = !Arg("-gate-monitor-film");
                float glance = Mathf.Sin(Mathf.Clamp01((time-.4f)/4.1f)*Mathf.PI);
                float lean=Mathf.Sin(Mathf.Clamp01((time-5)/6f)*Mathf.PI);
                sim.eye=sim.seat+new Vector3(.085f*lean,0,.035f*lean);
                simYaw=-39*glance-7f*lean; simPitch=-6f*glance+4f*lean;
                roomCam.fieldOfView=59;
                yield return new WaitForEndOfFrame();
                if (film)
                {
                    var camera = roomView ? roomCam : pcCam;
                    if (roomView)
                    {
                        pcCam.Render();
                        if (Arg("-gate-film-pair"))
                        {
                            string monitorDir=Path.Combine(frames,"monitor");
                            if (shot==0) Directory.CreateDirectory(monitorDir);
                            var before=RenderTexture.active; RenderTexture.active=monitorPicture;
                            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false); image.Apply(false);
                            RenderTexture.active=before;
                            File.WriteAllBytes(Path.Combine(monitorDir,shot.ToString("D4")+".jpg"),image.EncodeToJPG(92));
                        }
                    }
                    var previous = camera.targetTexture;
                    var active = RenderTexture.active;
                    camera.targetTexture = filmTarget;
                    camera.Render();
                    RenderTexture.active = filmTarget;
                    image.ReadPixels(new Rect(0, 0, filmTarget.width, filmTarget.height), 0, 0, false);
                    image.Apply(false);
                    if (roomView && !checkedRoom && time>=8.10f && Arg("-gate-film-pair"))
                    {
                        CheckRoomEffects(camera,filmTarget);
                        checkedRoom=true;
                    }
                    camera.targetTexture = previous;
                    RenderTexture.active = active;
                    File.WriteAllBytes(Path.Combine(frames, shot.ToString("D4") + ".jpg"), image.EncodeToJPG(92));
                }
                shot++;
                yield return null;
            }
            roomCam.fieldOfView=oldFov;
            if (filmTarget) { filmTarget.Release(); Destroy(filmTarget); Destroy(image); }
            Require(s.page == Page.Network && !Busy, "returns to originating map");
            roomView = false; SimCentre(); motionStep = 0;
            Open(Subject.Watcher);
            yield return Until(() => s.page == Page.Cell, "enter interview after intake");
            StartWatcherCrossing();
            yield return Until(() => s.page == Page.Failed, "man exits before second effect");
            yield return LockKey(Key.G);
            Require(s.cue == Cue.GhostPortal, "open portal after man");
            Require(Snapshot().PlaceOf(Subject.Watcher)==Place.Gone && C.entityLocation==Place.Room,"archived actor hidden while session persists");
            motionStep = .10f;
            yield return Until(() => s.cue == Cue.None, "second effect completes");
            Require(s.page == Page.Failed && C.entityLocation == Place.Room, "interview outcome survives intake");
            ReconnectLock();
            Require(s.page == Page.Network, "interview retry after portal");
            File.WriteAllText(Path.Combine(Evidence, "PASSED.txt"), "PC simulated. Launch, repeated input, lost tracking, 12 head-first crossings on three monitor sizes, crown and hem timing, clean paired layers, replay, interview failure and reconnect passed.");
            Debug.Log("GHOST PORTAL REHEARSAL PASSED"); Application.Quit();
        }
    }
}
