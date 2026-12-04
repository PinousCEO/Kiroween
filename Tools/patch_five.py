"""Five cells: generalise every place that assumed three, add the two new rooms, rules and room effects."""
import json

G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


# ------------------------------------------------------------------ Actors.cs: the Watcher moved to Figures.cs
p = G + 'World/Actors.cs'
s = open(p, encoding='utf-8').read()
a = s.index('    // =====================================================================================  THE WATCHER')
b = s.index('    // =====================================================================================  THE CRAWLER')
s = s[:a] + s[b:]
open(p, 'w', encoding='utf-8').write(s)

patch(G + 'World/Figures.cs', [
    ('                if (arriving) k = Figure.Blend(new List<Figure.Key> { k, Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 1.35f), Vector3.back, 0.05f) }.ConvertAll(x => x), 0);',
     '''                if (arriving)
                {
                    // it gets up, a moment before you would have
                    var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 1.3f), Vector3.back, 0.05f); up.t = 1.1f;
                    k = Figure.Blend(new List<Figure.Key> { k, up }, w.cueTime);
                }'''),
])

# ------------------------------------------------------------------ Session
patch(G + 'Core/Session.cs', [
    ('        public CellRecord[] cells = { new CellRecord(), new CellRecord(), new CellRecord() };',
     '        public CellRecord[] cells = { new CellRecord(), new CellRecord(), new CellRecord(), new CellRecord(), new CellRecord() };'),
    ('        public const int Format = 3;', '        public const int Format = 4;'),
    ('        public bool Unlocked(int cell) => cell == 0 || (cell > 0 && cell < 3 && cells[cell - 1].Verified);\n        public bool AllVerified => cells[0].Verified && cells[1].Verified && cells[2].Verified;',
     '        public bool Unlocked(int cell) => cell == 0 || (cell > 0 && cell < Subject.Count && cells[cell - 1].Verified);\n        public bool AllVerified { get { foreach (var c in cells) if (!c.Verified) return false; return true; } }\n        public bool AllInRoom { get { foreach (var c in cells) if (c.entityLocation != Place.Room) return false; return true; } }'),
])

