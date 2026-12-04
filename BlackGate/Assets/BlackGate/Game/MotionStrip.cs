using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// "BlackGate.exe -gate-motion": plays every staging on a fixed 30 Hz clock and writes a frame every fifth of a
    /// second to QA/Motion, so that movement can be judged as movement and not from a single lucky still.
    /// </summary>
    public partial class BlackGateGame
    {
        bool motionRun;
        bool captureAllFrames;
        float motionStep;
        string evidenceFolder = "Play";

        IEnumerator Strip(string name, float seconds, Action begin, Func<Vector3> focus = null, float from = 0, float every = 0.2f)
        {
            begin();
            yield return null;
            int frames = Mathf.RoundToInt(seconds / motionStep), each = Mathf.Max(1, Mathf.RoundToInt(every / motionStep)), shot = 0;
            if (captureAllFrames) each = 1;
            for (int i = 0; i <= frames; i++)
            {
                if (focus != null) SimLook(focus());
                if (i * motionStep >= from && i % each == 0) yield return Capture(name + "-" + (shot++).ToString("00"));
                else yield return null;
            }
        }

        IEnumerator Motion()
        {
            yield return new WaitForSeconds(3f);
            motionStep = 1f / 30f;
            string only = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-gate-motion-only") only = args[i + 1];
            captureAllFrames = Arg("-gate-motion-frames");
            evidenceFolder = captureAllFrames ? "MotionFrames" : only == null ? "Motion" : "MotionSelected";
            Directory.CreateDirectory(Evidence);
            foreach (var f in Directory.GetFiles(Evidence, "*.png")) File.Delete(f);
            File.Delete(Path.Combine(Evidence, "DONE.txt"));
            bool Want(string n) => only == null || Array.IndexOf(only.Split(','), n) >= 0;
            Func<Vector3> monitor = () => new Vector3(0, -0.05f, 0);

            if (Want("watcher-idle"))
                yield return Strip("watcher-idle", 5f, () => { DevCheckpoint(1); roomView = false; SimCentre(); },
                    () => { sim.eye = sim.seat + new Vector3(Mathf.Sin(s.time * 1.3f) * 0.2f, 0, 0); return sim.eye + Vector3.forward; });
            if (Want("exit-pc"))
                yield return Strip("exit-pc", 6.2f, () => { DevCue(Cue.Exit, 1); roomView = false; SimCentre(); });
            if (Want("exit-room"))
                yield return Strip("exit-room", 9.4f, () => { DevCue(Cue.Exit, 1); roomView = true; SimCentre(); },
                    () => s.cueTime < 6.4f ? monitor() : Vector3.Lerp(monitor(), new Vector3(Snapshot().watch.x, Snapshot().FloorY + 1.1f, Snapshot().watch.z), (s.cueTime - 6.4f) / 1.6f), captureAllFrames ? 2.1f : 3.2f);
            if (Want("invade"))
                yield return Strip("invade", 3.4f, () => { DevCue(Cue.Invade, 0); SimCentre(); }, () => GargoyleActor.Focus(Snapshot()));
            if (Want("emerge-pc"))
                yield return Strip("emerge-pc", 4.6f, () => { DevCue(Cue.Peek, 2); roomView = false; SimCentre(); });
            if (Want("peek"))
                yield return Strip("peek", 5.4f, () => { DevCue(Cue.Peek, 2); SimCentre(); }, () => s.cells[2].poseTime < 2.8f ? monitor() : Vector3.Lerp(monitor(), CrawlerActor.Focus(Snapshot()), (s.cells[2].poseTime - 2.8f) / 0.8f));
            if (Want("climb"))
                yield return Strip("climb", 5.4f, () => { DevCue(Cue.Climb, 2); SimCentre(); }, () => CrawlerActor.Focus(Snapshot()));
            if (Want("drop"))
                yield return Strip("drop", 4.4f, () => { DevCue(Cue.Drop, 2); SimCentre(); }, () => CrawlerActor.Focus(Snapshot()));
            if (Want("mirror-pc"))
                yield return Strip("mirror-pc", 2.6f, () => { DevCue(Cue.Mirror, 3); roomView = false; SimCentre(); }, null, 0, 0.1f);
            if (Want("mirror-room"))
                yield return Strip("mirror-room", 6.5f, () => { DevCue(Cue.Mirror, 3); roomView = true; SimCentre(); },
                    () =>
                    {
                        // once it is beside you, turn the head and raise the hand: it has to follow exactly
                        Vector3 at = ImitatorActor.Focus(Snapshot());
                        if (s.cue == Cue.None) { sim.hand = sim.seat + new Vector3(0.25f, -0.1f + 0.2f * Mathf.Sin(s.time * 2f), 0.35f); sim.handValid = true; }
                        return at;
                    }, 1.6f);
            if (Want("unlit-walk"))
                yield return Strip("unlit-walk", 9f, () => { DevCheckpoint(4); roomView = false; SimCentre(); simAimSet = true; simAim = UnlitActor.Mark(0); },
                    () => { simAim = (s.time % 3f) < 1.5f ? UnlitActor.Mark(0) : UnlitActor.Focus(Snapshot()); return sim.eye + Vector3.forward; }, 0, 0.3f);
            if (Want("blackout"))
                yield return Strip("blackout", 7.5f, () => { DevCue(Cue.Blackout, 4); SimCentre(); simAimSet = true; },
                    () => { simAim = UnlitActor.Focus(Snapshot()); return simAim; }, 1.2f);
            simAimSet = false;
            for (int e = 0; e < Subject.Count; e++)
            {
                int entity = e;
                string n = "return-" + e;
                if (!Want(n)) continue;
                yield return Strip(n, e == 1 ? 9.4f : 4.6f, () => { DevCue(Cue.Return, entity); roomView = true; SimCentre(); },
                    () => s.cue == Cue.Return && s.cueTime < 1.5f ? (entity == 0 ? GargoyleActor.Focus(Snapshot()) : entity == 1 ? Snapshot().Beside + Vector3.up * 0.2f : monitor()) : monitor(), 0, e == 1 ? 0.25f : 0.2f);
            }
            File.WriteAllText(Path.Combine(Evidence, "DONE.txt"), "motion strips written");
            Application.Quit(0);
        }
    }
}
