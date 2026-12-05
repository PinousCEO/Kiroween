using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlackGate
{
    /// <summary>
    /// DON'T LOOK AWAY. On the PC this component owns the whole game: the site, the cells, the rules and the save
    /// file. On the Quest (<see cref="headset"/>) it only measures the room and draws what the PC tells it to.
    /// </summary>
    public partial class BlackGateGame : MonoBehaviour
    {
        public bool headset;
        public GateCatalog catalog;

        Scenario story;
        Session s;
        GateBoundary gate;
        StageView stage;
        GateLink link;
        SiteUI ui;
        GlassComposite glassPane;
        Sound sound;
        RogueSound rogueSound;
        Camera pcCam, roomCam, feedCam;
        readonly RenderTexture[] feeds = new RenderTexture[Subject.Count], mosaics = new RenderTexture[Subject.Count];
        RenderTexture entryFeed;
        int entryCell = -1;
        readonly bool[] feedStale = { true, true, true, true, true };
        Vector3 simAim; bool simAimSet;
        Page feedPage = (Page)(-1);
        RenderTexture monitorPicture;
        Volume grade;

        HeadSample head, sim;
        GateWire wire = new GateWire();
        readonly ObservationLatch gaze = new ObservationLatch();
        Vector3 walk, smoothEye, smoothForward = Vector3.forward;
        float yaw, pitch, simYaw, simPitch;
        bool hasEye, live, paused, devMode, devOpen, roomView, rehearsal, chatOpen;
        float transition, transitionLength, saveAt, frameMs, windowBlend;
        int transitionTarget = -1;
        bool transitionBack, invadeOnReturn;
        float intensity = 1f, volume, flash = 0.5f;
        string hint = "";

        const float EyeHeight = 1.6f;
        string SaveFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "../UserData"));
        string SavePath => Path.Combine(SaveFolder, LockTrial ? "black-gate-locks.json" : devMode ? "black-gate-dev.json" : "black-gate.json");

        CellRecord C => s.cells[s.active];
        bool Active => s.active >= 0 && s.active < Subject.Count;
        bool Tracked => live ? link != null && link.Fresh && link.head?.tracked == true : sim.tracked;
        bool Frozen => paused || !Tracked;
        bool CueRunning => s.cue != Cue.None;

        Keyboard rehearsalKeyboard;
        Keyboard Keys => rehearsalKeyboard ?? Keyboard.current;
        bool Press(Key k) => Keys != null && Keys[k].wasPressedThisFrame;
        bool Hold(Key k) => Keys != null && Keys[k].isPressed;
        static bool Arg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        bool rogueLaunch;
        bool startingGame;
        public bool RoyalPreview { get; private set; }
        public bool CasualStage => s != null && (s.cue == Cue.RogueRun || s.cue == Cue.GhostHunt || s.cue == Cue.GhostPortal || s.cue == Cue.MonsterDefense || ghostDemo && s.page == Page.Network);

        View CurrentView
        {
            get
            {
                if (CasualStage || s.page == Page.Reverse) return View.Window;
                if (s.page != Page.Cell) return View.Site;
                // when the thing in HASH_FRAGMENT comes for the glass the feed cuts back to the fixed camera
                var c = Active ? s.cells[s.active] : null;
                if (c != null && s.active == Subject.Crawler && c.entityLocation == Place.Room && c.pose == 1 && c.poseTime < CrawlerActor.EmergeLength) return View.Window;
                return s.active == Subject.Watcher || s.active == Subject.Imitator || s.active == Subject.Unlit ? View.Window : View.Explore;
            }
        }

        // ------------------------------------------------------------------ start-up
        void Awake()
        {
            bool showBoot = !headset && !Application.isBatchMode && RogueBootPlate.IsGameLaunch(Environment.GetCommandLineArgs());
            if (showBoot)
            {
                startingGame = true;
                gameObject.AddComponent<RogueBootPlate>().Show(() =>
                {
                    InitializeGame();
                    startingGame = false;
                });
            }
            else InitializeGame();
        }

        void InitializeGame()
        {
            AudioListener.pause = true;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = headset ? 0 : 1;
            Application.targetFrameRate = headset ? 72 : 120;
            if (!catalog) throw new InvalidOperationException("BLACK GATE has no asset catalog assigned");
            var frame = new GameObject("Monitor frame").transform;
            gate = new GateBoundary(frame);
            if (headset) { StartHeadset(); return; }

            motionRun = Arg("-gate-motion");
            bool lockTest = Arg("-gate-lock-test");
            bool defenseTest = Arg("-gate-defense-test");
            bool huntTest = Arg("-gate-hunt-test");
            bool ghostTest = Arg("-gate-ghost-test") || defenseTest;
            bool rogueTest = Arg("-gate-rogue-test");
            bool defaultShow = !Application.isBatchMode && !Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("-gate-", StringComparison.Ordinal));
            ghostPreview = (Application.isEditor && defaultShow) || Arg("-gate-ghost-preview") || Arg("-gate-rogue-preview") || ghostTest || huntTest || rogueTest;
            RoyalPreview = Arg("-gate-king");
            ghostDemo = Arg("-gate-ghosts") || Arg("-gate-rogue") || RoyalPreview || Arg("-gate-hunt") || ghostPreview || defaultShow;
            portalVisitor = defaultShow || Arg("-gate-monsters");
            huntLaunch = huntTest || Arg("-gate-hunt");
            rogueLaunch = ghostDemo && !huntLaunch && !ghostTest && !Arg("-gate-portal-show") && !Arg("-gate-defense-after-portal");
            defenseAfterPortal = defaultShow || Arg("-gate-defense-after-portal") || defenseTest;
            rehearsal = Arg("-gate-rehearsal") || motionRun || lockTest || Arg("-gate-crossing-test") || ghostTest || huntTest || rogueTest;
            CrossingPreview = Arg("-gate-crossing") || Arg("-gate-crossing-test");
            InterviewDemo = Arg("-gate-interview");
            LockTrial = ghostDemo || CrossingPreview || lockTest || (!rehearsal && !Arg("-gate-archive") && !Arg("-gate-dev"));
            story = Scenario.Load(LockTrial);
            if (InterviewDemo)
            {
                story.lockOrder = new[] { Subject.Watcher };
                var stone = story.nodes.Find(node => node.kind == "cell" && node.cell == Subject.Gargoyle);
                stone.kind = "locked"; stone.@lock = story.T("graph.readOnly");
                story.lines.RemoveAll(line => line.on == "lock.severed");
            }
            devMode = !LockTrial && (Application.isEditor || Arg("-gate-dev") || rehearsal);
            sim = HeadSample.Simulated();
            head = sim;
            smoothEye = sim.eye;
            gate.size = sim.size;
            if (ghostDemo && !ghostPreview) Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            GateLook.Atmosphere();
            SetupCameras();
            stage = new StageView(gate, catalog, false, roomPreview: roomCam != null, casualLaunch: ghostDemo);
            try { link = new GateLink(false,Arg("-gate-rogue-test") ? 0 : GateLink.Port); } catch (Exception e) { Debug.LogWarning("BLACK GATE: LAN link unavailable: " + e.Message); }
            live = !ghostPreview && !rehearsal && (ghostDemo || InterviewDemo || CrossingPreview || PlayerPrefs.GetInt("gate.live", 0) == 1);
            if (ghostDemo || CrossingPreview || InterviewDemo) NewSession(); else LoadOrCreate();
            intensity = PlayerPrefs.GetFloat("gate.intensity", 1f); flash = PlayerPrefs.GetFloat("gate.flash", 0.5f);
            if (rogueLaunch) Volume=PlayerPrefs.GetFloat("kiroween.sfx",.78f);
            ui = new SiteUI(this, story, catalog, gameObject);
            glassPane = new GlassComposite(catalog, pcCam, ui);
            ResetExplore();
            if (ghostDemo)
            {
                s.page = Page.Network;
                roomView = ghostPreview;
                if (roomView && rogueLaunch) simPitch=Quaternion.LookRotation(-sim.eye).eulerAngles.x;
                ghostAutoStart = true;
            }
            if (CrossingPreview) Enter(Subject.Watcher);
            if (rogueTest) StartCoroutine(TestRogueRun());
            else if (huntTest) StartCoroutine(TestGhostHunt());
            else if (defenseTest) StartCoroutine(TestMonsterDefense());
            else if (ghostTest) StartCoroutine(TestGhostPortal());
            else if (Arg("-gate-crossing-test")) StartCoroutine(TestCrossingPreview());
            else if (lockTest) StartCoroutine(RehearseLocks()); else if (motionRun) StartCoroutine(Motion()); else if (rehearsal) StartCoroutine(Rehearse());
        }

        void SetupCameras()
        {
            pcCam = Camera.main;
            if (!pcCam) { pcCam = new GameObject("Screen camera").AddComponent<Camera>(); pcCam.tag = "MainCamera"; pcCam.gameObject.AddComponent<AudioListener>(); }
            Configure(pcCam, (1 << Realm.ScreenLayer) | (1 << GlassComposite.Layer));
            if (!LockTrial || ghostPreview)
            {
                roomCam = new GameObject("Room preview camera").AddComponent<Camera>();
                Configure(roomCam, 1 << Realm.RoomLayer);
                roomCam.enabled = false; roomCam.depth = 2; roomCam.fieldOfView = rogueLaunch ? 41f : 78f;
            }
            feedCam = new GameObject("Node feed camera").AddComponent<Camera>();
            Configure(feedCam, 1 << Realm.ScreenLayer);
            feedCam.enabled = false;
            grade = new GameObject("Grade").AddComponent<Volume>();
            grade.isGlobal = true;
            grade.profile = Instantiate(catalog.Get<VolumeProfile>("post"));
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        static void Configure(Camera cam, int mask)
        {
            cam.cullingMask = mask; cam.nearClipPlane = 0.03f; cam.farClipPlane = 40f; cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.useOcclusionCulling = false;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (!data) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.renderShadows = true; data.requiresColorOption = CameraOverrideOption.On; data.requiresDepthOption = CameraOverrideOption.On;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;
        }

        /// <summary>The same geometry is cut on opposite sides of the glass for the two cameras.</summary>
        void BeforeCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam == roomCam) gate.Clip(-1);
            else if (cam == pcCam || cam == feedCam) gate.Clip(1);
        }

        void LoadOrCreate()
        {
            s = null;
            try
            {
                if (!rehearsal && File.Exists(SavePath))
                {
                    var loaded = JsonUtility.FromJson<Session>(File.ReadAllText(SavePath));
                    if (loaded != null && loaded.format == Session.Format && loaded.cells != null && loaded.cells.Length == Subject.Count) s = loaded;
                }
            }
            catch (Exception e) { Debug.LogWarning("BLACK GATE: save unreadable, starting clean: " + e.Message); }
            if (s == null) { NewSession(); return; }
            slamDone = s.cue == Cue.Exit && s.cueTime >= WatcherActor.Slam && s.blood > 0.99f;
            landedRaised = s.cue == Cue.Drop && s.cells[Subject.Crawler].pose >= 4;
        }

        void NewSession()
        {
            s = new Session { mode = story.defaultMode };
            if (LockTrial) s.cells[Subject.Gargoyle].markPattern = UnityEngine.Random.Range(0, 6);
            roomView = false; chatOpen = false; feedbackUntil = 0;
            gaze.Reset(); transition = 0; invadeOnReturn = false; hint = "";
            Raise("boot");
        }

        public void Restart()
        {
            NewSession(); ResetExplore(); Save();
            ui?.Rebuild();
        }

        void Save()
        {
            if (headset || s == null || rehearsal || ghostDemo || CrossingPreview || InterviewDemo || s.cue == Cue.MonsterDefense) return;
            try
            {
                Directory.CreateDirectory(SaveFolder);
                string tmp = SavePath + ".pending";
                File.WriteAllText(tmp, JsonUtility.ToJson(s));
                if (File.Exists(SavePath)) File.Replace(tmp, SavePath, null); else File.Move(tmp, SavePath);
            }
            catch (Exception e) { Debug.LogWarning("BLACK GATE: save failed: " + e.Message); }
        }

        void OnApplicationPause(bool p)
        {
            if (headset)
            {
                if (p) survey?.SuspendTracking();
                else survey?.OnSessionResume();
            }
            else if (p) Save();
        }
        void OnApplicationQuit() { Save(); }

        void OnDestroy()
        {
            if (markerTexture) Destroy(markerTexture);
            ReleaseCourtOverlay();
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            pairingPad?.Dispose(); link?.Dispose(); survey?.Dispose(); stage?.Dispose(); ui?.Dispose(); glassPane?.Dispose(); sound?.Dispose(); rogueSound = null;
            if (rehearsalKeyboard != null && rehearsalKeyboard.added) InputSystem.RemoveDevice(rehearsalKeyboard);
            if (monitorPicture) monitorPicture.Release();
            if (feedCam) feedCam.targetTexture = null;
            foreach (var t in feeds) DisposeFeed(t);
            foreach (var t in mosaics) DisposeFeed(t);
            DisposeFeed(entryFeed);
            Shader.SetGlobalFloat("_GateSide", 0);
        }

        void SimCentre() { simYaw = simPitch = 0; sim.forward = Vector3.forward; sim.eye = sim.seat; }

        void ResetExplore()
        {
            walk = Layout.ExploreStart; walk.y = Realm.FloorY + EyeHeight;
            yaw = pitch = 0; gaze.Reset();
        }

        // ------------------------------------------------------------------ frame
        void Update()
        {
            if (startingGame) return;
            float dt = motionStep > 0 ? motionStep : Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            frameMs = Mathf.Lerp(frameMs, Time.unscaledDeltaTime * 1000f, 0.08f);
            if (headset) { UpdateHeadset(dt); return; }

            bool typing = ui.TextFocused;
            if (devMode && Press(Key.F1)) devOpen = !devOpen;
            bool scanning = UpdateMonitorMarker();
            if (!scanning && Press(Key.Escape)) { if (devOpen) devOpen = false; else paused = !paused; }
            if (!typing && !CasualStage && !RelayOffline && Press(Key.Tab)) chatOpen = !chatOpen;
            ReadHead(dt, typing);

            if (!paused && !CasualStage && !RelayOffline) TickRelay(dt);
            if (!Frozen)
            {
                if (ghostAutoStart || (!typing && !devOpen && Press(Key.G)))
                {
                    if (rogueLaunch) OpenRogueRun(); else if (huntLaunch) OpenGhostHunt(); else OpenGhostPortal();
                }
                if (!rogueLaunch && !typing && !devOpen && Press(Key.B)) OpenDefense();
                s.time += dt;
                s.crackAge += dt;
                if (CueRunning) s.cueTime += dt;
                for (int i = 0; i < Subject.Count; i++) s.cells[i].poseTime += dt;
                TickTransition(dt);
                if (s.page == Page.Cell && CurrentView == View.Explore && !typing && !devOpen && !roomView && !CueRunning && transition <= 0) Explore(dt);
                TickFlow(dt, !typing && !devOpen && Press(Key.E));
            }

            if (Frozen && s.cue == Cue.RogueRun) ResetRogueInput();
            if (Frozen && s.cue == Cue.GhostHunt) resetHuntInput = true;
            TickFeeds();
            PlaceCameras(dt);
            wire = Snapshot();
            link?.Tick(null, wire);
            stage.preview?.Show(roomView, monitorPicture);
            stage.Apply(wire, Frozen ? 0 : dt);
            CompositeCourtCapture();
            sound?.Tick(wire, s, dt, volume, !live);
            if(!Frozen && volume>0)rogueSound?.Tick(wire);
            TickGrade(dt);
            ui.Refresh(dt);
            glassPane.Apply(wire, ui.Opacity, intensity, flash);
            if (Time.unscaledTime > saveAt) { saveAt = Time.unscaledTime + 2f; Save(); }
        }

        void ReadHead(float dt, bool typing)
        {
            if (!live && !paused && !typing)
            {
                simYaw += ((Hold(Key.RightArrow) ? 1 : 0) - (Hold(Key.LeftArrow) ? 1 : 0)) * 110f * dt;
                simPitch = Mathf.Clamp(simPitch + ((Hold(Key.DownArrow) ? 1 : 0) - (Hold(Key.UpArrow) ? 1 : 0)) * 90f * dt, -89, 89);
                float lean = (Hold(Key.Period) ? 1 : 0) - (Hold(Key.Comma) ? 1 : 0);
                if (CurrentView == View.Window && (!roomView || s.cue == Cue.GhostHunt || s.cue == Cue.RogueRun)) lean += (Hold(Key.D) ? 1 : 0) - (Hold(Key.A) ? 1 : 0);
                sim.eye.x = Mathf.Clamp(sim.eye.x + lean * ((s.cue == Cue.GhostHunt || s.cue == Cue.RogueRun) ? .56f : .24f) * dt, sim.seat.x - 0.22f, sim.seat.x + 0.22f);
                if (Press(Key.Home)) { sim.eye = sim.seat; simYaw = 0; simPitch = rogueLaunch ? Quaternion.LookRotation(-sim.eye).eulerAngles.x : 0; }
                if (Press(Key.V)) ToggleRoomView();
                sim.forward = Quaternion.Euler(simPitch, simYaw, 0) * Vector3.forward;
                // the simulated controller rests by the keyboard and points wherever the mouse points
                sim.hand = s.cue == Cue.RogueRun
                    ? sim.eye + Quaternion.Euler(simPitch,simYaw,0) * (Rogue?.phase==RoguePhase.Draft
                        ? new Vector3(.105f,-.063f,.34f) : new Vector3(.132f,-.108f,.365f))
                    : sim.seat + new Vector3(.24f, -.21f, .16f);
                var mouse = Mouse.current;
                Camera shown = roomView ? roomCam : pcCam;
                if (simAimSet) sim.handForward = (simAim - sim.hand).normalized;
                else if (mouse != null && shown)
                {
                    Vector2 m = mouse.position.ReadValue();
                    if (m.x >= 0 && m.y >= 0 && m.x <= Screen.width && m.y <= Screen.height)
                    {
                        Ray ray = shown.ScreenPointToRay(m);
                        Vector3 target = gate.frame.InverseTransformPoint(ray.origin + ray.direction * 3.2f);
                        sim.handForward = (target - sim.hand).normalized;
                    }
                }
                sim.handValid = true;
                sim.palm = sim.hand; sim.palmForward = sim.handForward; sim.palmValid = true;
            }
            bool linked = link != null && link.Fresh;
            if (!linked) simChosen = false;
            if (linked && !live && !simChosen && !rehearsal && !ghostPreview) { live = true; hasEye = false; Log("QUEST LINKED  //  " + link.PeerAddress); Debug.Log("BLACK GATE: headset linked from " + link.PeerAddress + ", switching to live tracking"); }
            if (live) roomView = false;
            if (!live) head = sim;
            else if (Tracked) head = link.head;
            if (Tracked)
            {
                gate.size = head.size;
                float k = 1 - Mathf.Exp(-dt * 20f);
                smoothEye = hasEye ? Vector3.Lerp(smoothEye, head.eye, k) : head.eye;
                smoothForward = hasEye ? Vector3.Slerp(smoothForward, head.forward, k) : head.forward;
                hasEye = true;
            }
        }

        void Explore(float dt)
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 look = mouse.delta.ReadValue() * 0.13f;
                yaw += look.x; pitch = Mathf.Clamp(pitch - look.y, -65, 65);
            }
            var dir = new Vector3((Hold(Key.D) ? 1 : 0) - (Hold(Key.A) ? 1 : 0), 0, (Hold(Key.W) ? 1 : 0) - (Hold(Key.S) ? 1 : 0));
            walk += Quaternion.Euler(0, yaw, 0) * dir.normalized * dt * (Hold(Key.LeftShift) ? 2.3f : 1.45f);
            walk.x = Mathf.Clamp(walk.x, -Layout.HalfWidth + 0.45f, Layout.HalfWidth - 0.45f);
            walk.z = Mathf.Clamp(walk.z, 0.2f, Layout.Depth - 0.9f);
            // keep out of the plinth and whatever stands on the floor in the middle of the cell
            Vector3 centre = s.active == 0 ? Layout.Plinth : Layout.Plate + new Vector3(0, 0, 50);
            Vector2 away = new Vector2(walk.x - centre.x, walk.z - centre.z);
            if (away.magnitude < 1.15f) { away = away.sqrMagnitude < 1e-4f ? Vector2.down : away.normalized; walk.x = centre.x + away.x * 1.15f; walk.z = centre.z + away.y * 1.15f; }
            walk.y = Realm.FloorY + EyeHeight + Mathf.Sin(Time.time * 7.5f) * 0.012f * dir.sqrMagnitude;
        }

        void PlaceCameras(float dt)
        {
            View view = CurrentView;
            bool window = view == View.Window;
            windowBlend = Mathf.MoveTowards(windowBlend, window ? 1 : 0, dt * 2.2f);
            pcCam.cullingMask = (view == View.Site ? 0 : 1 << Realm.ScreenLayer) | (1 << GlassComposite.Layer);
            pcCam.ResetProjectionMatrix();
            if (window)
            {
                gate.Project(pcCam, smoothEye);
            }
            else
            {
                pcCam.fieldOfView = 58f;
                pcCam.transform.SetPositionAndRotation(gate.frame.TransformPoint(walk), gate.frame.rotation * Quaternion.Euler(pitch, yaw, 0));
                // the picture is centred in the part of the screen the site leaves free
                var p = pcCam.projectionMatrix;
                Vector2 centre = ui != null ? ui.ViewportCentre : Vector2.zero;
                p[0, 2] = -centre.x; p[1, 2] = -centre.y;
                pcCam.projectionMatrix = p;
            }

            if (roomView)
            {
                int w = Mathf.Max(640, Screen.width), h = Mathf.Max(360, Screen.height);
                if (!monitorPicture || monitorPicture.width != w || monitorPicture.height != h)
                {
                    if (monitorPicture) monitorPicture.Release();
                    monitorPicture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Monitor picture", antiAliasing = 1 };
                    monitorPicture.Create();
                }
                pcCam.targetTexture = monitorPicture;
                roomCam.enabled = true;
                roomCam.ResetProjectionMatrix();
                roomCam.transform.SetPositionAndRotation(gate.frame.TransformPoint(head.eye), gate.frame.rotation * Quaternion.LookRotation(head.forward));
            }
            else
            {
                pcCam.targetTexture = null;
                if (roomCam) roomCam.enabled = false;
            }
        }

        /// <summary>The picture a node card shows: the cell exactly as it will open, rendered when its state changes.</summary>
        public Texture Preview(int cell, bool sharp) => sharp ? feeds[cell] : mosaics[cell];
        public RenderTexture EntryPreview(int cell) => entryCell == cell ? entryFeed : null;

        static void DisposeFeed(RenderTexture t)
        {
            if (!t) return;
            t.Release();
            Destroy(t);
        }

        static RenderTexture FeedTarget(string label, int w, int h)
        {
            return new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = label, filterMode = FilterMode.Bilinear };
        }

        void TickFeeds()
        {
            if (CasualStage) return;
            if (s.page != feedPage)
            {
                // anything may have happened inside a cell: redraw all three when the index comes back
                if (s.page == Page.Network || s.page == Page.Cipher) for (int i = 0; i < Subject.Count; i++) feedStale[i] = true;
                feedPage = s.page;
                entryCell = -1;
            }
            if (s.page != Page.Network && s.page != Page.Cipher || roomView) return;
            int w = Mathf.Max(640, Screen.width * 3 / 4), h = Mathf.Max(360, Screen.height * 3 / 4);
            if (transition > 0)
            {
                if (LockTrial && !transitionBack && transitionTarget < Subject.Count && transitionTarget >= 0 &&
                    (entryCell != transitionTarget || !entryFeed || entryFeed.width != w || entryFeed.height != h))
                {
                    if (!entryFeed || entryFeed.width != w || entryFeed.height != h)
                    {
                        DisposeFeed(entryFeed);
                        entryFeed = FeedTarget("First view inside the channel", w, h);
                    }
                    RenderFeed(transitionTarget, entryFeed, false);
                    entryCell = transitionTarget;
                }
                return;
            }
            for (int i = 0; i < Subject.Count; i++)
            {
                if (LockTrial && s.page == Page.Cipher && i != story.lockOrder[0]) continue;
                if (feeds[i] && (feeds[i].width != w || feeds[i].height != h))
                {
                    DisposeFeed(feeds[i]); feeds[i] = null; feedStale[i] = true;
                }
                if (!feedStale[i] || !Unlocked(i) && feeds[i]) continue;
                if (!feeds[i])
                {
                    feeds[i] = FeedTarget("Feed " + i, w, h);
                    if (!LockTrial && !mosaics[i])
                        mosaics[i] = new RenderTexture(40, 22, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Mosaic " + i, filterMode = FilterMode.Point };
                }
                RenderFeed(i, feeds[i], LockTrial);
                if (!LockTrial) Graphics.Blit(feeds[i], mosaics[i]);
                feedStale[i] = false;
                return;                                   // one feed per frame
            }
        }

        // Recordings use cameras inside the actual levels. The first frame of an opened link uses the player's
        // calibrated perspective and the authoritative entity position. Neither render changes session state.
        void RenderFeed(int i, RenderTexture target, bool recording)
        {
            var frame = Snapshot();
            bool window = i == Subject.Watcher || i == Subject.Imitator || i == Subject.Unlit;
            frame.cell = i; frame.view = (int)(window ? View.Window : View.Explore); frame.cue = (int)Cue.None; frame.cueEntity = -1;
            frame.torch = i == Subject.Unlit; frame.hand = sim.seat + new Vector3(0.24f, -0.21f, 0.16f);
            frame.handForward = (UnlitActor.Focus(frame) - frame.hand).normalized; frame.handValid = true; frame.dark = 0;
            if (recording && !s.cells[i].visited) frame.entities[i].place = (int)Place.Gone;
            stage.Apply(frame, 0);
            feedCam.targetTexture = target;
            feedCam.ResetProjectionMatrix(); feedCam.aspect = target.width / (float)target.height;
            if (recording)
            {
                Vector3 from = new Vector3(i % 2 == 0 ? -1.65f : 1.55f, 0.76f, 0.10f);
                Vector3 look = i == Subject.Watcher ? Layout.Chair + Vector3.up * 0.78f : new Vector3(0, -0.30f, 3.8f);
                feedCam.fieldOfView = i == Subject.Watcher ? 55f : 60f;
                feedCam.transform.SetPositionAndRotation(gate.frame.TransformPoint(from),
                    gate.frame.rotation * Quaternion.LookRotation(look - from));
            }
            else if (window) gate.Project(feedCam, LockTrial ? head.eye : head.seat);
            else
            {
                feedCam.fieldOfView = 58f;
                Vector3 start = Layout.ExploreStart; start.y = Realm.FloorY + EyeHeight;
                feedCam.transform.SetPositionAndRotation(gate.frame.TransformPoint(start), gate.frame.rotation);
                var p = feedCam.projectionMatrix; Vector2 centre = ui.ViewportCentre;
                p[0, 2] = -centre.x; p[1, 2] = -centre.y; feedCam.projectionMatrix = p;
            }
            feedCam.Render();
            feedCam.targetTexture = null;
        }

        void TickGrade(float dt)
        {
            grade.enabled = !CasualStage;
            if (!grade.enabled) return;
            var profile = grade.profile;
            float dread = 0;
            if (s.cue == Cue.Exit) dread = Mathf.Clamp01(s.cueTime / 2f);
            else if (s.cue != Cue.None) dread = 0.6f;
            else if (Active && C.threat == Threat.Active) dread = 0.35f;
            if (profile.TryGet(out ChromaticAberration ca)) ca.intensity.value = Mathf.Lerp(0.008f, 0.4f, dread * intensity);
            if (profile.TryGet(out FilmGrain grain)) grain.intensity.value = Mathf.Lerp(0.15f, 0.38f, dread * intensity);
            if (profile.TryGet(out Vignette v)) v.intensity.value = Mathf.Lerp(0.27f, 0.46f, dread);
            if (profile.TryGet(out LensDistortion lens))
            {
                float hit = !LockTrial && s.cue == Cue.Exit ? Mathf.Exp(-Mathf.Abs(s.cueTime - WatcherActor.Slam) * 9f) : 0;
                lens.intensity.value = -hit * 0.4f * intensity;
            }
        }

        GateWire Snapshot()
        {
            var w = new GateWire
            {
                scanLevel = drawnMarker, scanDismissed = markerDismissed,
                scanWidthM = monitorMetres.x, scanHeightM = monitorMetres.y,
                scanAspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 0,
                version = s.version, paused = Frozen, time = s.time, cell = s.page == Page.Reverse ? Mathf.Min(s.reverseIndex, Subject.Count - 1) : s.active,
                rogueSurvey = rogueLaunch || s.cue == Cue.RogueRun,
                draftFocus = s.cue == Cue.RogueRun ? RogueAimedCard : -1,
                simulatedPalm = !live && roomView && s.cue == Cue.RogueRun,
                palm = head.palm, palmForward = head.palmForward, palmValid = head.palmValid,
                hand = head.hand, handForward = head.handForward, handValid = head.handValid, torch = TorchLit, dark = RoomDark, lead = Active && s.active == Subject.Imitator ? C.puzzleState * 0.12f : 0, view = (int)CurrentView,
                cue = (int)s.cue, cueEntity = s.cueEntity, cueTime = s.cueTime, crack = s.crack, crackPoint = s.crackPoint, crackAge = s.crackAge, blood = s.blood,
                lockTrial = LockTrial, glyph = LockTrial && s.active == Subject.Gargoyle ? LockSymbol : Active ? C.puzzleState : 0, observed = gaze.seen, lean = head.eye.x - head.seat.x,
                eye = hasEye ? smoothEye : head.eye, forward = hasEye ? smoothForward : head.forward,
                desk = head.desk, seat = head.seat, behind = head.behind, watch = head.watch, ceiling = head.ceiling, landing = head.landing, size = head.size,
                intensity = intensity, volume = volume, flash = flash, camPosition = walk, camRotation = Quaternion.Euler(pitch, yaw, 0),
            };
            for (int i = 0; i < Subject.Count; i++)
                w.entities[i] = new EntityWire { place = (int)s.cells[i].entityLocation, pose = s.cells[i].pose, poseTime = s.cells[i].poseTime, threat = (int)s.cells[i].threat };
            if (CasualStage)
            {
                w.casual = true;
                w.portalVisitor = portalVisitor;
                w.paused |= s.cue == Cue.GhostPortal && visitorLookingForPlayer;
                if (s.cue == Cue.MonsterDefense) w.swarm = swarmPicture;
                if (s.cue == Cue.RogueRun) w.rogueRuns = roguePayload;
                if (s.cue == Cue.GhostHunt) w.huntRounds = huntPayload;
                w.cell = -1;
                w.blood = w.crack = w.dark = 0;
                w.torch = false;
                for (int i = 0; i < w.entities.Length; i++)
                    w.entities[i].place = (int)Place.Gone;
            }
            return w;
        }

        // ------------------------------------------------------------------ what the site may ask of the game
        public Session State => s;
        public Scenario Story => story;
        public string Hint => hint;
        public bool Live => live;
        bool simChosen;
        /// <summary>What the top bar and the pause screen say about the headset.</summary>
        public string LinkLabel => !live ? story.T("mode.sim") : link != null && link.Fresh ? "QUEST LINKED" : "WAITING FOR QUEST";
        public string LinkDetail => link == null ? "Quest connection unavailable" : link.TransportStatus;
        public bool Paused { get => paused; set => paused = value; }
        public bool DevMode => devMode;
        public bool DevOpen { get => devOpen; set => devOpen = value; }
        public bool ChatOpen { get => chatOpen; set => chatOpen = value; }
        public bool RoomView => roomView;
        public bool TrackingLost => !paused && !Tracked;
        public bool TheaterNow => s.cue == Cue.Exit || s.cue == Cue.Return || roomView;
        public bool Busy => transition > 0 || CueRunning;
        public float TransitionPhase => transitionLength <= 0 ? 0 : (transitionBack ? transition / transitionLength : 1 - transition / transitionLength);
        public bool Transitioning => transition > 0;
        public bool TransitionBack => transitionBack;
        public float Intensity { get => intensity; set { intensity = value; PlayerPrefs.SetFloat("gate.intensity", value); } }
        public float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                if(!headset && rogueLaunch && !rehearsal)PlayerPrefs.SetFloat("kiroween.sfx",volume);
                AudioListener.pause = volume <= 0;
                if (volume > 0 && sound == null) { sound = new Sound(gate.frame, headset); if (rogueSound == null) rogueSound = new RogueSound(sound); }
            }
        }
        public float Flash { get => flash; set { flash = value; PlayerPrefs.SetFloat("gate.flash", value); } }
        public bool Observed => gaze.seen;
        public float Lean => head.eye.x - head.seat.x;
        public string DebugLine => string.Format("{0:F1} ms   {1}   tracked {2}   observed {3}   v{4}   cue {5} {6:F1}s   page {7}   link {8}",
            frameMs, live ? "QUEST" : "SIM", Tracked, gaze.seen, s.version, s.cue, s.cueTime, s.page, link != null && link.Fresh ? "fresh" : "none");

        public void ToggleLive()
        {
            if (ghostDemo && !ghostPreview) return;
            live = !live; roomView = false; hasEye = false;
            simChosen = !live;                                   // chosen by hand: stay on the simulator even with a headset present
            PlayerPrefs.SetInt("gate.live", live ? 1 : 0);
        }

        public void ToggleRoomView() { if (roomCam && !live) roomView = !roomView; }
    }
}