# ------------------------------------------------------------------ Cells: five rooms
patch(G + 'World/Cells.cs', [
    ('        public readonly Transform[] rooms = new Transform[3];\n        public readonly List<Flicker>[] lamps = { new List<Flicker>(), new List<Flicker>(), new List<Flicker>() };\n        public readonly ReflectionProbe[] probes = new ReflectionProbe[3];',
     '        public readonly Transform[] rooms = new Transform[Subject.Count];\n        public readonly List<Flicker>[] lamps = { new List<Flicker>(), new List<Flicker>(), new List<Flicker>(), new List<Flicker>(), new List<Flicker>() };\n        public readonly ReflectionProbe[] probes = new ReflectionProbe[Subject.Count];'),
    ('            Void(rooms[2] = Kit.Node(root, "HASH_FRAGMENT service void", Vector3.zero, L));\n            for (int i = 0; i < 3; i++)',
     '            Void(rooms[2] = Kit.Node(root, "HASH_FRAGMENT service void", Vector3.zero, L));\n            Mirror(rooms[3] = Kit.Node(root, "MIRROR_1F mirror ward", Vector3.zero, L));\n            Store(rooms[4] = Kit.Node(root, "VOID_C4 dark store", Vector3.zero, L));\n            for (int i = 0; i < Subject.Count; i++)'),
    ('            for (int i = 0; i < 3; i++)\n            {\n                bool on = i == cell;', '            for (int i = 0; i < Subject.Count; i++)\n            {\n                bool on = i == cell;'),
    ('        void Shell(Transform room, Material wall, Material floor, Material ceiling, Material trim)\n        {',
     '        void Shell(Transform room, Material wall, Material floor, Material ceiling, Material trim, float fill = 1f)\n        {'),
    ('new Color(0.5f, 0.6f, 0.66f), 1.7f, 9f, R, false);', 'new Color(0.5f, 0.6f, 0.66f), 1.7f * fill, 9f, R, false);'),
    ('new Color(0.56f, 0.72f, 0.78f), 3.4f, 3.4f, R, false, 125, 50);', 'new Color(0.56f, 0.72f, 0.78f), 3.4f * fill, 3.4f, R, false, 125, 50);'),
    ('        static Mesh Cone()\n', '        public static Mesh Cone()\n'),
    ('        // ------------------------------------------------------------------ cell 3\n',
     '''        // ------------------------------------------------------------------ cell 4: the mirror ward
        void Mirror(Transform room)
        {
            Shell(room, kit.Mat("concrete_wall"), kit.Mat("tiles_floor"), kit.Mat("concrete"), kit.Mat("rust_paint"));
            kit.Prop(room, "metal_stool_03", null, ImitatorActor.Stool + new Vector3(0, 0, 0.12f), Quaternion.Euler(0, 180, 0), L, R, 0.86f);
            // one warm lamp directly over the figure, and a frame of empty mirror bays along the back wall
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0, C - 0.02f, 1.75f), Quaternion.identity, L, R, 1.36f, true);
            Vector3 bulb = new Vector3(0, C - 1.33f, 1.75f);
            var glass = Bulb(room, bulb + Vector3.up * 0.03f, new Vector3(0.085f, 0.03f, 0.085f), "lamp_warm");
            Beam(room, 3, bulb, new Color(1f, 0.82f, 0.62f), 20f, 104f, C - 1.33f - F, 1, glass, 0.8f);
            var frame = kit.Mat("rust");
            for (int i = -2; i <= 2; i++)
            {
                kit.Box(room, "Mirror bay", new Vector3(i * 0.86f, F + 1.25f, D - 0.04f), new Vector3(0.74f, 2.2f, 0.03f), kit.Mat("black"), L, R, false);
                kit.Box(room, "Bay frame", new Vector3(i * 0.86f - 0.4f, F + 1.25f, D - 0.06f), new Vector3(0.05f, 2.3f, 0.06f), frame, L, R);
            }
            kit.Box(room, "Bay head", new Vector3(0, F + 2.42f, D - 0.06f), new Vector3(4.4f, 0.06f, 0.06f), frame, L, R);
            kit.Prop(room, "worn_metal_rack", null, new Vector3(-W + 0.42f, F, 3.9f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
            kit.Prop(room, "television_02", null, new Vector3(-W + 0.45f, F + 0.94f, 3.9f), Quaternion.Euler(0, 110, 0), L, R, 0.41f);
            kit.Prop(room, "old_bed_frame", null, new Vector3(W - 0.62f, F, 4.7f), Quaternion.Euler(0, -6, 0), L, R, 2.0f);
            kit.Prop(room, "security_camera_01", null, new Vector3(W - 0.3f, C - 0.42f, 0.8f), Quaternion.Euler(14, 210, 0), L, R, 0.55f);
            PipeRun(room, -W + 0.36f, C - 0.62f, 0.2f, D);
            var cold = kit.Lamp(room, "Bay light", new Vector3(1.4f, F + 2.2f, D - 0.6f), LightType.Point, new Color(0.55f, 0.7f, 0.85f), 5f, 5f, R, false);
            lamps[3].Add(new Flicker { light = cold, baseIntensity = 5f, mode = 2, seed = 21 });
        }

        // ------------------------------------------------------------------ cell 5: the dark store
        void Store(Transform room)
        {
            // no working light at all: what you see is what the torch in your own hand reaches
            Shell(room, kit.Mat("concrete_wall"), kit.Mat("floor_concrete"), kit.Mat("concrete"), kit.Mat("rust"), 0.05f);
            for (int i = 0; i < 3; i++)
            {
                kit.Prop(room, "worn_metal_rack", null, new Vector3(-W + 0.45f, F, 1.6f + i * 1.9f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
                kit.Prop(room, "worn_metal_rack", null, new Vector3(W - 0.45f, F, 2.5f + i * 1.7f), Quaternion.Euler(i == 1 ? 9 : 0, -90, 0), L, R, 1.9f);
            }
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0.3f, C - 0.02f, 3.0f), Quaternion.Euler(0, 0, 14), L, R, 1.36f, true);
            kit.Prop(room, "old_bed_frame", null, new Vector3(0.9f, F + 0.2f, 5.6f), Quaternion.Euler(68, 20, 0), L, R, 2.0f);
            kit.Prop(room, "metal_stool_03", null, new Vector3(-0.7f, F + 0.23f, 2.0f), Quaternion.Euler(90, 20, 0), L, R, 1.02f);
            kit.Prop(room, "power_box_01", "box", new Vector3(W - 0.04f, F + 1.3f, 1.3f), Quaternion.Euler(0, 90, 0), L, R, 0.5f);
            for (int i = 0; i < 4; i++)
                kit.Prop(room, "modular_airduct_rectangular_01", "tripple_01", new Vector3(1.1f, C - 0.56f, 0.9f + i * 1.8f), Quaternion.identity, L, R, 1.8f);
            PipeRun(room, -W + 0.36f, C - 0.62f, 0.2f, D);
            var standby = kit.Lamp(room, "Standby lamp", new Vector3(W - 0.3f, F + 1.5f, 1.3f), LightType.Point, new Color(1f, 0.1f, 0.06f), 0.5f, 2.2f, R, false);
            lamps[4].Add(new Flicker { light = standby, baseIntensity = 0.5f, mode = 3, seed = 2 });
        }

        // ------------------------------------------------------------------ cell 3
'''),
])

