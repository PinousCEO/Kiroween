using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        IEnumerator LockKey(Key key)
        {
            // Replay a physical key through the normal input update. The desktop keyboard can
            // send a neutral report between queued events when the player takes window focus.
            if (rehearsalKeyboard == null)
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                rehearsalKeyboard = InputSystem.AddDevice<Keyboard>();
            }
            KeyboardState state = new KeyboardState(key);
            bool written = false;
            void WriteBeforeGameUpdate()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                InputState.Change(rehearsalKeyboard, state);
                written = true;
                InputSystem.onAfterUpdate -= WriteBeforeGameUpdate;
            }
            InputSystem.onAfterUpdate += WriteBeforeGameUpdate;
            yield return Until(() => written, "test key down " + key);
            state = new KeyboardState(); written = false;
            InputSystem.onAfterUpdate += WriteBeforeGameUpdate;
            yield return Until(() => written, "test key up " + key);
        }

        IEnumerator EnterTestLock(int cell)
        {
            string id = story.cells[cell].code;
            yield return null; yield return null;
            yield return Click(ui.NodeCentre(id));
            if (!Transitioning) yield return Click(ui.NodeCentre(id));
            yield return Until(() => s.page == Page.Cell && s.active == cell, "enter " + cell);
            if (cell == Subject.Watcher) sim.eye.x = sim.seat.x + 0.075f;
            yield return Until(() => ResponseReady, "observe " + cell);
            if (cell == Subject.Watcher)
            {
                yield return LockKey(Key.Y);
                yield return Until(() => ResponseReady && C.interviewStep == 1, "rescue question");
                yield return LockKey(Key.N);
                yield return Until(() => ResponseReady && C.interviewStep == 2, "witness question");
            }
        }

        IEnumerator TestCrossingPreview()
        {
            yield return new WaitForSeconds(1);
            yield return LockKey(Key.Space);
            yield return Until(() => C.entityLocation == Place.Crossing, "manual crossing");
            yield return LockKey(Key.Space);
            Require(s.events.FindAll(e => e.name == "transfer.started").Count == 1, "one crossing");
            yield return Until(() => C.entityLocation == Place.Room && !Busy, "crossing finished");
            yield return LockKey(Key.R);
            Require(s.page == Page.Cell && C.entityLocation == Place.Prison, "preview resets");
            Debug.Log("MONITOR CROSSING PREVIEW PASSED"); Application.Quit();
        }

        IEnumerator RehearseLocks()
        {
            evidenceFolder = InterviewDemo ? "InterviewDemo" : "LockTrial";
            Directory.CreateDirectory(Evidence);
            foreach (string marker in new[] { "PASSED.txt", "FAILED.txt" })
                File.Delete(Path.Combine(Evidence, marker));
            yield return new WaitForSeconds(2);
            Require(LockTrial && s.page == Page.Cipher, "new lock session");
            yield return Capture("00a-access");
            yield return Click(ui.LinkButtonCentre);
            Require(s.cue == Cue.None && s.page == Page.Cipher, "wrong key keeps access closed");
            for (int i = 0; i < 3; i++)
            {
                for (int turn = 0; turn < 6 && !RingAligned(i); turn++)
                    yield return Click(ui.RotorCentre(i));
                Require(RingAligned(i), "optical dial " + i + " accepts pointer input");
            }
            yield return Click(ui.LinkButtonCentre);
            yield return Until(() => s.cue == Cue.Fracture && s.cueTime >= 1f, "access warning");
            yield return Capture("00a-warning");
            yield return Until(() => s.page == Page.Network, "handshake");
            yield return Until(() => Array.TrueForAll(feeds, t => t && t.IsCreated()), "all observation cameras rendered");
            yield return new WaitForSeconds(2.6f);
            yield return Capture("00b-observation-network");
            var readOnly = story.nodes.Find(n => n.kind == "locked" && n.cell >= 0);
            if (readOnly != null)
            {
                yield return Click(ui.NodeCentre(readOnly.id));
                yield return Click(ui.NodeCentre(readOnly.id));
                Require(!Transitioning && s.page == Page.Network && ui.Selected == readOnly.id, "read-only camera stays on map");
            }
            Require(!Unlocked(Subject.Gargoyle), "second lock starts closed");
            yield return EnterTestLock(Subject.Watcher);
            var count = s.history.Count; Submit("test");
            Require(RelayOffline && count == s.history.Count, "room isolates messenger");
            yield return Capture("01-interview");
            float lookStart = s.time;
            while (s.time - lookStart < 4f)
            {
                sim.eye.x = sim.seat.x + 0.075f - 0.15f * Mathf.Sin((s.time - lookStart) * Mathf.PI * 0.5f);
                yield return null;
            }
            sim.eye.x = sim.seat.x + 0.075f;
            if (InterviewDemo && Arg("-gate-film"))
            {
                motionStep = 1f / 30f;
                StartCoroutine(FilmInterview());
            }
            yield return LockKey(Key.Y);
            yield return Until(() => s.cue == Cue.Exit && s.cueTime >= 0.72f, "confirm starts crawling");
            Require(!C.Verified && C.entityLocation == Place.Crossing, "escape independent of solution");
            Require(AudioListener.pause && sound == null && wire.volume == 0, "silent interview");
            yield return LockKey(Key.V);
            Require(!roomView && !roomCam && stage.preview == null && !pcCam.targetTexture,
                "the physical monitor keeps its inside view throughout the crossing");
            yield return Capture("02-crawl-reach");
            yield return Until(() => s.cueTime >= 1.26f, "torso at the glass");
            yield return Capture("02b-crawl-through");
            yield return Until(() => s.cueTime >= 1.83f, "trailing foot at the glass");
            yield return Capture("02c-crawl-clear");
            yield return Until(() => s.page == Page.Failed, "watcher escapes");
            yield return Until(() => ui.Opacity >= 0.95f, "failure controls visible");
            yield return Capture("02c-disconnected");
            yield return null; yield return Click(ui.ResultButtonCentre);
            Require(s.page == Page.Network, "reconnect button");
            yield return EnterTestLock(Subject.Watcher); yield return null;
            yield return Click(ui.ResponseCentre(1));
            Require(C.Verified && C.containmentState != Seal.Severed && s.cue == Cue.Collapse, "puzzle precedes defeat");
            if (InterviewDemo)
            {
                yield return Until(() => s.page == Page.Result, "interview demo success");
                Require(s.cells[Subject.Watcher].containmentState == Seal.Severed, "watcher disconnected");
                yield return Capture("03-success");
                yield return Click(ui.ResultButtonCentre);
                Require(s.page == Page.Cipher, "demo replay starts at cipher");
                File.WriteAllText(Path.Combine(Evidence, "PASSED.txt"), "Cipher, cue, map, interview, exit, reconnect, successful answer and replay passed on PC with simulated tracking.");
                Debug.Log("INTERVIEW DEMO PASSED"); Application.Quit(); yield break;
            }
            yield return Until(() => s.page == Page.Network, "watcher collapse");
            Require(s.cells[1].entityLocation == Place.Gone && Unlocked(0) && LocksCut == 1, "one route cut");
            yield return new WaitForSeconds(0.8f); yield return Capture("03-map");
            yield return EnterTestLock(Subject.Gargoyle);
            sim.tracked = false; float frozen = s.time; simYaw = 125;
            yield return new WaitForSeconds(0.8f);
            Require(Mathf.Approximately(s.time, frozen) && C.entityLocation == Place.Prison, "lost tracking freezes threat");
            sim.tracked = true; SimCentre();
            yaw = 120; yield return Until(() => s.cue == Cue.Invade, "PC look-away frees statue");
            SimLook(GargoyleActor.Focus(Snapshot()));
            yield return Until(() => s.page == Page.Failed, "behind-the-seat encounter");
            Require(LocksCut == 1, "earlier defeat persists across failure");
            ReconnectLock(); yield return EnterTestLock(Subject.Gargoyle);
            simYaw = 120; yield return Until(() => s.cue == Cue.Invade, "physical look-away frees statue");
            SimLook(GargoyleActor.Focus(Snapshot()));
            yield return Until(() => s.page == Page.Failed, "head turn failure");
            ReconnectLock(); yield return EnterTestLock(Subject.Gargoyle);
            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3 };
            yield return LockKey(keys[(LockSymbol + 1) % 3]); Require(C.puzzleState == 0, "wrong glyph");
            for (int i = 0; i < 3; i++)
            {
                yield return Until(() => ResponseReady, "seal visible " + i);
                if (i == 1) yield return Capture("04-stone-seal");
                yield return LockKey(keys[LockSymbol]);
            }
            yield return Until(() => s.page == Page.Network, "both locks cut");
            var saved = JsonUtility.FromJson<Session>(JsonUtility.ToJson(s));
            Require(saved.cells[0].containmentState == Seal.Severed && saved.cells[1].entityLocation == Place.Gone, "save roundtrip");
            Require(s.events.FindAll(e => e.name == "lock.severed").Count == 2, "one cut per defeated subject");
            yield return null; yield return null; yield return Click(ui.NodeCentre("CORE"));
            if (s.page == Page.Network) yield return Click(ui.NodeCentre("CORE"));
            Require(s.page == Page.Result, "core port");
            yield return Capture("05-port"); Restart();
            Require(s.page == Page.Cipher && LocksCut == 0, "clean restart");
            File.WriteAllText(Path.Combine(Evidence, "PASSED.txt"), "Windows player, simulated head. Cipher link and nodes by pointer, spoken-question substitute by keyboard and pointer, three seal choices, both look-away paths, retry button, tracking freeze, save roundtrip, core port and restart passed.");
            Debug.Log("BLACK GATE LOCK TRIAL PASSED"); Application.Quit();
        }

        IEnumerator FilmInterview()
        {
            yield return Until(() => s.cue == Cue.Exit, "recording crossing");
            string folder = Path.Combine(Evidence, "crawl-frames");
            Directory.CreateDirectory(folder);
            int frame = 0;
            while (s.cue == Cue.Exit)
            {
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"cross-{frame++:D4}.jpg"), shot.EncodeToJPG(91));
                Destroy(shot);
            }
            motionStep = 0;
            File.WriteAllText(Path.Combine(folder, "count.txt"), frame.ToString());
        }
    }
}
