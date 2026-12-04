using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BlackGate
{
    /// <summary>
    /// "BlackGate.exe -gate-rehearsal": plays the whole session from the cipher to the ending with the simulated
    /// head, through the same rule code a player drives, checks every state change on the way and writes
    /// screenshots and frame timing to QA/. It never touches the player's save. This verifies the PC half and the
    /// room preview only; it says nothing about a real headset.
    /// </summary>
    public partial class BlackGateGame
    {
        string Evidence => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../QA/" + evidenceFolder));
        readonly List<float> frameSamples = new List<float>();
        bool sampling;

        void LateUpdate() { if (rehearsal && sampling) frameSamples.Add(Time.unscaledDeltaTime * 1000f); }

        IEnumerator Capture(string label)
        {
            Directory.CreateDirectory(Evidence);
            yield return new WaitForEndOfFrame();
#if UNITY_STANDALONE_WIN
            // A hidden Windows presentation window can have a black swap chain even
            // when the game and UI are rendering. Capture the actual game camera.
            Camera shown=roomView ? roomCam : pcCam;
            if(roomView) pcCam.Render();
            var previous=shown.targetTexture;
            var active=RenderTexture.active;
            var frame=RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var image=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);
            try
            {
                shown.targetTexture=frame; shown.Render(); RenderTexture.active=frame;
                image.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0,false); image.Apply(false);
            }
            finally
            {
                shown.targetTexture=previous; RenderTexture.active=active; RenderTexture.ReleaseTemporary(frame);
            }
#else
            var image = ScreenCapture.CaptureScreenshotAsTexture();
#endif
            File.WriteAllBytes(Path.Combine(Evidence, label + ".png"), image.EncodeToPNG());
            Destroy(image);
        }

        void Require(bool check, string reason)
        {
            if (check) return;
            Debug.LogError("GATE REHEARSAL FAILED: " + reason);
            File.WriteAllText(Path.Combine(Evidence, "FAILED.txt"), reason + "\n" + DebugLine);
            Application.Quit(3);
            throw new InvalidOperationException(reason);
        }

        IEnumerator Until(Func<bool> condition, string reason, float limit = 25f)
        {
            float end = Time.realtimeSinceStartup + limit;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Require(condition(), reason);
        }

        void SimLook(Vector3 point)
        {
            Vector3 a = Quaternion.LookRotation(point - sim.eye).eulerAngles;
            simYaw = Mathf.DeltaAngle(0, a.y); simPitch = Mathf.DeltaAngle(0, a.x);
            sim.forward = (point - sim.eye).normalized;
        }

        IEnumerator Click(Vector2 screen)
        {
            var mouse = Mouse.current;
            if (mouse == null) yield break;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }.WithButton(MouseButton.Left));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen });
            yield return null; yield return null;
        }

        IEnumerator Rehearse()
        {
            if (Directory.Exists(Evidence)) foreach (var f in Directory.GetFiles(Evidence)) File.Delete(f);
            Directory.CreateDirectory(Evidence);
            yield return new WaitForSeconds(4.5f);
            sampling = true;
            Require(s.page == Page.Cipher && s.history.Count >= 2, "boot dialogue");
            yield return Capture("01-cipher");

            // ---- the cipher: wrong ring set is refused, right one cracks the glass
            EstablishLink(); Require(s.cue == Cue.None, "mismatched rings must not open the link");
            for (int i = 0; i < 3; i++) while (!RingAligned(i)) TurnRing(i, 1);
            yield return new WaitForSeconds(0.4f);
            yield return Capture("02-cipher-aligned");
            // the real pointer path: a synthetic mouse click on the ESTABLISH LINK button
            var button = ui.LinkButtonCentre;
            yield return Click(button);
            if (s.cue != Cue.Fracture) { Debug.LogWarning("GATE REHEARSAL: synthetic click did not reach the site, calling the action directly"); File.WriteAllText(Path.Combine(Evidence, "pointer-not-verified.txt"), button.ToString()); EstablishLink(); }
            else File.WriteAllText(Path.Combine(Evidence, "pointer-verified.txt"), "A synthetic mouse click on ESTABLISH LINK started the handshake.");
            Require(s.cue == Cue.Fracture, "handshake");
            EstablishLink();                                                   // a second press must not restart it
            yield return new WaitForSeconds(1.9f);
            yield return Capture("03-fracture");
            yield return Until(() => s.page == Page.Network, "fracture ends on the network");
            Require(s.crack > 0.3f && s.crack < 0.5f, "intro crack is partial");
            yield return new WaitForSeconds(1.2f);
            yield return Capture("04-network");

            // ---- NODE_01
            Open(1); Require(transition <= 0, "locked node must not open");
            Open(0); Open(0);                                                   // double click
            yield return new WaitForSeconds(0.7f);
            yield return Capture("05-unfold");
            yield return Until(() => s.page == Page.Cell && s.active == 0, "enter NODE_01");
            yield return Until(() => gaze.seen && gaze.held > 1.2f, "statue observed");
            yield return Capture("06-gargoyle");
            int version = s.version;
            TickFlow(0, true); Require(C.puzzleState == 1, "first mark recorded");
            // turning the game camera breaks observation
            yaw = 150; yield return Until(() => C.pose == 1, "PC camera turn lets it move");
            Require(C.learned, "rule learned");
            yaw = 0; yield return Until(() => gaze.seen && gaze.held > 1f, "observed again");
            yield return Capture("07-gargoyle-turned");
            TickFlow(0, true); Require(C.puzzleState == 2, "second mark recorded");
            // tracking loss freezes everything and is not a look-away
            sim.tracked = false; float frozenAt = s.time; int frozenPose = C.pose; simYaw = 170;
            yield return new WaitForSeconds(1.2f);
            Require(Mathf.Approximately(s.time, frozenAt) && C.pose == frozenPose, "tracking loss pauses and does not count as looking away");
            yield return Capture("08-tracking-lost");
            SimCentre(); sim.tracked = true;
            yield return Until(() => gaze.seen, "tracking back");
            // turning the real head breaks observation too, twice more, and then it is in the room
            simYaw = 120; yield return Until(() => C.pose == 2, "head turn lets it move");
            SimCentre(); yield return Until(() => gaze.seen, "observed");
            yield return Capture("09-gargoyle-down");
            simYaw = 120; yield return Until(() => C.pose == 3, "closer");
            SimCentre(); yield return Until(() => gaze.seen, "observed");
            yield return Capture("10-gargoyle-at-glass");
            simYaw = 120; yield return Until(() => C.entityLocation == Place.Room, "statue leaves the picture");
            Require(!C.Verified && C.containmentState == Seal.Breached && C.displayedStatus == "status.observing", "escape is not verification");
            yield return Until(() => s.cue == Cue.None, "invade cue ends");
            SimCentre(); yield return new WaitForSeconds(0.6f);
            yield return Capture("11-empty-plinth");
            roomView = true; SimLook(GargoyleActor.Focus(Snapshot()));
            yield return Until(() => gaze.seen && gaze.held > 1f, "statue watched in the room");
            yield return Capture("12-room-gargoyle");
            TickFlow(0, true);
            Require(C.Verified && C.entityLocation == Place.Room && C.threat == Threat.Dormant, "third mark recorded on the statue in the room");
            roomView = false; SimCentre();
            Leave(); Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            yield return new WaitForSeconds(0.8f);
            yield return Capture("13-network-inverted");

            // ---- BLOCK_7A
            Open(1);
            yield return Until(() => s.page == Page.Cell && s.active == 1, "enter BLOCK_7A");
            yield return new WaitForSeconds(2.2f);
            yield return Capture("14-watcher");
            Require(Answer("HOOK EYE") == false, "answer refused before both marks are read");
            sim.eye.x = sim.seat.x - 0.085f; yield return Until(() => (C.clues & 1) != 0, "left mark read");
            yield return Capture("15-watcher-left");
            sim.eye.x = sim.seat.x + 0.085f; yield return Until(() => C.clues == 3, "right mark read");
            yield return new WaitForSeconds(1.0f);
            yield return Capture("16-watcher-right");
            Require(Answer("EYE HOOK") == false && !C.Verified && s.cue == Cue.None, "wrong order refused");
            sim.eye.x = sim.seat.x;
            Require(Answer("HOOK EYE") && C.Verified, "right order accepted");
            Require(s.cue == Cue.Exit && C.entityLocation == Place.Crossing && C.displayedStatus == "status.verified", "verified and crossing are separate states");
            int exitVersion = s.version; Answer("HOOK EYE"); Require(s.cue == Cue.Exit && s.cueTime < 0.2f, "duplicate answer does not restart the escape");
            foreach (float t in new[] { 1.2f, 2.45f, 3.3f, 4.2f, 5.0f, 5.9f })
            {
                yield return Until(() => s.cueTime >= t, "exit timeline");
                yield return Capture("17-exit-pc-" + t.ToString("0.0"));
            }
            roomView = true;
            foreach (float t in new[] { 6.5f, 7.4f, 8.6f })
            {
                yield return Until(() => s.cueTime >= t || s.cue == Cue.None, "exit timeline");
                yield return Capture("18-exit-room-" + t.ToString("0.0"));
            }
            yield return Until(() => s.cue == Cue.None, "exit ends");
            Require(C.entityLocation == Place.Room && s.crack >= 1 && s.blood >= 1, "he is in the room and the glass is broken");
            SimLook(WatcherActor.Focus(Snapshot())); yield return new WaitForSeconds(1.0f);
            yield return Capture("19-room-watcher");
            roomView = false; SimCentre();
            yield return new WaitForSeconds(0.8f);
            yield return Capture("20-empty-chair");
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");

            // ---- HASH_FRAGMENT
            Open(2);
            yield return Until(() => s.page == Page.Cell && s.active == 2, "enter HASH_FRAGMENT");
            yield return new WaitForSeconds(1.5f);
            yield return Capture("21-void");
            TickFlow(0, true); Require(C.entityLocation == Place.Prison, "the plate is out of reach from the door");
            walk = new Vector3(Layout.Plate.x, walk.y, Layout.Plate.z - 1.1f); pitch = 38;
            yield return null; yield return null;
            TickFlow(0, true); Require(C.entityLocation == Place.Room && C.pose == 1, "the trail starts");
            roomView = true;
            for (int site = 1; site <= 3; site++)
            {
                int wanted = site;
                yield return Until(() => C.pose == wanted, "site " + site);
                TickFlow(0, true); Require(C.puzzleState == site - 1, "a site cannot be recorded without looking at it");
                yield return new WaitForSeconds(site == 3 ? 4.7f : 3.0f);
                SimLook(CrawlerActor.Focus(Snapshot()));
                yield return Until(() => gaze.seen, "site " + site + " watched");
                yield return Capture("22-crawler-site-" + site);
                TickFlow(0, true);
                Require(C.puzzleState == site, "site " + site + " recorded");
                if (site < 3) SimCentre();
            }
            Require(C.Verified && s.cue == Cue.Drop, "third site starts the drop");
            yield return Until(() => s.cueTime > 0.8f, "falling"); yield return Capture("23-drop");
            yield return Until(() => s.cue == Cue.None, "landed");
            SimLook(CrawlerActor.Focus(Snapshot())); yield return new WaitForSeconds(0.8f);
            yield return Capture("24-crawler-landed");
            Require(s.cells[0].entityLocation == Place.Room && s.cells[1].entityLocation == Place.Room && s.cells[2].entityLocation == Place.Room, "first three out");
            roomView = false; SimCentre();
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            OpenReverse(); Require(transition <= 0, "reverse stays locked until all five records are in");

            // ---- MIRROR_1F: it copies the real head, so each mark is recorded by turning your own head away
            Open(3);
            yield return Until(() => s.page == Page.Cell && s.active == 3, "enter MIRROR_1F");
            yield return new WaitForSeconds(1.6f);
            yield return Capture("25a-imitator");
            for (int mark = 0; mark < 3; mark++)
            {
                int wanted = mark + 1;
                Vector3 d = (ImitatorActor.Mark(mark) - ImitatorActor.HeadPoint).normalized;
                SimLook(sim.eye + new Vector3(d.x, d.y, -d.z) * 2f);
                yield return new WaitForSeconds(0.45f);
                if (mark == 0) yield return Capture("25b-imitator-turned");
                yield return Until(() => C.puzzleState >= wanted, "mark " + wanted + " recorded by making it look");
            }
            Require(C.Verified && s.cue == Cue.Mirror && C.entityLocation == Place.Crossing, "the copy steps out after the third mark");
            SimCentre();
            yield return Until(() => s.cueTime > 0.75f, "it stands"); yield return Capture("25c-imitator-stands");
            yield return Until(() => s.cueTime > 2.0f, "it comes to the glass"); yield return Capture("25c2-imitator-at-glass");
            yield return Until(() => s.cue == Cue.None, "mirror cue ends");
            Require(C.entityLocation == Place.Room, "it is in the room");
            roomView = true; SimLook(ImitatorActor.Focus(Snapshot()));
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25d-room-imitator");
            roomView = false; SimCentre();
            yield return new WaitForSeconds(0.5f);
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");

            // ---- VOID_C4: the only light is the controller, shining through the glass
            Open(4);
            yield return Until(() => s.page == Page.Cell && s.active == 4, "enter VOID_C4");
            simAimSet = true; simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(1.6f);
            yield return Capture("25e-unlit-torch");
            simAim = UnlitActor.Mark(0);
            yield return Until(() => C.puzzleState >= 1, "first painted mark lit and recorded");
            yield return Capture("25f-unlit-mark");
            yield return Until(() => C.pose >= 1, "it walks while the light is elsewhere", 12f);
            Require(C.learned, "rule learned");
            simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(0.8f);
            yield return Capture("25g-unlit-closer");
            int heldPose = C.pose;
            yield return new WaitForSeconds(3.6f);
            Require(C.pose == heldPose, "light holds it where it stands");
            simAim = UnlitActor.Mark(1);
            yield return Until(() => C.puzzleState >= 2, "second mark");
            simAim = UnlitActor.Mark(2);
            yield return Until(() => C.puzzleState >= 3, "third mark");
            Require(C.Verified && s.cue == Cue.Blackout, "the light fails after the third mark");
            yield return Until(() => s.cueTime > 1.7f, "dark"); yield return Capture("25h-blackout-pc");
            yield return Until(() => s.cue == Cue.None, "blackout ends");
            Require(C.entityLocation == Place.Room && C.threat == Threat.Active && RoomDark > 0.9f && !s.AllInRoom == false, "it is loose in a dark room");
            roomView = true; SimLook(UnlitActor.Focus(Snapshot()));
            simAim = new Vector3(0, 0, 0.5f);
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25i-room-dark");
            simAim = UnlitActor.Focus(Snapshot());
            yield return new WaitForSeconds(0.9f);
            yield return Capture("25j-room-unlit-found");
            yield return Until(() => C.threat == Threat.Dormant, "held in the light until it stops");
            Require(s.AllVerified && s.AllInRoom && s.narrativePhase >= 5 && RoomDark < 0.1f, "all five out, the room has its light back");
            simAimSet = false; roomView = false; SimCentre();
            yield return new WaitForSeconds(0.6f);
            Leave();
            yield return Until(() => s.page == Page.Network, "back on the network");
            yield return new WaitForSeconds(1.0f);
            yield return Capture("25-network-all-inverted");

            // ---- save and restore in the middle of things
            string snapshot = JsonUtility.ToJson(s);
            var restored = JsonUtility.FromJson<Session>(snapshot);
            Require(restored.cells[1].entityLocation == Place.Room && restored.cells[1].displayedStatus == "status.verified" && restored.history.Count == s.history.Count && restored.version == s.version, "session survives a save");

            // ---- the way back
            OpenReverse();
            yield return Until(() => s.page == Page.Reverse, "reverse route open");
            roomView = true; SimCentre();
            yield return Capture("26-reverse-gargoyle");
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 0, "statue takes the interval");
            yield return Until(() => s.cue == Cue.None && s.cells[0].containmentState == Seal.Restored, "statue sealed");
            Require(s.cells[0].entityLocation == Place.Prison && s.reverseIndex == 1, "statue back in its cell");
            SimLook(WatcherActor.Focus(Snapshot()));
            yield return Until(() => gaze.seen, "eye contact");
            TickFlow(0, true); Require(s.cells[1].hooked, "his attention is caught");
            SimCentre();
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 1, "he follows the look into the glass");
            yield return Until(() => s.cueTime > 2.0f, "returning"); yield return Capture("27-reverse-watcher-room");
            roomView = false;
            yield return Until(() => s.cueTime > 5.2f, "returning"); yield return Capture("28-reverse-watcher-pc");
            yield return Until(() => s.cue == Cue.None && s.cells[1].containmentState == Seal.Restored, "he is sealed");
            roomView = true; SimLook(CrawlerActor.Focus(Snapshot()));
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 2, "the crawler runs from the stare");
            yield return Until(() => s.cueTime > 2.4f, "returning"); yield return Capture("29-reverse-crawler");
            yield return Until(() => s.cue == Cue.None && s.cells[2].containmentState == Seal.Restored, "the crawler is sealed");
            // the Imitator does what you do: lean into the glass
            SimCentre(); sim.eye = sim.seat + new Vector3(0, 0, 0.11f);
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 3, "the copy follows the lean");
            sim.eye = sim.seat;
            yield return Until(() => s.cueTime > 3.4f, "returning"); yield return Capture("29a-reverse-imitator");
            yield return Until(() => s.cue == Cue.None && s.cells[3].containmentState == Seal.Restored, "the copy is sealed");
            // the Unlit cannot stand in light
            Require(RoomDark > 0.5f && TorchLit, "the room dims and the torch is lit for the last route");
            simAimSet = true; simAim = UnlitActor.Focus(Snapshot()); SimLook(simAim);
            yield return new WaitForSeconds(1.0f); yield return Capture("29b-reverse-unlit");
            yield return Until(() => s.cue == Cue.Return && s.cueEntity == 4, "it runs from the light");
            yield return Until(() => s.page == Page.Result, "ending");
            simAimSet = false;
            Require(s.AllRestored && s.crack == 0 && Array.TrueForAll(s.cells, c => c.entityLocation == Place.Prison), "everything sealed, the room is clear");
            roomView = false; SimCentre();
            yield return new WaitForSeconds(2.5f);
            yield return Capture("30-result");
            sampling = false;

            // ---- restart leaves nothing behind
            Restart();
            yield return new WaitForSeconds(0.5f);
            Require(s.page == Page.Cipher && s.cue == Cue.None && s.history.Count <= 2 && !s.AnyInRoom && s.cells.Length == Subject.Count, "restart is clean");

            frameSamples.Sort();
            float sum = 0; foreach (float ms in frameSamples) sum += ms;
            int n = Mathf.Max(1, frameSamples.Count);
            File.WriteAllText(Path.Combine(Evidence, "timing.txt"),
                "PC walkthrough with simulated head (includes screenshot stalls). vSync " + QualitySettings.vSyncCount + ", cap " + Application.targetFrameRate + "\n" +
                SystemInfo.graphicsDeviceName + " / " + Screen.width + "x" + Screen.height + " / " + SystemInfo.graphicsDeviceType + "\n" +
                "frames " + frameSamples.Count + ", mean " + (sum / n).ToString("F2") + " ms, median " + frameSamples[n / 2].ToString("F2") + " ms, p95 " + frameSamples[(int)(n * 0.95f)].ToString("F2") + " ms, p99 " + frameSamples[(int)(n * 0.99f)].ToString("F2") + " ms\n");
            File.WriteAllText(Path.Combine(Evidence, "PASSED.txt"), DateTime.Now.ToString("s"));
            Debug.Log("GATE REHEARSAL PASSED");
            Application.Quit();
        }
    }
}