# ------------------------------------------------------------------ StageView
patch(G + 'World/StageView.cs', [
    ('        public readonly GlassFx glass;\n', '        public readonly GlassFx glass;\n        public readonly RoomFx fx;\n        readonly ImitatorActor[] imitator = new ImitatorActor[2];\n        readonly UnlitActor[] unlit = new UnlitActor[2];\n        float[] roomLightBase;\n'),
    ('                crawler[0] = new CrawlerActor(kit, frame, false);\n', '                crawler[0] = new CrawlerActor(kit, frame, false);\n                imitator[0] = new ImitatorActor(kit, frame, false);\n                unlit[0] = new UnlitActor(kit, frame, false);\n'),
    ('            crawler[1] = new CrawlerActor(kit, frame, true);\n', '            crawler[1] = new CrawlerActor(kit, frame, true);\n            imitator[1] = new ImitatorActor(kit, frame, true);\n            unlit[1] = new UnlitActor(kit, frame, true);\n            fx = new RoomFx(kit, frame, headset);\n'),
    ('                roomLights = new[] { sky, screen };\n', '                roomLights = new[] { sky, screen };\n                roomLightBase = new[] { sky.intensity, screen.intensity };\n'),
    ('                gargoyle[0].Apply(f); watcher[0].Apply(f); crawler[0].Apply(f);\n                preview.Apply(wire);',
     '                gargoyle[0].Apply(f); watcher[0].Apply(f); crawler[0].Apply(f); imitator[0].Apply(f); unlit[0].Apply(f);\n                preview.Apply(wire);'),
    ('            gargoyle[1].Apply(f); watcher[1].Apply(f); crawler[1].Apply(f);\n            glass.Apply(wire, dt);',
     '''            gargoyle[1].Apply(f); watcher[1].Apply(f); crawler[1].Apply(f); imitator[1].Apply(f); unlit[1].Apply(f);
            glass.Apply(wire, dt);
            var eyeCamera = Camera.main;
            fx.Apply(wire, gate.frame, eyeCamera ? eyeCamera.transform.position : gate.frame.TransformPoint(wire.eye), dt);
            if (headset)
            {
                // the stand-in lights go out with the room
                for (int i = 0; i < roomLights.Length; i++) roomLights[i].intensity = roomLightBase[i] * (1 - wire.dark * 0.96f);
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.33f) * (1 - wire.dark * 0.97f);
            }'''),
    ('            if (!root.gameObject.activeSelf) return;\n            glow.intensity = 4.5f *',
     '            if (!root.gameObject.activeSelf) return;\n            float lightLeft = 1 - w.dark * 0.97f;\n            hall.intensity = 34f * lightLeft; fill.intensity = 7f * lightLeft;\n            glow.intensity = (0.4f + 0.6f * lightLeft) * 4.5f *'),
    ('        readonly Light glow;\n', '        readonly Light glow, hall, fill;\n'),
    ('            var hall = kit.Lamp(root, "Light from the hallway"', '            hall = kit.Lamp(root, "Light from the hallway"'),
    ('            var fill = kit.Lamp(root, "Night fill"', '            fill = kit.Lamp(root, "Night fill"'),
])
patch(G + 'World/RoomFx.cs', [
    ('            veil.gameObject.SetActive(dark > 0.004f);', '            veil.gameObject.SetActive(headset && dark > 0.004f);     // in the room preview the lamps themselves are dimmed instead'),
])

# ------------------------------------------------------------------ materials and catalog
patch(G + 'Editor/GateAssets.cs', [
    ('            Add(shared, "mat/iron", Mat("flat_iron",',
     '''            Add(shared, "submat/Imitator", Subject("Imitator", m => { m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.9f); m.SetColor("_BaseColor", new Color(0.7f, 0.68f, 0.64f)); }));
            Add(shared, "submat/Unlit", Subject("Unlit", m => { m.SetFloat("_Metallic", 0); m.SetFloat("_RoughnessScale", 0.55f); m.SetFloat("_NormalScale", 1.2f); m.SetColor("_BaseColor", new Color(0.8f, 0.7f, 0.68f)); }));
            Add(shared, "mat/mark_paint", Mat("flat_mark_paint", m => { m.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.52f)); m.SetFloat("_Smoothness", 0.2f); }));
            Add(shared, "mat/iron", Mat("flat_iron",'''),
    ('            foreach (string name in new[] { "Watcher", "Crawler", "Gargoyle" })', '            foreach (string name in new[] { "Watcher", "Crawler", "Gargoyle", "Imitator", "Unlit" })'),
])
patch(G + 'Editor/GateBuild.cs', [
    ('Check(story.cells.Count == 3 && story.nodes.Count >= 6', 'Check(story.cells.Count == Subject.Count && story.nodes.Count >= 7'),
])

# ------------------------------------------------------------------ the game
patch(G + 'BlackGateGame.cs', [
    ('        readonly RenderTexture[] feeds = new RenderTexture[3], mosaics = new RenderTexture[3];\n        readonly bool[] feedStale = { true, true, true };',
     '        readonly RenderTexture[] feeds = new RenderTexture[Subject.Count], mosaics = new RenderTexture[Subject.Count];\n        readonly bool[] feedStale = { true, true, true, true, true };\n        Vector3 simAim; bool simAimSet;'),
    ('        bool Active => s.active >= 0 && s.active < 3;', '        bool Active => s.active >= 0 && s.active < Subject.Count;'),
    ('                return s.active == 1 ? View.Window : View.Explore;', '                return s.active == Subject.Watcher || s.active == Subject.Imitator || s.active == Subject.Unlit ? View.Window : View.Explore;'),
    ('loaded.cells != null && loaded.cells.Length == 3', 'loaded.cells != null && loaded.cells.Length == Subject.Count'),
    ('                for (int i = 0; i < 3; i++) s.cells[i].poseTime += dt;', '                for (int i = 0; i < Subject.Count; i++) s.cells[i].poseTime += dt;'),
    ('                sim.forward = Quaternion.Euler(simPitch, simYaw, 0) * Vector3.forward;\n            }',
     '''                sim.forward = Quaternion.Euler(simPitch, simYaw, 0) * Vector3.forward;
                // the simulated controller rests by the keyboard and points wherever the mouse points
                sim.hand = sim.seat + new Vector3(0.24f, -0.21f, 0.16f);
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
            }'''),
    ('                if (!feedStale[i]) continue;', '                if (!feedStale[i] || !s.Unlocked(i) && feeds[i]) continue;'),
    ('                if (s.page == Page.Network || s.page == Page.Cipher) for (int i = 0; i < 3; i++) feedStale[i] = true;', '                if (s.page == Page.Network || s.page == Page.Cipher) for (int i = 0; i < Subject.Count; i++) feedStale[i] = true;'),
    ('            for (int i = 0; i < 3; i++)\n            {\n                if (feeds[i] && feeds[i].width != w)', '            for (int i = 0; i < Subject.Count; i++)\n            {\n                if (feeds[i] && feeds[i].width != w)'),
    ('                frame.cell = i; frame.view = (int)(i == 1 ? View.Window : View.Explore); frame.cue = (int)Cue.None; frame.cueEntity = -1;',
     '                bool window = i == Subject.Watcher || i == Subject.Imitator || i == Subject.Unlit;\n                frame.cell = i; frame.view = (int)(window ? View.Window : View.Explore); frame.cue = (int)Cue.None; frame.cueEntity = -1;\n                frame.torch = i == Subject.Unlit; frame.hand = sim.seat + new Vector3(0.24f, -0.21f, 0.16f); frame.handForward = (UnlitActor.Focus(frame) - frame.hand).normalized; frame.handValid = true; frame.dark = 0;'),
    ('                if (i == 1) gate.Project(feedCam, head.seat);', '                if (window) gate.Project(feedCam, head.seat);'),
    ('            var w = new GateWire\n            {\n                version = s.version, paused = Frozen, time = s.time, cell = s.page == Page.Reverse ? Mathf.Min(s.reverseIndex, 2) : s.active,',
     '            var w = new GateWire\n            {\n                version = s.version, paused = Frozen, time = s.time, cell = s.page == Page.Reverse ? Mathf.Min(s.reverseIndex, Subject.Count - 1) : s.active,\n                hand = head.hand, handForward = head.handForward, handValid = head.handValid, torch = TorchLit, dark = RoomDark, lead = Active && s.active == Subject.Imitator ? C.puzzleState * 0.12f : 0,'),
    ('            for (int i = 0; i < 3; i++)\n                w.entities[i] = new EntityWire', '            for (int i = 0; i < Subject.Count; i++)\n                w.entities[i] = new EntityWire'),
])

