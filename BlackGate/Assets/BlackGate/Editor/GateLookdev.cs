using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlackGate.EditorTools
{
    /// <summary>Renders stills of the stage straight from the editor so the look can be judged without a player build.</summary>
    public static class GateLookdev
    {
        static string Out => Path.GetFullPath(Path.Combine(Application.dataPath, "../../QA/Look"));

        static void Shot(Camera cam, RenderTexture rt, string name)
        {
            cam.targetTexture = rt;
            for (int i = 0; i < 3; i++) cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            Directory.CreateDirectory(Out);
            File.WriteAllBytes(Path.Combine(Out, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            RenderTexture.active = null;
            Debug.Log("LOOKDEV wrote " + name);
        }

        public static void Run()
        {
            GateAssets.Rebuild();
            GateAssets.ConfigurePipeline();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string only = Environment.GetEnvironmentVariable("GATE_LOOK") ?? "";
            bool crawlInspection = only == "interview-crawl";
            var catalog = AssetDatabase.LoadAssetAtPath<GateCatalog>(crawlInspection ? GateAssets.QuestCatalog : GateAssets.PcCatalog);
            var gate = new GateBoundary(new GameObject("Monitor frame").transform);
            var stage = new StageView(gate, catalog, crawlInspection, roomPreview: !crawlInspection);
            GateLook.Atmosphere();
            // outside play mode a skinned mesh is otherwise drawn with the bones of the previous render
            foreach (var skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;

            var camGo = new GameObject("Camera"); var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 40; cam.fieldOfView = 55; cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.renderShadows = true;
            if (!crawlInspection)
            {
                var volume = new GameObject("Grade").AddComponent<Volume>();
                volume.isGlobal = true; volume.sharedProfile = catalog.Get<VolumeProfile>("post");
            }
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();

            var picture = new Texture2D(2, 2); picture.SetPixels(new[] { new Color(0.05f, 0.09f, 0.11f), new Color(0.05f, 0.09f, 0.11f), new Color(0.07f, 0.12f, 0.13f), new Color(0.07f, 0.12f, 0.13f) }); picture.Apply();
            var sim = HeadSample.Simulated();
            GateWire Wire(int cell, View view)
            {
                return new GateWire { cell = cell, view = (int)view, time = 3.1f, eye = sim.eye, forward = sim.forward, desk = sim.desk, seat = sim.seat, behind = sim.behind, watch = sim.watch, ceiling = sim.ceiling, landing = sim.landing, size = sim.size };
            }
            void Screen(string name, GateWire w, Vector3 pos, Vector3 lookAt, float fov = 55)
            {
                gate.Clip(w.cue == (int)Cue.Exit ? 1 : 0);
                stage.preview.Show(false, null);
                stage.Apply(w, 0.016f); stage.Apply(w, 0.016f);
                cam.cullingMask = 1 << Realm.ScreenLayer; cam.ResetProjectionMatrix(); cam.fieldOfView = fov;
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos));
                Shot(cam, rt, name);
            }
            void Room(string name, GateWire w, Vector3 pos, Vector3 lookAt, float fov = 70)
            {
                gate.Clip(-1);
                stage.preview.Show(true, picture);
                stage.Apply(w, 0.016f); stage.Apply(w, 0.016f);
                cam.cullingMask = 1 << Realm.RoomLayer; cam.ResetProjectionMatrix(); cam.fieldOfView = fov;
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(lookAt - pos));
                Shot(cam, rt, name);
            }

            bool Want(string n) => only.Length == 0 || only.Contains(n);
            Vector3 eye = Layout.ExploreStart;
            if (crawlInspection)
            {
                var w = Wire(1, View.Window);
                w.lockTrial = true; w.cue = (int)Cue.Exit; w.cueEntity = Subject.Watcher;
                w.entities[Subject.Watcher].place = (int)Place.Crossing;
                // Isolate the posed rig for inspection. The presentation still uses the physical display.
                gate.frame.Find("Glass damage/Monitor occluder").GetComponent<Renderer>().enabled = false;
                data.renderPostProcessing = false;
                cam.backgroundColor = new Color(.40f,.40f,.40f);
                cam.cullingMask = 1 << Realm.RoomLayer;
                cam.orthographic = true; cam.orthographicSize = 1.08f;
                Vector3 at = new Vector3(0,-.42f,.65f);
                cam.transform.SetPositionAndRotation(at + new Vector3(2.6f,.60f,-1.65f),
                    Quaternion.LookRotation(new Vector3(-2.6f,-.60f,1.65f)));
                for (int i = 0; i <= 10; i++)
                {
                    w.cueTime = WatcherActor.CrawlLength * i / 10f;
                    stage.Apply(w, 1f/60); gate.Clip(0);
                    Shot(cam, rt, "interview-crawl-" + i.ToString("D2"));
                }
            }
            if (only == "portrait")
            {
                var w = Wire(1, View.Window);
                w.time = 9f; w.lockTrial = true; w.lean = 0.075f;
                w.eye = sim.seat + Vector3.right * w.lean;
                w.observed = true;
                for (int i = 0; i < 60; i++) stage.Apply(w, 1f / 60);
                gate.Clip(0);
                cam.cullingMask = 1 << Realm.ScreenLayer;
                gate.Project(cam, w.eye);
                Shot(cam, rt, "portrait-observed");
                w.observed = false; stage.Apply(w, 1f / 60);
                Shot(cam, rt, "portrait-neutral");
            }
            if (Want("c1"))
            {
                var w = Wire(0, View.Explore);
                Screen("c1-gargoyle-0", w, eye, GargoyleActor.Focus(w));
                w.entities[0].pose = 1; w.observed = true; w.glyph = 0; Screen("c1-gargoyle-1", w, eye + new Vector3(0.3f, 0, 0.9f), GargoyleActor.Focus(w));
                w.entities[0].pose = 3; Screen("c1-gargoyle-3", w, eye, GargoyleActor.Focus(w));
            }
            if (Want("cal"))
            {
                // evenly lit technical views of the escape, with the desk and the monitor, to tune the poses
                StageView.SteadyLight = true;
                var sun = new GameObject("Calibration light").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 5.5f; sun.transform.rotation = Quaternion.Euler(35, 200, 0); sun.shadows = LightShadows.None;
                sun.renderingLayerMask = -1;
                var w = Wire(1, View.Window);
                var times = new System.Collections.Generic.List<float>();
                string span = Environment.GetEnvironmentVariable("GATE_TIMES") ?? "";
                if (span.Length > 0) foreach (string part in span.Split(',')) times.Add(float.Parse(part, System.Globalization.CultureInfo.InvariantCulture));
                else times.AddRange(new[] { 0.75f, 1.45f, 2.35f, 3.25f, 3.95f, 4.75f, 5.65f, 6.6f, 7.5f, 8.6f });
                foreach (float t in times)
                {
                    w.cue = (int)Cue.Exit; w.cueEntity = 1; w.cueTime = t; w.entities[1].place = (int)Place.Crossing;
                    gate.Clip(0); stage.preview.Show(true, picture); stage.Apply(w, 0.016f); stage.Apply(w, 0.016f);
                    cam.cullingMask = (1 << Realm.ScreenLayer) | (1 << Realm.RoomLayer); cam.ResetProjectionMatrix(); cam.fieldOfView = 50;
                    Vector3 from = new Vector3(1.7f, 0.15f, 0.05f), at = new Vector3(0, -0.3f, 0.1f);
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    Shot(cam, rt, "cal-side-" + t.ToString("0.00"));
                    from = new Vector3(0.35f, 0.5f, -1.45f); at = new Vector3(0, -0.15f, 0.1f);
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    Shot(cam, rt, "cal-front-" + t.ToString("0.00"));
                    // what the person in the chair sees
                    cam.fieldOfView = 68; from = sim.eye; at = new Vector3(0, -0.06f, 0);
                    cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                    Shot(cam, rt, "cal-seat-" + t.ToString("0.00"));
                }
                UnityEngine.Object.DestroyImmediate(sun.gameObject);
                StageView.SteadyLight = false;
            }
            if (Want("c2"))
            {
                var w = Wire(1, View.Window);
                w.lockTrial = true;
                Screen("c2-watcher-seated", w, new Vector3(0, 0.07f, -0.1f), WatcherActor.Focus(w), 40);
                Screen("c2-watcher-close", w, new Vector3(0.25f, 0.0f, 0.9f), WatcherActor.Focus(w), 35);
                w.lean = 0.07f; w.eye = sim.eye + new Vector3(0.07f, 0, 0); Screen("c2-watcher-side", w, new Vector3(1.1f, 0.05f, 1.2f), WatcherActor.Focus(w), 35);
                foreach (float t in new[] { 1.45f, 2.6f, 3.95f, 4.75f, 5.65f })
                {
                    w.cue = (int)Cue.Exit; w.cueEntity = 1; w.cueTime = t; w.entities[1].place = (int)Place.Crossing;
                    Screen("c2-exit-" + t.ToString("0.00"), w, new Vector3(0, 0.07f, -0.66f), new Vector3(0, 0, 0.5f), 38);
                }
            }
            if (Want("eyes"))
            {
                Shader.SetGlobalFloat("_EyeDebug", only.Contains("eyesdbg") ? 1f : 0f);
                // the camera is the viewer: wherever it stands, he must be looking into it
                foreach (var at in new[] { new Vector3(0, 0, -0.6f), new Vector3(-0.35f, 0.05f, -0.5f), new Vector3(0.4f, -0.15f, -0.45f), new Vector3(0, 0.3f, -0.4f) })
                {
                    var w = Wire(1, View.Window); w.eye = at; w.time = 1.0f; w.lockTrial = true;
                    for (int i = 0; i < 90; i++) stage.Apply(w, 0.033f);
                    EyeRig.Debug = true; stage.Apply(w, 0.033f); EyeRig.Debug = false;
                    Vector3 face = WatcherActor.Focus(w) + Vector3.down * 0.016f;
                    Vector3 from = face + (at - face).normalized * 0.55f;
                    Screen("eyes-" + at.x.ToString("0.00") + "_" + at.y.ToString("0.00"), w, from, face, 30);
                }
                {
                    // the viewer is off to one side while this camera stays in front: the gaze must leave the lens
                    var w = Wire(1, View.Window); w.eye = new Vector3(-0.5f, 0.1f, -0.5f); w.time = 1.0f; w.lockTrial = true;
                    for (int i = 0; i < 90; i++) stage.Apply(w, 0.033f);
                    Vector3 face = WatcherActor.Focus(w) + Vector3.down * 0.016f;
                    Screen("eyes-away", w, face + new Vector3(0, 0, -0.55f), face, 30);
                    Screen("eyes-wide", w, new Vector3(0, 0, -0.6f), face, 30);
                }
            }
            if (Want("rooms"))
            {
                // every cell evenly lit and wide, to check that each prop stands the way it should
                StageView.SteadyLight = true;
                var sun = new GameObject("Calibration light").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 4.5f; sun.transform.rotation = Quaternion.Euler(50, 160, 0); sun.shadows = LightShadows.None; sun.renderingLayerMask = -1;
                for (int cell = 0; cell < Subject.Count; cell++)
                {
                    var w = Wire(cell, cell == 0 || cell == 2 ? View.Explore : View.Window);
                    Screen("rooms-" + cell + "-a", w, new Vector3(-1.9f, 0.9f, 0.3f), new Vector3(0.6f, -0.5f, 4.0f), 78);
                    Screen("rooms-" + cell + "-b", w, new Vector3(1.9f, 0.9f, 0.3f), new Vector3(-0.6f, -0.5f, 4.0f), 78);
                }
                var rw = Wire(1, View.Window);
                Room("rooms-preview", rw, new Vector3(1.6f, 0.9f, -3.2f), new Vector3(-0.3f, -0.4f, -0.8f), 70);
                UnityEngine.Object.DestroyImmediate(sun.gameObject);
                StageView.SteadyLight = false;
            }
            if (Want("props"))
            {
                // every scanned prop as Unity holds it, to compare against the size of its source
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/BlackGate/Art/Props" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var go = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    var pb = new Bounds(); bool had = false;
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!had) { pb = r.bounds; had = true; } else pb.Encapsulate(r.bounds); }
                    Debug.Log("PROPSIZE " + System.IO.Path.GetFileNameWithoutExtension(path) + " " + pb.size.x.ToString("F3") + " " + pb.size.y.ToString("F3") + " " + pb.size.z.ToString("F3") + " min " + pb.min.ToString("F3") + " rot " + go.transform.eulerAngles.ToString("F0") + " child " + (go.transform.childCount > 0 ? go.transform.GetChild(0).localEulerAngles.ToString("F0") : "-"));
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            if (Want("chair"))
            {
                // the seated man and his chair, evenly lit, from the side, the front and three-quarters
                StageView.SteadyLight = true;
                var sun = new GameObject("Calibration light").AddComponent<Light>();
                sun.type = LightType.Directional; sun.intensity = 4.5f; sun.transform.rotation = Quaternion.Euler(35, 150, 0); sun.shadows = LightShadows.None; sun.renderingLayerMask = -1;
                var w = Wire(1, View.Window);
                for (int i = 0; i < 30; i++) stage.Apply(w, 0.033f);
                var b = new Bounds(); bool any = false;
                foreach (var r in stage.cells.chair.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); Debug.Log("CHAIR part " + r.name + " " + r.bounds.min.ToString("F3") + " " + r.bounds.max.ToString("F3")); }
                Debug.Log("CHAIR bounds min " + b.min.ToString("F3") + " max " + b.max.ToString("F3") + " size " + b.size.ToString("F3") + " floor " + Realm.FloorY + " chair " + Layout.Chair.ToString("F3"));
                Vector3 c = Layout.Chair + new Vector3(0, 0.78f, 0);
                Screen("chair-side", w, c + new Vector3(2.85f, 0.1f, 0), c, 36);
                Screen("chair-front", w, c + new Vector3(0, 0.1f, -1.9f), c, 46);
                Screen("chair-quarter", w, c + new Vector3(1.52f, 0.45f, -1.83f), c, 44);
                UnityEngine.Object.DestroyImmediate(sun.gameObject);
                StageView.SteadyLight = false;
            }
            if (Want("c3"))
            {
                var w = Wire(2, View.Explore);
                Screen("c3-void", w, eye, Layout.Plate + Vector3.up * 0.6f);
            }
            if (Want("room"))
            {
                var w = Wire(1, View.Window);
                foreach (float t in new[] { 3.95f, 4.75f, 5.65f, 6.6f, 9.0f })
                {
                    w.cue = (int)Cue.Exit; w.cueEntity = 1; w.cueTime = t; w.entities[1].place = (int)Place.Crossing;
                    Room("room-exit-" + t.ToString("0.00"), w, sim.eye + new Vector3(0.1f, 0.1f, -0.3f), new Vector3(0, -0.08f, 0), 72);
                }
                w = Wire(0, View.Explore); w.entities[0].place = (int)Place.Room; w.entities[0].pose = 2;
                Room("room-gargoyle", w, sim.eye, GargoyleActor.Focus(w), 60);
                w = Wire(2, View.Explore); w.entities[2].place = (int)Place.Room;
                w.entities[2].pose = 1; w.entities[2].poseTime = 4; Room("room-crawler-peek", w, sim.eye + new Vector3(0, 0.05f, -0.3f), CrawlerActor.Focus(w), 60);
                w.entities[2].pose = 2; w.entities[2].poseTime = 3; Room("room-crawler-wall", w, sim.eye, CrawlerActor.Focus(w), 60);
                w.entities[2].pose = 3; w.entities[2].poseTime = 5; Room("room-crawler-ceiling", w, sim.eye + new Vector3(0, -0.2f, -0.3f), CrawlerActor.Focus(w), 75);
                w.entities[2].pose = 4; Room("room-crawler-landed", w, sim.eye, CrawlerActor.Focus(w), 60);
            }
            cam.targetTexture = null; rt.Release();
            Debug.Log("LOOKDEV DONE");
        }
    }
}
