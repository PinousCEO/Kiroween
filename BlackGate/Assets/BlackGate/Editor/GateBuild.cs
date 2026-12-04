using System;
using System.IO;
using System.Net;
using System.Threading;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlackGate.EditorTools
{
    /// <summary>Scenes, checks and builds. Everything here can be run from the Black Gate menu or with -executeMethod.</summary>
    public static class GateBuild
    {
        const string PcScene = GateAssets.Root + "BlackGate.unity", QuestScene = GateAssets.Root + "QuestGate.unity";

        /// <summary>Regenerates materials and catalogs and makes both scenes point at them.</summary>
        [MenuItem("Black Gate/Prepare project")]
        public static void Prepare()
        {
            GateAssets.Rebuild();
            GateAssets.ConfigurePipeline();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camObject = new GameObject("Screen camera") { tag = "MainCamera" };
            var cam = camObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            camObject.AddComponent<AudioListener>();
            camObject.AddComponent<UniversalAdditionalCameraData>();
            var game = new GameObject("BLACK GATE").AddComponent<BlackGateGame>();
            game.headset = false;
            game.catalog = AssetDatabase.LoadAssetAtPath<GateCatalog>(GateAssets.PcCatalog);
            EditorSceneManager.SaveScene(scene, PcScene);

            // the Quest scene keeps its XR Origin and AR Session; only the game component is re-pointed
            var quest = EditorSceneManager.OpenScene(QuestScene, OpenSceneMode.Single);
            BlackGateGame found = null;
            foreach (var root in quest.GetRootGameObjects())
            {
                var g = root.GetComponentInChildren<BlackGateGame>(true);
                if (g) found = g;
            }
            if (!found) found = new GameObject("BLACK GATE").AddComponent<BlackGateGame>();
            found.headset = true;
            found.catalog = AssetDatabase.LoadAssetAtPath<GateCatalog>(GateAssets.QuestCatalog);
            EditorUtility.SetDirty(found);
            EditorSceneManager.MarkSceneDirty(quest);
            EditorSceneManager.SaveScene(quest);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(PcScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("BLACK GATE project prepared");
        }

        [MenuItem("Black Gate/Build Windows")]
        public static void Windows() { Build(false); }

        [MenuItem("Black Gate/Build Quest")]
        public static void Quest() { Build(true); }

        static void Build(bool quest)
        {
            Prepare();
            if (quest)
            {
                var settings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                foreach (var feature in settings.GetFeatures())
                    if (feature.name.Contains("Touch") && feature.name.Contains("ControllerProfile")) { feature.enabled = true; EditorUtility.SetDirty(feature); }
                AssetDatabase.SaveAssets();
            }
            PlayerSettings.companyName = "Black Gate"; PlayerSettings.productName = "Don't Look Away";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.runInBackground = true;
            var group = quest ? UnityEditor.Build.NamedBuildTarget.Android : UnityEditor.Build.NamedBuildTarget.Standalone;
            PlayerSettings.SetApplicationIdentifier(group, quest ? "com.pinous.blackgate.quest" : "com.pinous.blackgate.pc");
            if (!quest) PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
            PlayerSettings.Android.forceInternetPermission = true;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "Builds", quest ? "Quest" : "Windows"));
            Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { quest ? QuestScene : PcScene },
                target = quest ? BuildTarget.Android : BuildTarget.StandaloneWindows64,
                locationPathName = Path.Combine(folder, quest ? "BlackGate.apk" : "BlackGate.exe"),
            });
            Debug.Log("BLACK GATE build " + report.summary.result + " size " + report.summary.totalSize / 1024 / 1024 + " MB, errors " + report.summary.totalErrors);
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Black Gate build " + report.summary.result);
        }

        static void Check(bool value, string error) { if (!value) throw new InvalidOperationException("BLACK GATE check failed: " + error); }

        /// <summary>
        /// The parts that can be wrong without anything looking wrong: monitor registration, the off-axis window,
        /// the LAN snapshot protocol and the separation of the session's states.
        /// </summary>
        [MenuItem("Black Gate/Run checks")]
        public static void Checks()
        {
            RogueRuleChecks.Run();
            foreach (string plate in new[] { "Lantern", "Lettering", "Mascot", "Plaque" })
            {
                string path = GateAssets.Root + "Resources/" + RogueOpening.TitleFolder + plate + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Check(importer != null && importer.alphaSource == TextureImporterAlphaSource.FromInput &&
                    importer.DoesSourceTextureHaveAlpha(), "title cutout needs source alpha: " + plate);
            }
            // ---- boundary: a measured rectangle becomes a frame, and its corners land on the corners of the picture
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var gate = new GateBoundary(new GameObject("Boundary").transform);
            var tilt = Quaternion.Euler(4, 23, 1.5f); Vector3 centre = new Vector3(0.4f, 1.1f, 2.0f);
            Vector3 P(float x, float y) => centre + tilt * new Vector3(x, y, 0);
            Check(gate.Calibrate(P(-0.28f, 0.16f), P(0.28f, 0.16f), P(-0.28f, -0.16f), P(0.28f, -0.16f), centre + tilt * Vector3.back * 0.65f), "rectangle rejected");
            Check(!new GateBoundary(new GameObject("Bad").transform).Calibrate(P(-0.28f, 0.16f), P(0.28f, 0.22f), P(-0.2f, -0.16f), P(0.28f, -0.16f), centre + tilt * Vector3.back), "skewed quadrilateral accepted");
            Check(!new GateBoundary(new GameObject("Bad2").transform).Calibrate(P(-0.28f, 0.16f), P(0.28f, 0.16f), P(-0.28f, -0.16f), P(0.28f, -0.16f), centre + tilt * Vector3.forward * 0.65f), "monitor facing away accepted");
            var cam = new GameObject("Probe camera").AddComponent<Camera>(); cam.nearClipPlane = 0.02f; cam.farClipPlane = 30;
            foreach (var eye in new[] { new Vector3(-0.12f, 0.03f, -0.6f), new Vector3(0, 0, -0.7f), new Vector3(0.15f, -0.08f, -0.5f) })
            {
                gate.Project(cam, eye);
                foreach (var corner in new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) })
                {
                    Vector3 world = gate.frame.TransformPoint(new Vector3(corner.x * gate.size.x * 0.5f, corner.y * gate.size.y * 0.5f, 0));
                    Vector3 vp = cam.WorldToViewportPoint(world);
                    Check(Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(corner.x * 0.5f + 0.5f, corner.y * 0.5f + 0.5f)) < 0.002f, "off-axis registration " + eye + " " + vp);
                }
                // a point behind the glass on the eye's line of sight stays on that line in the picture
                Vector3 behind = gate.frame.TransformPoint(eye + (new Vector3(0.05f, 0.02f, 0) - eye) * 3f);
                Vector3 v = cam.WorldToViewportPoint(behind);
                Check(Mathf.Abs(v.x - (0.05f / gate.size.x + 0.5f)) < 0.002f && Mathf.Abs(v.y - (0.02f / gate.size.y + 0.5f)) < 0.002f, "window parallax " + v);
            }

            // ---- transport: discovery, snapshots, stale data, and a reconnect that must not replay anything
            using (var pc = new GateLink(false, 0))
            using (var mr = new GateLink(true, pc.BoundPort, IPAddress.Loopback))
            {
                var head = new HeadSample { tracked = true, eye = new Vector3(0.04f, 0.1f, -0.6f), forward = Vector3.forward, size = new Vector2(0.56f, 0.315f) };
                var w = new GateWire { cell = 1, cue = (int)Cue.Exit, cueEntity = 1, cueTime = 1.4f, version = 8 };
                w.entities[1].place = (int)Place.Crossing;
                for (int j = 0; j < 5; j++) { mr.Tick(head, null); pc.Tick(null, w); Thread.Sleep(40); }
                Check(pc.Fresh && mr.Fresh, "loopback link not established");
                Check(pc.head.eye == head.eye && pc.head.tracked, "head sample not received");
                Check(mr.wire.version == 8 && mr.wire.cue == (int)Cue.Exit && mr.wire.entities[1].place == (int)Place.Crossing, "snapshot not received");
                Thread.Sleep(900);
                Check(!pc.Fresh && !mr.Fresh, "stale data still counted as fresh");
                w.cue = (int)Cue.None; w.cueEntity = -1; w.version = 9; w.entities[1].place = (int)Place.Room;
                for (int j = 0; j < 4; j++) { mr.Tick(head, null); pc.Tick(null, w); Thread.Sleep(40); }
                Check(mr.Fresh && mr.wire.version == 9 && mr.wire.cue == (int)Cue.None && mr.wire.entities[1].place == (int)Place.Room, "reconnect showed an old crossing");
            }

            // ---- session: the right answer, the escape and the seal are three different things
            var s = new Session();
            Check(!s.Unlocked(1) && s.Unlocked(0), "node gating");
            Check(s.Verify(1) && s.cells[1].entityLocation == Place.Prison && s.cells[1].containmentState == Seal.Held, "verification moved the subject");
            Check(!s.Verify(1), "verification counted twice");
            Check(s.StartTransfer(1) && s.cells[1].displayedStatus == "status.verified" && s.cells[1].entityLocation == Place.Crossing, "transfer changed what the site claims");
            int v0 = s.version;
            Check(!s.StartTransfer(1) && s.version == v0, "duplicate transfer");
            Check(s.Arrive(1) && !s.Arrive(1) && s.cells[1].containmentState == Seal.Breached, "arrival");
            Check(s.StartReturn(1) && s.Restore(1) && !s.Restore(1), "restore");
            Check(s.cells[1].Verified && s.cells[1].containmentState == Seal.Restored && s.cells[1].entityLocation == Place.Prison, "restore lost the record");
            var e1 = s.Record("a", 0); var e2 = s.Record("b", 0);
            Check(e2.id == e1.id + 1 && e2.version > e1.version, "event ordering");
            var copy = JsonUtility.FromJson<Session>(JsonUtility.ToJson(s));
            Check(copy.cells[1].containmentState == Seal.Restored && copy.events.Count == 2 && copy.format == Session.Format, "session round trip");
            var latch = new ObservationLatch();
            Check(!latch.Step(true, 0.1f) && latch.Step(true, 0.2f) && latch.seen, "observation needs a moment to begin");
            Check(!latch.Step(false, 0.3f) && latch.seen && latch.Step(false, 0.3f) && !latch.seen, "one dropped frame is not looking away");
            var story = Scenario.Load();
            Check(story.cells.Count == Subject.Count && story.nodes.Count >= 7 && story.endings.Count == 2 && story.T("mission.verify").Length > 5, "scenario data");
            foreach (var line in story.lines) Check(!string.IsNullOrEmpty(line.id) && !string.IsNullOrEmpty(line.on) && !string.IsNullOrEmpty(line.text), "dialogue line incomplete: " + line.id);
            Debug.Log("BLACK GATE checks passed: boundary registration, off-axis window, LAN snapshot and reconnect, session state separation, scenario data");
        }

        public static void ChecksAndWindows() { Checks(); GateContactCheck.Run(); Windows(); }
    }
}