patch(G + 'Game/Headset.cs', [
    ('            for (int i = 0; i < 3; i++) remote.entities[i].poseTime += lead;', '            for (int i = 0; i < Subject.Count; i++) remote.entities[i].poseTime += lead;'),
    ('            for (int i = 0; i < 3; i++) remote.entities[i].poseTime -= lead;', '            for (int i = 0; i < Subject.Count; i++) remote.entities[i].poseTime -= lead;'),
    ('            sample.forward = gate.frame.InverseTransformDirection(cam.transform.forward);',
     '            sample.forward = gate.frame.InverseTransformDirection(cam.transform.forward);\n            // the right controller is the torch and the hand the Imitator copies\n            sample.handValid = posed;\n            if (posed) { sample.hand = gate.frame.InverseTransformPoint(point); sample.handForward = gate.frame.InverseTransformDirection(aim); }'),
])
patch(G + 'Game/Sound.cs', [
    ('            for (int i = 0; i < 3; i++) if (w.entities[i].threat', '            for (int i = 0; i < Subject.Count; i++) if (w.entities[i].threat'),
])

# ------------------------------------------------------------------ rules
patch(G + 'Game/Flow.cs', [
    ('        bool slamDone, landedRaised;\n        float clueHold;', '        bool slamDone, landedRaised, arrived;\n        float clueHold, markHold, darkHold;'),
    ('            if (transition > 0 || CueRunning || s.page != Page.Network || cell < 0 || cell > 2 || !s.Unlocked(cell)) return;',
     '            if (transition > 0 || CueRunning || s.page != Page.Network || cell < 0 || cell >= Subject.Count || !s.Unlocked(cell)) return;'),
    ('            else if (transitionTarget == 3)\n            {', '            else if (transitionTarget == Subject.Count)\n            {'),
    ('            transitionTarget = 3; transitionBack = false; transition = transitionLength = 1.25f;', '            transitionTarget = Subject.Count; transitionBack = false; transition = transitionLength = 1.25f;'),
    ('                while (s.reverseIndex < 3 && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;\n                gaze.Reset(); s.Touch();\n                Raise("reverse.open");\n                if (s.reverseIndex >= 3) Finish();',
     '                while (s.reverseIndex < Subject.Count && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;\n                gaze.Reset(); s.Touch();\n                Raise("reverse.open");\n                if (s.reverseIndex >= Subject.Count) Finish();'),
    ('            ResetExplore(); clueHold = 0;', '            ResetExplore(); clueHold = 0; markHold = 0; darkHold = 0;'),
    ('            slamDone = false; landedRaised = false;', '            slamDone = false; landedRaised = false; arrived = false;'),
    ('                        s.cells[2].threat = Threat.Dormant; s.EndCue();\n                        Raise("entity.room", 2);\n                        if (s.cells[0].entityLocation == Place.Room && s.cells[1].entityLocation == Place.Room) { s.narrativePhase = Mathf.Max(s.narrativePhase, 5); Raise("all.out"); }\n                        Save();',
     '                        s.cells[2].threat = Threat.Dormant; s.EndCue();\n                        Raise("entity.room", 2);\n                        Save();'),
    ('                case Cue.Return:\n                    int e = s.cueEntity;\n                    float length = e == 0 ? GargoyleReturnLength : e == 1 ? WatcherActor.ExitLength : CrawlerActor.ReturnLength;',
     '''                case Cue.Mirror:
                    // the figure is gone from its stool and standing beside you
                    if (!arrived && s.cueTime >= ImitatorActor.Arrive)
                    {
                        arrived = true; s.Arrive(Subject.Imitator); s.cells[Subject.Imitator].threat = Threat.Dormant;
                        sound.Play(Sound.Clip.Scrape, wire.Beside, true, 0.8f);
                        Raise("entity.room", Subject.Imitator);
                    }
                    if (s.cueTime >= ImitatorActor.MirrorLength) { s.EndCue(); Save(); }
                    break;
                case Cue.Blackout:
                    // the torch gutters, then the light of the real room goes with it
                    if (!arrived && s.cueTime >= UnlitActor.Arrive)
                    {
                        arrived = true; s.Arrive(Subject.Unlit); s.cells[Subject.Unlit].threat = Threat.Active;
                        sound.Play(Sound.Clip.Land, wire.Lurk, true, 0.8f);
                        Raise("entity.room", Subject.Unlit);
                    }
                    if (s.cueTime >= UnlitActor.BlackoutLength) { s.EndCue(); darkHold = 0; Save(); }
                    break;
                case Cue.Return:
                    int e = s.cueEntity;
                    float length = e == 0 ? GargoyleReturnLength : e == 2 ? CrawlerActor.ReturnLength : Figure.ExitLength;'''),
    ('                        s.reverseIndex = e + 1; s.reverseHold = 0;\n                        while (s.reverseIndex < 3 && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;\n                        gaze.Reset();\n                        if (s.reverseIndex >= 3) Finish();',
     '                        s.reverseIndex = e + 1; s.reverseHold = 0;\n                        while (s.reverseIndex < Subject.Count && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;\n                        gaze.Reset();\n                        if (s.reverseIndex >= Subject.Count) Finish();'),
    ('                case 2: TickCrawler(dt, record); break;\n            }', '                case 2: TickCrawler(dt, record); break;\n                case 3: TickImitator(dt, record); break;\n                case 4: TickUnlit(dt, record); break;\n            }'),
    ('        // ------------------------------------------------------------------ the way back\n',
     '''        // ------------------------------------------------------------------ CELL 04
        /// <summary>
        /// It copies the viewer's real head as a mirror would. The marks are on the walls beside and above it, so
        /// each one is recorded by turning your own head away from the screen until IT is facing the mark.
        /// </summary>
        void TickImitator(float dt, bool record)
        {
            var c = C;
            gaze.Step(true, dt);
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            Vector3 facing = ImitatorActor.MirrorDirection(head.forward);
            Vector3 toMark = (ImitatorActor.Mark(c.puzzleState) - ImitatorActor.HeadPoint).normalized;
            bool onMark = Vector3.Angle(facing, toMark) < 17f;
            markHold = onMark ? markHold + dt : Mathf.Max(0, markHold - dt * 2);
            hint = story.T(onMark ? "hint.imitator.hold" : "hint.imitator.turn", c.puzzleState + 1);
            if (markHold < 0.9f) return;
            markHold = 0; c.puzzleState++; s.Touch();
            Log(story.T("log.recorded", story.cells[3].glyphs[Mathf.Min(c.puzzleState - 1, 2)]));
            sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            Raise("observation.changed", 3);
            if (c.puzzleState == 1 && !c.learned) { c.learned = true; Raise("cell.learned", 3); }
            if (c.puzzleState < 3) return;
            Verified(3);
            if (s.StartTransfer(3)) { Begin(Cue.Mirror, 3); Raise("transfer.started", 3); }
        }

        // ------------------------------------------------------------------ CELL 05
        /// <summary>Is the torch in the viewer's hand pointed at this place?</summary>
        bool Lit(Vector3 point, float cone)
        {
            return head.handValid && Vector3.Angle(head.handForward, point - head.hand) < cone;
        }

        bool TorchLit => s != null && head != null && head.handValid && (
            (s.page == Page.Cell && s.active == Subject.Unlit && !(s.cue == Cue.Blackout && s.cueTime > 1.2f && s.cueTime < UnlitActor.Arrive)) ||
            (s.cells[Subject.Unlit].entityLocation == Place.Room && s.cells[Subject.Unlit].threat == Threat.Active) ||
            (s.page == Page.Reverse && s.reverseIndex == Subject.Unlit));

        /// <summary>How far the light of the real room has failed: fully while the Unlit is loose, in pulses when anything crosses.</summary>
        float RoomDark
        {
            get
            {
                if (s == null) return 0;
                var unlitCell = s.cells[Subject.Unlit];
                if (s.cue == Cue.Blackout) return Mathf.Clamp01((s.cueTime - 1.0f) / 0.5f);
                if (unlitCell.entityLocation == Place.Room && unlitCell.threat == Threat.Active) return 1f;
                if (s.cue == Cue.Return && s.cueEntity == Subject.Unlit) return 0.75f;
                if (s.page == Page.Reverse && s.reverseIndex == Subject.Unlit) return 0.82f;
                float pulse = Mathf.PerlinNoise(s.cueTime * 13f, 4.2f) > 0.55f ? 0.55f : 0.1f;
                if (s.cue == Cue.Invade || s.cue == Cue.Mirror) return pulse * Mathf.Clamp01(2.4f - s.cueTime);
                if (s.cue == Cue.Exit) return s.cueTime > Figure.Slam ? pulse * 0.8f : 0;
                if (s.cue == Cue.Drop) return s.cueTime < 1.1f ? 0.6f : 0;
                return 0;
            }
        }

        /// <summary>
        /// The store is dark. The only light is the viewer's own controller, shining through the glass. Marks are
        /// recorded by holding the beam on them; the figure walks whenever the beam has been off it too long.
        /// </summary>
        void TickUnlit(float dt, bool record)
        {
            var c = C;
            gaze.Step(true, dt);
            if (c.entityLocation == Place.Room)
            {
                if (c.threat != Threat.Active) { hint = story.T("hint.verified"); return; }
                // it is in the room, in the dark: find it with the torch and hold the light on it
                bool found = Lit(UnlitActor.Focus(wire), 9f);
                darkHold = found ? darkHold + dt : Mathf.Max(0, darkHold - dt);
                hint = story.T(found ? "hint.unlit.hold" : "hint.unlit.find");
                if (darkHold < 1.6f) return;
                darkHold = 0; c.threat = Threat.Dormant; s.Touch();
                sound.Play(Sound.Clip.Shriek, wire.Lurk + Vector3.up, true, 0.7f);
                Raise("unlit.pinned", 4);
                if (s.AllInRoom) { s.narrativePhase = Mathf.Max(s.narrativePhase, 5); Raise("all.out"); }
                Save();
                return;
            }
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            // the figure: light holds it, three seconds of darkness is one more step toward the glass
            bool held = Lit(UnlitActor.Focus(wire), 11f);
            darkHold = held ? 0 : darkHold + dt;
            if (darkHold > 3.2f && c.pose < 3)
            {
                darkHold = 0; s.SetPose(4, c.pose + 1);
                sound.Play(Sound.Clip.Land, UnlitActor.Focus(wire), false, 0.5f);
                if (!c.learned) { c.learned = true; Raise("cell.learned", 4); }
            }
            bool onMark = Lit(UnlitActor.Mark(c.puzzleState), 6.5f);
            markHold = onMark ? markHold + dt : Mathf.Max(0, markHold - dt * 2);
            hint = story.T(onMark ? "hint.unlit.mark.hold" : "hint.unlit.mark", c.puzzleState + 1);
            if (markHold < 0.85f) return;
            markHold = 0; c.puzzleState++; s.Touch();
            Log(story.T("log.recorded", story.cells[4].glyphs[Mathf.Min(c.puzzleState - 1, 2)]));
            sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            Raise("observation.changed", 4);
            if (c.puzzleState < 3) return;
            Verified(4);
            if (s.StartTransfer(4)) { Begin(Cue.Blackout, 4); Raise("transfer.started", 4); sound.Play(Sound.Clip.Static, Vector3.zero, false, 0.9f); }
        }

        // ------------------------------------------------------------------ the way back
'''),
    ('            int i = s.reverseIndex;\n            if (i > 2) return;', '            int i = s.reverseIndex;\n            if (i >= Subject.Count) return;'),
    ('                default:\n                {\n                    // it hides from a steady gaze: a steady gaze is what drives it home\n                    bool onIt = Faces(CrawlerActor.Focus(wire), 20f);\n                    s.reverseHold = onIt ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt);\n                    if (s.reverseHold >= 3f) StartReturn(2);\n                    break;\n                }',
     '''                case 2:
                {
                    // it hides from a steady gaze: a steady gaze is what drives it home
                    bool onIt = Faces(CrawlerActor.Focus(wire), 20f);
                    s.reverseHold = onIt ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt);
                    if (s.reverseHold >= 3f) StartReturn(2);
                    break;
                }
                case 3:
                {
                    // it does what you do: lean into the glass and it walks into it
                    bool leaning = FacesMonitor(26f) && head.eye.z - head.seat.z > 0.07f;
                    s.reverseHold = leaning ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt * 2);
                    if (s.reverseHold >= 1.5f) StartReturn(3);
                    break;
                }
                default:
                {
                    // light is the one thing it will not stand in: hold the torch on it until it runs for the dark of the screen
                    bool onIt = Lit(UnlitActor.Focus(wire), 9f);
                    s.reverseHold = onIt ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt);
                    if (s.reverseHold >= 2.5f) StartReturn(4);
                    break;
                }'''),
    ('            for (int i = 0; i < 3; i++) if (i >= cell) s.cells[i] = new CellRecord();\n            for (int i = 0; i < cell; i++) { s.Verify(i); if (s.cells[i].entityLocation == Place.Prison) { s.cells[i].entityLocation = Place.Room; s.cells[i].containmentState = Seal.Breached; s.cells[i].pose = i == 2 ? 4 : 0; } }',
     '            for (int i = 0; i < Subject.Count; i++) if (i >= cell) s.cells[i] = new CellRecord();\n            for (int i = 0; i < cell && i < Subject.Count; i++) { s.Verify(i); if (s.cells[i].entityLocation == Place.Prison) { s.cells[i].entityLocation = Place.Room; s.cells[i].containmentState = Seal.Breached; s.cells[i].pose = i == 2 ? 4 : 0; s.cells[i].threat = Threat.Dormant; } }'),
    ('            if (cell >= 3) { s.page = Page.Network; s.active = -1; s.narrativePhase = 5; }', '            if (cell >= Subject.Count) { s.page = Page.Network; s.active = -1; s.narrativePhase = 5; }'),
    ('                case Cue.Return:\n                    DevCheckpoint(3); s.page = Page.Reverse; s.reverseIndex = entity;',
     '''                case Cue.Mirror: DevCheckpoint(3); s.cells[3].puzzleState = 2; Verified(3); s.StartTransfer(3); Begin(Cue.Mirror, 3); break;
                case Cue.Blackout: DevCheckpoint(4); Verified(4); s.StartTransfer(4); Begin(Cue.Blackout, 4); break;
                case Cue.Return:
                    DevCheckpoint(Subject.Count); s.page = Page.Reverse; s.reverseIndex = entity;'''),
    ('            sound.Play(entity == 0 ? Sound.Clip.Scrape : entity == 1 ? Sound.Clip.Glass : Sound.Clip.Skitter, Vector3.zero, true, 1f);',
     '            sound.Play(entity == 0 || entity == 3 ? Sound.Clip.Scrape : entity == 1 ? Sound.Clip.Glass : Sound.Clip.Skitter, Vector3.zero, true, 1f);'),
])

