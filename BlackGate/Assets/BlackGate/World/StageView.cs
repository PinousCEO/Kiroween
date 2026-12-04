using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// Draws one <see cref="GateWire"/> snapshot. The PC owns the inside of the screen (and, for play without a
    /// headset, a preview of the room); the headset owns the room. Nothing here keeps game state, which is why a
    /// reconnecting headset can simply start drawing the newest snapshot.
    /// </summary>
    public sealed class StageView
    {
        public readonly GateBoundary gate;
        public readonly Kit kit;
        public Cells cells { get; private set; }
        public readonly RoomPreview preview;
        public GlassFx glass { get; private set; }
        public RoomFx fx { get; private set; }
        readonly ImitatorActor[] imitator = new ImitatorActor[2];
        readonly UnlitActor[] unlit = new UnlitActor[2];
        float[] roomLightBase;
        readonly GargoyleActor[] gargoyle = new GargoyleActor[2];
        readonly WatcherActor[] watcher = new WatcherActor[2];
        readonly CrawlerActor[] crawler = new CrawlerActor[2];
        Light[] roomLights;
        readonly bool headset;
        readonly Transform archive;
        bool archiveBuilt;
        GhostPortal portal;
        GhostHouseVisitors visitors;
        GhostHouseMouth houseMouth;
        SwarmStage swarm;
        RogueStage rogue;
        RogueDraft draft;
        RogueOpeningPanel openingPanel;
        public bool DrawingCourtCapture => openingPanel!=null && openingPanel.Visible;
        public bool RogueTitlePlaqueVisible => openingPanel!=null && openingPanel.PlaqueVisible;
        int firstOpeningFrame=-1;
        public bool RogueArenaReady => rogue!=null && (draft!=null || !headset && preview==null);
        public static bool SteadyLight;      // look-development renders: no flicker, no blackout

        /// <param name="headset">true on the Quest: only the room half exists and the real room is the backdrop.</param>
        public StageView(GateBoundary gate, GateCatalog catalog, bool headset, bool roomPreview = false, bool casualLaunch = false)
        {
            this.gate = gate; this.headset = headset;
            kit = new Kit(catalog);
            var frame = gate.frame;
            archive = Kit.Node(frame, "Containment archive", Vector3.zero, Realm.ScreenLayer);
            if (roomPreview && !headset) preview = new RoomPreview(kit, frame, casualLaunch);
            if (!casualLaunch) BuildArchive();
        }

        void BuildArchive()
        {
            archiveBuilt = true;
            if (!headset)
            {
                cells = new Cells(kit, archive);
                gargoyle[0] = new GargoyleActor(kit, archive, false);
                watcher[0] = new WatcherActor(kit, archive, false);
                crawler[0] = new CrawlerActor(kit, archive, false);
                imitator[0] = new ImitatorActor(kit, archive, false);
                unlit[0] = new UnlitActor(kit, archive, false);
                if (preview == null) return;
            }
            gargoyle[1] = new GargoyleActor(kit, archive, true);
            watcher[1] = new WatcherActor(kit, archive, true);
            crawler[1] = new CrawlerActor(kit, archive, true);
            imitator[1] = new ImitatorActor(kit, archive, true);
            unlit[1] = new UnlitActor(kit, archive, true);
            fx = new RoomFx(kit, archive, headset);
            glass = new GlassFx(kit, archive, headset);
            if (headset)
            {
                // stand-ins for the light of a real room: soft from above, and the glow of the monitor itself
                var sky = kit.Lamp(archive, "Room fill", new Vector3(0, 1.2f, -1), LightType.Directional, new Color(0.95f, 0.93f, 0.88f), 0.9f, 10, Realm.RoomLight, false);
                sky.transform.localRotation = Quaternion.Euler(58, 160, 0);
                var screen = kit.Lamp(archive, "Monitor glow", new Vector3(0, 0, -0.12f), LightType.Point, new Color(0.6f, 0.75f, 0.85f), 0.7f, 2.2f, Realm.RoomLight, false);
                roomLights = new[] { sky, screen };
                roomLightBase = new[] { sky.intensity, screen.intensity };
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.33f);
            }
        }

        public void Apply(GateWire wire, float dt)
        {
            bool opening=wire.rogue?.phase==RoguePhase.Opening;
            bool title=wire.rogue?.phase==RoguePhase.Title;
            bool standby=wire.casual && wire.rogueSurvey && wire.cue==(int)Cue.None && wire.rogue==null;
            if (!headset && openingPanel==null && (opening || title || standby))
                openingPanel=new RogueOpeningPanel(kit,gate.frame);
            openingPanel?.Apply(wire,opening,standby);
            if(houseMouth==null && (opening || title) && wire.rogue.titleStarted)
                houseMouth=new GhostHouseMouth(kit,gate.frame,!headset,headset || preview!=null);
            houseMouth?.Apply(wire,DrawingCourtCapture);
            if (opening && firstOpeningFrame<0) firstOpeningFrame=Time.frameCount;
            else if (!opening) firstOpeningFrame=-1;
            bool warm=!opening || Time.frameCount!=firstOpeningFrame;
            if (draft == null && (headset || preview != null) && warm && (opening || title || wire.rogue?.phase == RoguePhase.Draft))
                draft = new RogueDraft(kit,gate.frame);
            draft?.Apply(wire);
            if (wire.rogue != null && rogue == null && warm) rogue = new RogueStage(kit,gate.frame,!headset,headset || preview != null);
            rogue?.Apply(wire);
            if(visitors==null && wire.rogue!=null && wire.rogue.titleStarted
                && ((headset || preview!=null) && title || opening))
                visitors=new GhostHouseVisitors(kit,gate.frame,!headset,headset || preview!=null);
            visitors?.Apply(wire,dt);
            if (wire.rogue == null && (wire.Is(Cue.GhostPortal) || wire.Is(Cue.GhostHunt)) && portal == null)
                portal = new GhostPortal(kit, gate.frame, !headset, headset || preview != null);
            portal?.Apply(wire);
            if (wire.Is(Cue.MonsterDefense) && swarm == null)
                swarm = new SwarmStage(kit, gate.frame, !headset, headset || preview != null);
            swarm?.Apply(wire, dt);
            bool casual = wire.casual || wire.rogue != null || wire.Is(Cue.GhostPortal) || wire.Is(Cue.MonsterDefense);
            if (archive.gameObject.activeSelf == casual) archive.gameObject.SetActive(!casual);
            preview?.Apply(wire, casual);
            if (casual) return;
            if (!archiveBuilt) BuildArchive();
            var f = new StageFrame { wire = wire, gate = gate.frame, dt = dt, room = false };
            float panic = wire.cue != (int)Cue.None ? 1f : 0f;
            if (!headset)
            {
                int cell = wire.view != (int)View.Site && !wire.Is(Cue.MonsterDefense) ? wire.cell : -1;
                cells.Show(cell);
                // the lamp over the Watcher dies at the moment of the slam and comes back in pieces
                float dim = 1;
                if (!wire.lockTrial && wire.Is(Cue.Exit) && wire.cueEntity == 1)
                {
                    float t = wire.cueTime;
                    dim = Figure.ExitLight(t);
                }
                if (SteadyLight) { dim = 1; panic = 0; }
                float collapse = wire.Is(Cue.Collapse) ? Ease.InOut(0.48f, 1.64f, wire.cueTime) : 0;
                cells.root.localPosition = new Vector3(0, -0.78f, 0) * collapse;
                cells.root.localRotation = Quaternion.Euler(0, 0, collapse * -5f);
                dim *= 1 - collapse;
                cells.Tick(cell, wire.time, panic, dim);
                gargoyle[0].Apply(f); watcher[0].Apply(f); crawler[0].Apply(f); imitator[0].Apply(f); unlit[0].Apply(f);
                if (preview == null) return;

            }
            f.room = true;
            gargoyle[1].Apply(f); watcher[1].Apply(f); crawler[1].Apply(f); imitator[1].Apply(f); unlit[1].Apply(f);
            glass.Apply(wire, dt);
            var eyeCamera = Camera.main;
            fx.Apply(wire, gate.frame, eyeCamera ? eyeCamera.transform.position : gate.frame.TransformPoint(wire.eye), dt);
            if (headset)
            {
                // Keep the monitor fill behind the picture during the crawl. A palm can pass
                // straight through a point source placed in front of the screen and turn white.
                roomLights[1].transform.localPosition = wire.lockTrial && wire.cell == Subject.Watcher
                    ? new Vector3(0, wire.size.y * .55f, .30f) : new Vector3(0, 0, -.12f);
                // the stand-in lights go out with the room
                for (int i = 0; i < roomLights.Length; i++) roomLights[i].intensity = roomLightBase[i] * (1 - wire.dark * 0.96f);
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.33f) * (1 - wire.dark * 0.97f);
            }
        }

        public string Describe() => watcher[0].Describe();
        public void Dispose() { houseMouth?.Dispose(); visitors?.Dispose(); openingPanel?.Dispose(); draft?.Dispose(); rogue?.Dispose(); swarm?.Dispose(); portal?.Dispose(); kit.Dispose(); }
    }

    /// <summary>
    /// A stand-in for the player's real room, used when playing or reviewing without a headset: a desk, the monitor
    /// showing the live PC picture, and enough of a room for the subjects to arrive in.
    /// </summary>
    public sealed class RoomPreview
    {
        public readonly Transform root;
        public readonly Material screen;
        readonly Transform monitor, scenery, picture;
        readonly Light glow, hall, fill;
        const int L = Realm.RoomLayer; const uint R = Realm.RoomLight;

        public RoomPreview(Kit kit, Transform parent, bool screenOnly)
        {
            root = Kit.Node(parent, "Room preview", Vector3.zero, L);
            var sim = HeadSample.Simulated();
            screen = kit.Own(new Material(kit.Shader("BlackGate/Screen")));
            picture = kit.Panel(root, "PC output at measured screen", new Vector3(0,0,-.0012f), Quaternion.identity, Vector2.one, screen, L, R);
            picture.localScale = new Vector3(sim.size.x, sim.size.y, 1);
            root.gameObject.SetActive(false);
            if (screenOnly) return;
            scenery = Kit.Node(root, "Archive preview scenery", Vector3.zero, L);
            float floor = sim.FloorY, ceil = sim.ceiling.y + 0.06f;
            var wall = kit.Mat("concrete_wall"); var concrete = kit.Mat("concrete");
            kit.Box(scenery, "Floor", new Vector3(0, floor - 0.1f, -1.4f), new Vector3(5.2f, 0.2f, 5.2f), kit.Mat("tiles_floor"), L, R);
            kit.Box(scenery, "Ceiling", new Vector3(0, ceil + 0.1f, -1.4f), new Vector3(5.2f, 0.2f, 5.2f), concrete, L, R);
            kit.Box(scenery, "Wall behind desk", new Vector3(0, (floor + ceil) * 0.5f, 0.72f), new Vector3(5.2f, ceil - floor, 0.2f), wall, L, R);
            kit.Box(scenery, "Wall left", new Vector3(-2.5f, (floor + ceil) * 0.5f, -1.4f), new Vector3(0.2f, ceil - floor, 5.2f), wall, L, R);
            kit.Box(scenery, "Wall right", new Vector3(2.5f, (floor + ceil) * 0.5f, -1.4f), new Vector3(0.2f, ceil - floor, 5.2f), wall, L, R);
            kit.Box(scenery, "Wall rear", new Vector3(0, (floor + ceil) * 0.5f, -3.9f), new Vector3(5.2f, ceil - floor, 0.2f), wall, L, R);
            kit.Prop(scenery, "metal_office_desk", null, new Vector3(0, floor, -0.2f), Quaternion.identity, L, R, 1.87f);
            // the monitor: the lit rectangle is exactly the calibrated boundary
            monitor = Kit.Node(scenery, "Monitor", Vector3.zero, L);
            var bezel = kit.Mat("bezel");
            kit.Box(monitor, "Case", new Vector3(0, 0, 0.022f), new Vector3(sim.size.x + 0.024f, sim.size.y + 0.024f, 0.04f), bezel, L, R);
            kit.Box(monitor, "Neck", new Vector3(0, -sim.size.y * 0.5f - 0.03f, 0.06f), new Vector3(0.06f, 0.12f, 0.03f), bezel, L, R);
            kit.Box(monitor, "Foot", new Vector3(0, sim.desk.y + 0.008f, 0.05f), new Vector3(0.26f, 0.016f, 0.2f), bezel, L, R);
            kit.Box(scenery, "Keyboard", new Vector3(0, sim.desk.y + 0.012f, -0.36f), new Vector3(0.44f, 0.022f, 0.14f), bezel, L, R);
            kit.Box(scenery, "Mouse", new Vector3(0.36f, sim.desk.y + 0.016f, -0.34f), new Vector3(0.062f, 0.03f, 0.105f), bezel, L, R);
            kit.Prop(scenery, "metal_stool_03", null, new Vector3(1.7f, floor, -2.6f), Quaternion.Euler(0, 200, 0), L, R, 1.02f);
            kit.Prop(scenery, "worn_metal_rack", null, new Vector3(-2.05f, floor, -2.4f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
            glow = kit.Lamp(scenery, "Monitor glow", new Vector3(0, 0.02f, -0.06f), LightType.Spot, new Color(0.62f, 0.8f, 0.9f), 4.5f, 6f, R, true, 150, 60);
            glow.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            hall = kit.Lamp(scenery, "Light from the hallway", new Vector3(1.9f, 0.9f, -3.2f), LightType.Spot, new Color(1f, 0.72f, 0.5f), 34f, 8f, R, true, 70, 30);
            hall.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.75f, -0.35f, 0.6f));
            fill = kit.Lamp(scenery, "Night fill", new Vector3(-1.2f, 1.1f, -1.2f), LightType.Point, new Color(0.4f, 0.48f, 0.6f), 7f, 8f, R, false);
            root.gameObject.SetActive(false);
        }

        public void Show(bool on, Texture picture)
        {
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
            if (on) screen.SetTexture("_MainTex", picture);
        }

        public void Apply(GateWire w, bool casual)
        {
            if (!root.gameObject.activeSelf) return;
            picture.localScale = new Vector3(w.size.x, w.size.y, 1);
            if (!scenery) return;
            if (scenery.gameObject.activeSelf == casual) scenery.gameObject.SetActive(!casual);
            if (casual) return;
            float lightLeft = 1 - w.dark * 0.97f;
            float spill = w.Is(Cue.Exit) ? Ease.InOut(3.25f, 3.8f, w.cueTime) * (1 - Ease.InOut(6.1f, 7.5f, w.cueTime)) : 0;
            hall.intensity = 34f * lightLeft; fill.intensity = (7f + 6f * spill) * lightLeft;
            glow.intensity = (0.4f + 0.6f * lightLeft) * 4.5f * (0.85f + 0.15f * Mathf.PerlinNoise(w.time * 6f, 0.3f)) * (w.Is(Cue.Exit) && w.cueTime > WatcherActor.Slam - 0.1f && w.cueTime < WatcherActor.Slam + 0.4f ? 0.1f : 1f);
        }
    }
}
