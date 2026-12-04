using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BlackGate.EditorTools
{
    public static class GateContactCheck
    {
        [MenuItem("Black Gate/Check finger contacts and landing")]
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sample = HeadSample.Simulated();
            var w = new GateWire { cell = 1, view = (int)View.Window, cue = (int)Cue.Exit, cueEntity = 1,
                size = sample.size, eye = sample.eye, desk = sample.desk, seat = sample.seat,
                watch = sample.watch, ceiling = sample.ceiling, landing = sample.landing, time = 8 };
            w.entities[1].place = (int)Place.Crossing;
            var frame = new GameObject("PC reference").transform;
            var f = new StageFrame { wire = w, gate = frame, dt = 1f / 120 };
            var pc = new Kit(AssetDatabase.LoadAssetAtPath<GateCatalog>(GateAssets.PcCatalog));
            var mobile = new Kit(AssetDatabase.LoadAssetAtPath<GateCatalog>(GateAssets.QuestCatalog));
            var watcher = new WatcherActor(pc, frame, false);
            var other = new GameObject("Headset reference").transform;
            var remote = new WatcherActor(mobile, other, true);
            CheckFaceShapes(frame);
            CheckFaceShapes(other);
            var native = SkinnedBones(frame); var lod = SkinnedBones(other);
            w.cue = (int)Cue.None; w.entities[1].place = (int)Place.Prison;
            float gazeError = 0;
            foreach (float offset in new[] { -0.18f, 0f, 0.18f })
            {
                w.eye = sample.eye + Vector3.right * offset;
                watcher.Apply(f);
                Vector3 target = f.Eye + f.V(EyeRig.Fixation(w.time));
                foreach (string side in new[] { "Left", "Right" })
                {
                    Transform eye = native["Eye" + side];
                    Transform pupil = eye.Find("Iris" + side);
                    if (!pupil) throw new Exception("Missing photographic pupil marker on " + side);
                    gazeError = Mathf.Max(gazeError, Vector3.Angle(pupil.position - eye.position, target - eye.position));
                }
            }
            w.eye = sample.eye;
            watcher.Apply(f);
            CheckInterviewCrawl(w, f, watcher, remote, frame, native, lod);
            w.watch.x = 1.1f;
            w.size = new Vector2(.48f, .27f);
            w.desk.y = -.31f;
            w.cue = (int)Cue.None; w.entities[1].place = (int)Place.Prison;
            CheckInterviewCrawl(w, f, watcher, remote, frame, native, lod);
            w.watch = sample.watch; w.size = sample.size; w.desk = sample.desk;
            // At the start of the shared cue both sides have the seated pose loaded.
            w.cue = (int)Cue.Exit; w.entities[1].place = (int)Place.Crossing; w.cueTime = 0;
            watcher.Apply(f); remote.Apply(f);
            foreach (var actor in new[] { frame, other })
            {
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
                foreach (string shape in new[] { "SleeveLeft", "SleeveRight", "HemLeft", "HemRight" })
                {
                    int index = skin.sharedMesh.GetBlendShapeIndex(shape);
                    if (index < 0 || skin.GetBlendShapeWeight(index) <= 1)
                        throw new Exception("Seated garment shape inactive: " + shape);
                }
            }
            var chair = pc.Prop(frame, "wheelchair_01", null, Layout.Chair, Quaternion.identity, Realm.ScreenLayer, Realm.ScreenLight, 1.1f);
            var filter = chair.GetComponentInChildren<MeshFilter>();
            var surface = filter.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = filter.sharedMesh;
            Physics.SyncTransforms();
            float leftGap = WristClearance(surface, native["LeftHand"]), rightGap = WristClearance(surface, native["RightHand"]);
            w.cue = (int)Cue.Exit; w.entities[1].place = (int)Place.Crossing;
            float maxDelta = 0, wristError = 0;
            int joints = 0;
            foreach (string side in new[] { "Left", "Right" })
                foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                    for (int j = 1; j <= 3; j++)
                    {
                        string name = side + digit + j;
                        if (!native.ContainsKey(name) || !lod.ContainsKey(name)) throw new Exception("Missing skinned joint " + name);
                        joints++;
                    }
            for (int i = 0; i <= 120; i++)
            {
                w.cueTime = Mathf.Lerp(3.35f, 4.55f, i / 120f);
                watcher.Apply(f); remote.Apply(f);
                foreach (var joint in native)
                    if (lod.TryGetValue(joint.Key, out var match)) maxDelta = Mathf.Max(maxDelta, Vector3.Distance(joint.Value.position, match.position));
                if (w.cueTime >= 3.81f)
                {
                    var target = new Vector3(w.size.x * 0.5f + 0.025f, 0.05f, -0.064f);
                    wristError = Mathf.Max(wristError, Vector3.Distance(native["LeftHand"].position, target));
                    target.x *= -1; target.y = 0;
                    wristError = Mathf.Max(wristError, Vector3.Distance(native["RightHand"].position, target));
                }
            }
            var crawlerFrame = new GameObject("Fall reference").transform;
            // The two palms lock onto opposite edges, then one anchors to the desktop.
            // A through-key in the forward pull must keep moving on both sides of the key.
            var seated = Figure.Seated(Layout.Chair, 0);
            var keys = Figure.ExitKeys(w, 1f, seated, seated, new Vector3(w.watch.x, w.FloorY, w.watch.z));
            Figure.Key At(float t) => Figure.Blend(keys, t, true);
            const float interval = 0.001f;
            float join = 4.55f;
            Vector3 incoming = (At(join).hips - At(join - interval).hips) / interval;
            Vector3 outgoing = (At(join + interval).hips - At(join).hips) / interval;
            if (outgoing.z > -0.1f || Vector3.Distance(incoming, outgoing) > 0.012f)
                throw new Exception("Pelvis stalls or changes velocity at the bezel.");
            bool leftFirst = w.watch.x >= w.seat.x;
            Vector3 DesktopHand(float t) => leftFirst ? At(t).handL : At(t).handR;
            for (int i = 0; i <= 90; i++)
                if (Vector3.Distance(DesktopHand(5.4f + i / 100f), DesktopHand(5.4f)) > 0.0001f)
                    throw new Exception("Desktop hand slides under load.");
            var crawler = new CrawlerActor(pc, crawlerFrame, true);
            var rig = SkinnedBones(crawlerFrame);
            string[] points = { "Hips", "Head", "LeftHand", "RightHand", "LeftFoot", "RightFoot" };
            Vector3[] last = new Vector3[points.Length];
            w.cell = 2; w.cue = (int)Cue.Drop; w.cueEntity = 2;
            w.entities[2].place = (int)Place.Room; w.entities[2].pose = 3; w.entities[2].poseTime = 5;
            float maxStep = 0;
            for (int i = 0; i <= 360; i++)
            {
                w.cueTime = i / 120f; w.time = 12 + w.cueTime;
                crawler.Apply(f);
                for (int j = 0; j < points.Length; j++)
                {
                    var p = rig[points[j]].position;
                    if (i > 0) maxStep = Mathf.Max(maxStep, Vector3.Distance(p, last[j]));
                    last[j] = p;
                }
            }
            string result = $"Maximum pupil angle from fixation at three observer positions {gazeError:F2} degrees; skinned finger joints per LOD {joints}; seated wrist centres above arm pads L {leftGap:F3} m, R {rightGap:F3} m; maximum PC/mobile joint separation {maxDelta:F5} m; bezel wrist target error {wristError:F4} m; largest crawler joint step at 120 Hz {maxStep:F4} m.";
            Debug.Log("BLACK GATE CONTACT " + result);
            Debug.Log($"BLACK GATE PULL forward velocity {outgoing.z:F3} m/s, velocity change at torso crossing {Vector3.Distance(incoming,outgoing):F4} m/s; planted desktop targets passed.");
            if (gazeError > 0.5f || maxDelta > 0.003f || wristError > 0.035f || maxStep > 0.13f)
                throw new Exception("Contact check outside tolerance. " + result);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../QA/LockTrial"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "contacts.txt"), result);
        }

        static void CheckInterviewCrawl(GateWire w, StageFrame f, WatcherActor pc, WatcherActor mr, Transform frame,
            Dictionary<string, Transform> native, Dictionary<string, Transform> lod)
        {
            Vector3 eye = w.eye;
            w.lockTrial = true;
            var skin = frame.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = new Mesh();
            Vector3[] SampleJacket(float offset)
            {
                w.eye = eye + Vector3.right * offset;
                w.lean = offset;
                for (int i = 0; i < 120; i++) pc.Apply(f);
                skin.BakeMesh(mesh);
                return Array.ConvertAll(mesh.vertices, skin.transform.TransformPoint);
            }
            var left = SampleJacket(-.20f);
            Vector3 pivot = native["Head"].position;
            var right = SampleJacket(.20f);
            int count = 0;
            float shift = 0;
            for (int i = 0; i < left.Length; i++)
            {
                Vector3 d = left[i] - pivot;
                if (d.y < -.64f || d.y > -.085f || Mathf.Abs(d.x) > .30f) continue;
                count++;
                shift = Mathf.Max(shift, Vector3.Distance(left[i], right[i]));
            }
            UnityEngine.Object.DestroyImmediate(mesh);
            if (count < 200 || shift > .0015f)
                throw new Exception($"Gaze pulled the garment by {shift:F5} m over {count} sampled vertices.");
            w.eye = eye; w.lean = 0;
            w.cue = (int)Cue.Exit; w.entities[1].place = (int)Place.Crossing;
            float separation = 0, headAt = -1, handAt = -1, hipsAt = -1, feetAt = -1;
            float minEyeGap = 10;
            var previousLeftKnee = native["LeftLeg"].position;
            var previousRightKnee = native["RightLeg"].position;
            string[] passages = { "LeftHand", "RightHand", "Head", "Hips", "LeftFoot", "RightFoot" };
            var previous = new Vector3[passages.Length];
            var through = new bool[passages.Length];
            for (int i = 0; i <= 258; i++)
            {
                float t = w.cueTime = i / 120f;
                pc.Apply(f); mr.Apply(f);
                var leftKnee = native["LeftLeg"].position;
                var rightKnee = native["RightLeg"].position;
                float kneeStep = Mathf.Max(Vector3.Distance(leftKnee, previousLeftKnee),
                    Vector3.Distance(rightKnee, previousRightKnee));
                if (i > 0 && kneeStep > .09f)
                    throw new Exception($"Crawl knee shifted {kneeStep:F3} m within one 120 Hz sample at {t:F3} s.");
                previousLeftKnee = leftKnee; previousRightKnee = rightKnee;
                if (t >= 1.84f && Mathf.Min(leftKnee.y, rightKnee.y) < w.desk.y + .045f)
                    throw new Exception($"Crawl knee penetrated desk at {t:F2} s.");
                for (int j = 0; j < passages.Length; j++)
                {
                    Vector3 point = native[passages[j]].position;
                    if (i > 0 && !through[j] && previous[j].z >= 0 && point.z < 0)
                    {
                        Vector3 hit = Vector3.Lerp(previous[j], point, previous[j].z / (previous[j].z - point.z));
                        Debug.Log($"CRAWL PLANE {passages[j]} at {hit:F3}");
                        if (Mathf.Abs(hit.x) >= w.size.x * .5f || Mathf.Abs(hit.y) >= w.size.y * .5f)
                            throw new Exception($"Crawl {passages[j]} crossed outside the calibrated picture at {hit:F3}.");
                        through[j] = true;
                    }
                    previous[j] = point;
                }
                foreach (var joint in native)
                    if (lod.TryGetValue(joint.Key, out var b))
                        separation = Mathf.Max(separation, Vector3.Distance(joint.Value.position, b.position));
                if (handAt < 0 && Mathf.Min(native["LeftHand"].position.z, native["RightHand"].position.z) < 0) handAt = t;
                if (headAt < 0 && native["Head"].position.z < 0) headAt = t;
                if (hipsAt < 0 && native["Hips"].position.z < 0) hipsAt = t;
                if (feetAt < 0 && Mathf.Max(native["LeftFoot"].position.z, native["RightFoot"].position.z) < 0) feetAt = t;
                minEyeGap = Mathf.Min(minEyeGap, Vector3.Distance(native["Head"].position, w.eye));
            }
            Debug.Log($"INTERVIEW CRAWL first hand {handAt:F2}, head {headAt:F2}, hips {hipsAt:F2}, feet {feetAt:F2}s; rig separation {separation:F5} m, head clearance {minEyeGap:F3} m, lateral gaze jacket displacement {shift:F5} m ({count} vertices).");
            if (!(handAt > 0 && headAt > handAt && hipsAt > headAt && feetAt > hipsAt && feetAt <= WatcherActor.CrawlLength)
                || !Array.TrueForAll(through, crossed => crossed) || separation > .003f || minEyeGap < .23f)
                throw new Exception("Crawl must clear the glass in order, in sync and clear of the surveyed viewer.");
            Vector3 exitHips = lod["Hips"].position;
            w.cue = (int)Cue.None; w.entities[1].place = (int)Place.Room;
            mr.Apply(f);
            if (Vector3.Distance(exitHips, lod["Hips"].position) > .001f)
                throw new Exception("Crawl end pose changed on arrival.");
            w.lockTrial = false; w.cueTime = 0;
        }

        static void CheckFaceShapes(Transform root)
        {
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh mesh = skin.sharedMesh;
                if (mesh.blendShapeCount == 0) continue;
                var positionDeltas = new Vector3[mesh.vertexCount];
                var normalDeltas = new Vector3[mesh.vertexCount];
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    mesh.GetBlendShapeFrameVertices(i, 0, positionDeltas, normalDeltas, null);
                    if (!Array.Exists(positionDeltas, v => v.sqrMagnitude > 1e-10f)
                        || Array.Exists(normalDeltas, v => v.sqrMagnitude > 0.0001f))
                        throw new Exception("Facial expression must move the skin and preserve the scan normals: " + mesh.GetBlendShapeName(i));
                }
            }
        }

        static float WristClearance(MeshCollider surface, Transform wrist)
        {
            if (!surface.Raycast(new Ray(wrist.position + Vector3.up * 0.15f, Vector3.down), out var hit, 0.4f))
                throw new Exception("No wheelchair arm pad under " + wrist.name);
            float gap = wrist.position.y - hit.point.y;
            if (gap < 0.015f || gap > 0.055f) throw new Exception(wrist.name + " above arm pad by " + gap + " m");
            return gap;
        }

        static Dictionary<string, Transform> SkinnedBones(Transform holder)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var renderer in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var bone in renderer.bones) if (bone) bones[bone.name] = bone;
            return bones;
        }
    }
}