# ------------------------------------------------------------------ the site
patch(G + 'Game/SiteUI.cs', [
    ('            progress.text = s.page == Page.Reverse || sealedCount > 0 ? "SEALED " + sealedCount + "/3" : "VERIFIED " + verified + "/3";',
     '            progress.text = s.page == Page.Reverse || sealedCount > 0 ? "SEALED " + sealedCount + "/" + Subject.Count : "VERIFIED " + verified + "/" + Subject.Count;'),
    ('            for (int i = 0; i < 3; i++) { int cell = i; Button(a, story.cells[i].code, () => game.DevCheckpoint(cell)); }\n            Button(a, "ALL OUT", () => game.DevCheckpoint(3));',
     '            for (int i = 0; i < Subject.Count; i++) { int cell = i; Button(a, story.cells[i].code, () => game.DevCheckpoint(cell)); }\n            Button(a, "ALL OUT", () => game.DevCheckpoint(Subject.Count));'),
    ('            Button(c, "DROP", () => game.DevCue(Cue.Drop, 2));', '            Button(c, "DROP", () => game.DevCue(Cue.Drop, 2));\n            Button(c, "MIRROR", () => game.DevCue(Cue.Mirror, 3));\n            Button(c, "BLACKOUT", () => game.DevCue(Cue.Blackout, 4));'),
    ('            for (int i = 0; i < 3; i++) { int e = i; Button(d, story.cells[i].name, () => game.DevCue(Cue.Return, e)); }', '            for (int i = 0; i < Subject.Count; i++) { int e = i; Button(d, story.cells[i].name, () => game.DevCue(Cue.Return, e)); }'),
    ('            controls.text = story.T(i == 1 ? "cell.window" : "cell.controls");', '            controls.text = story.T(i == 1 ? "cell.window" : i == 3 ? "cell.mirror" : i == 4 ? "cell.torch" : "cell.controls");'),
    ('            var s = S; int i = Mathf.Min(s.reverseIndex, 2);', '            var s = S; int i = Mathf.Min(s.reverseIndex, Subject.Count - 1);'),
    ('            reverseCount.text = story.T("reverse.progress", Mathf.Min(s.reverseIndex + 1, 3)) + "   //   " + story.cells[i].code;', '            reverseCount.text = story.T("reverse.progress", Mathf.Min(s.reverseIndex + 1, Subject.Count)) + "   //   " + story.cells[i].code;'),
    ('            float need = i == 0 ? 3.2f : i == 1 ? 0.9f : 3f;', '            float need = i == 0 ? 3.2f : i == 1 ? 0.9f : i == 2 ? 3f : i == 3 ? 1.5f : 2.5f;'),
    ('infoSub.text = "SESSION " + s.id + "  //  3 / 3 SEALED";', 'infoSub.text = "SESSION " + s.id + "  //  " + Subject.Count + " / " + Subject.Count + " SEALED";'),
])

# ------------------------------------------------------------------ scenario data
p = G + 'Resources/Scenario.json'
d = json.load(open(p, encoding='utf-8'))
st = d['strings']
st.update({
    'cell.mirror': 'It copies your head. Turn away from the glass to turn it.',
    'cell.torch': 'The controller in your hand is the only light. Point it through the glass.',
    'hint.imitator.turn': 'Turn your head until IT faces the lit mark   {0} / 3',
    'hint.imitator.hold': 'Hold it there   {0} / 3',
    'hint.unlit.mark': 'Find the painted mark with your light   {0} / 3',
    'hint.unlit.mark.hold': 'Hold the light on the mark   {0} / 3',
    'hint.unlit.find': 'It is in your room. Find it with the light.',
    'hint.unlit.hold': 'Hold the light on it',
    'reverse.3': 'THE IMITATOR  //  It does what you do. Lean toward the glass.',
    'reverse.4': 'THE UNLIT  //  It cannot stand in light. Hold your torch on it.',
    'reverse.progress': 'ROUTE  {0} / 5',
    'sim.controls': 'Simulated head:  arrows turn   , . lean   Home centre   V room view      Mouse aims the torch',
})
d['cells'] = d['cells'][:3] + [
    {'code': 'MIRROR_1F', 'name': 'THE IMITATOR', 'ward': 'MIRROR WARD', 'glyphs': ['LEFT WALL', 'RIGHT WALL', 'CEILING'],
     'brief': 'Lay figure. Repeats the visitor, then precedes them.'},
    {'code': 'VOID_C4', 'name': 'THE UNLIT', 'ward': 'DARK STORE', 'glyphs': ['ASH', 'WIRE', 'TOOTH'],
     'brief': 'Held by light. Walks in the dark between looks.'},
]
d['nodes'] = [
    {'id': 'LOCAL', 'kind': 'local', 'x': 0.09, 'y': 0.56, 'label': 'LOCAL', 'code': 'session.bind(self)\nroute.out = OPEN', 'links': ['NODE_01']},
    {'id': 'NODE_01', 'kind': 'cell', 'cell': 0, 'x': 0.26, 'y': 0.3, 'label': 'NODE_01', 'code': 'obs.hold(subject)\nif (!seen) advance()', 'links': ['BLOCK_7A']},
    {'id': 'BLOCK_7A', 'kind': 'cell', 'cell': 1, 'x': 0.5, 'y': 0.2, 'label': 'BLOCK_7A', 'code': 'gaze.target = viewer\ngaze.lock = TRUE', 'links': ['HASH_FRAGMENT', 'NULL_ROOT']},
    {'id': 'HASH_FRAGMENT', 'kind': 'cell', 'cell': 2, 'x': 0.76, 'y': 0.36, 'label': 'HASH_FRAGMENT', 'code': 'cell.count == 0\ntrace: ABOVE', 'links': ['MIRROR_1F']},
    {'id': 'MIRROR_1F', 'kind': 'cell', 'cell': 3, 'x': 0.8, 'y': 0.68, 'label': 'MIRROR_1F', 'code': 'mirror(viewer)\nlead = 0.5 beat', 'links': ['VOID_C4']},
    {'id': 'VOID_C4', 'kind': 'cell', 'cell': 4, 'x': 0.54, 'y': 0.78, 'label': 'VOID_C4', 'code': 'lux == 0\nstep()', 'links': ['REVERSE']},
    {'id': 'REVERSE', 'kind': 'reverse', 'x': 0.28, 'y': 0.8, 'label': 'REVERSE', 'code': 'for r in routes:\n  r.invert()', 'links': ['LOCAL']},
    {'id': 'NULL_ROOT', 'kind': 'locked', 'x': 0.52, 'y': 0.5, 'label': 'NULL_ROOT', 'code': '?? ?? ??', 'lock': 'No route. The index entry is blank.'},
]
lines = [l for l in d['lines'] if l['id'] not in ('c2.done',)]
lines += [
    {'id': 'c2.done', 'on': 'cell.verified', 'cell': 2, 'from': 'operator', 'text': "Third record in. Don't look u", 'delay': 0.3, 'cut': True},
    {'id': 'c3.enter', 'on': 'cell.enter', 'cell': 3, 'from': 'operator', 'text': 'MIRROR_1F. A lay figure. It repeats whoever is in front of the glass. Its marks are on the walls beside it, so make it look at them: turn your own head.', 'delay': 1.0},
    {'id': 'c3.learned', 'on': 'cell.learned', 'cell': 3, 'from': 'unknown', 'text': 'It moved first that time. Did you notice?', 'delay': 0.9},
    {'id': 'c3.done', 'on': 'cell.verified', 'cell': 3, 'from': 'operator', 'text': 'Record accepted. Now look back at the glass. Slowly.', 'delay': 0.4},
    {'id': 'c3.out', 'on': 'entity.room', 'cell': 3, 'from': 'system', 'text': 'ROUTE MIRROR_1F > LOCAL  //  INVERTED', 'delay': 0.2, 'typing': 0},
    {'id': 'c3.out.u', 'on': 'entity.room', 'cell': 3, 'from': 'unknown', 'text': 'Do not turn to look at it. It will only turn too.', 'delay': 1.8},
    {'id': 'c4.enter', 'on': 'cell.enter', 'cell': 4, 'from': 'operator', 'text': 'VOID_C4 has no working light. Use the one in your hand: point the controller through the glass. Three painted marks. Keep an eye on what stands at the back.', 'delay': 1.0},
    {'id': 'c4.learned', 'on': 'cell.learned', 'cell': 4, 'from': 'operator', 'text': 'It walks when the light is off it. You cannot hold the marks and it at once. Be quick.', 'delay': 0.8},
    {'id': 'c4.done', 'on': 'cell.verified', 'cell': 4, 'from': 'operator', 'text': 'Last record. Your torch is flick', 'delay': 0.2, 'cut': True},
    {'id': 'c4.out', 'on': 'entity.room', 'cell': 4, 'from': 'unknown', 'text': 'Now it is dark on your side too.', 'delay': 1.0},
    {'id': 'c4.pinned', 'on': 'unlit.pinned', 'cell': 4, 'from': 'system', 'text': 'ROUTE VOID_C4 > LOCAL  //  INVERTED', 'delay': 0.2, 'typing': 0},
]
for l in lines:
    if l['id'] == 'link.3':
        l['text'] = 'Five nodes. Each holds one observation record, three marks long. Start with NODE_01.'
        l['replies'][0]['say'] = 'Five archived subjects. Record the marks and the node reads VERIFIED. That is all we need from you.'
    if l['id'] == 'all.a':
        l['text'] = 'Five records verified. Five routes inverted. That was the transaction, and it was never mine to explain to you.'
    if l['id'] == 'all.b':
        l['text'] = 'All five are on your side. That is on us, not you. There is a reverse route and you are the only one who can walk it.'
    if l['id'] == 'end.a':
        l['text'] = 'You closed five doors. Count the receipts.'
    if l['id'] == 'end.b':
        l['text'] = 'All five signals are back in their cells. The relay is closing. Thank you.'
d['lines'] = lines
d['endings'] = [
    {'mode': 0, 'title': 'Containment restored', 'body': 'The archive marks all five doors as closed. A sixth receipt carries your session ID.'},
    {'mode': 1, 'title': 'Containment restored', 'body': 'All five signals returned to their cells. The relay has gone quiet.'},
]
json.dump(d, open(p, 'w', encoding='utf-8'), indent=2, ensure_ascii=False)
print('five ok')
