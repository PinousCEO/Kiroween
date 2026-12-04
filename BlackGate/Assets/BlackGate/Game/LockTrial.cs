using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlackGate
{
    public partial class BlackGateGame
    {
        public bool LockTrial { get; private set; }
        public bool InterviewDemo { get; private set; }
        public bool RelayOffline => s.cue == Cue.GhostPortal || s.cue == Cue.MonsterDefense || LockTrial && (s.page == Page.Cell || s.page == Page.Failed);
        public int LocksCut
        {
            get
            {
                int count = 0;
                foreach (int cell in story.lockOrder) if (s.cells[cell].containmentState == Seal.Severed) count++;
                return count;
            }
        }
        public bool LocksComplete => LockTrial && LocksCut == story.lockOrder.Length;
        public bool ResponseReady => LockTrial && s.page == Page.Cell && Active && !Busy && !Frozen
            && C.entityLocation == Place.Prison && (s.active == Subject.Watcher ? C.learned && s.time >= answerAt : gaze.seen && gaze.held >= 0.45f);
        float feedbackUntil, answerAt;
        CellRecord spokenCell;
        int spokenStep = -1;
        public bool CrossingPreview { get; private set; }
        InterviewPrompt CurrentPrompt => story.interview[Mathf.Clamp(C.interviewStep, 0, story.interview.Length - 1)];

        void StartWatcherCrossing()
        {
            if (s.page != Page.Cell || s.active != Subject.Watcher || Busy || Frozen || !s.StartTransfer(s.active)) return;
            Begin(Cue.Exit, s.active); Raise("transfer.started", s.active); Save();
        }

        public bool Unlocked(int cell)
        {
            if (!LockTrial) return s.Unlocked(cell);
            int index = Array.IndexOf(story.lockOrder, cell);
            return index == 0 || index > 0 && s.cells[story.lockOrder[index - 1]].containmentState == Seal.Severed;
        }

        int LockSymbol
        {
            get
            {
                int pattern = Mathf.Max(0, C.markPattern);
                return (pattern % 3 + C.puzzleState * (pattern < 3 ? 1 : 2)) % 3;
            }
        }

        void TickLockRoom(float dt)
        {
            if (s.active == Subject.Watcher)
            {
                if (CrossingPreview)
                {
                    if (C.entityLocation == Place.Room)
                    {
                        hint = "[G]  Ghost portal      [R]  Reset monitor crossing";
                        if (Press(Key.R)) { NewSession(); Enter(Subject.Watcher); }
                        return;
                    }
                    hint = "[Space]  Start monitor crossing";
                    if (Press(Key.Space)) StartWatcherCrossing();
                    return;
                }
                bool watching = WatchesOnScreen(WatcherActor.Focus(wire));
                gaze.Step(watching, dt);
                clueHold = watching && Mathf.Abs(Lean) >= 0.055f ? clueHold + dt : 0;
                if (!C.learned && clueHold >= 0.42f)
                {
                    C.learned = true; C.threat = Threat.Active;
                    Raise("watcher.leaned", s.active);
                }
                int step = C.interviewStep;
                if (C.learned && (spokenCell != C || spokenStep != step))
                {
                    spokenCell = C; spokenStep = step;
                    answerAt = s.time + (Volume > 0 ? sound.InterviewQuestion(CurrentPrompt.voice) : 0.18f);
                }
                hint = story.T(C.learned ? CurrentPrompt.text : "lock.lean");
                if (Press(Key.Y)) LockResponse(0);
                else if (Press(Key.N)) LockResponse(1);
                return;
            }

            if (C.entityLocation == Place.Room)
            {
                hint = story.T("lock.behind");
                if (Faces(GargoyleActor.Focus(wire), 24))
                {
                    markHold += dt;
                    if (markHold >= 0.85f) FailLock();
                }
                else markHold = 0;
                return;
            }
            bool changed = gaze.Step(WatchesOnScreen(GargoyleActor.Focus(wire)), dt);
            if (gaze.seen) C.learned = true;
            if (changed && !gaze.seen && C.learned)
            {
                Invade();
                Save();
                return;
            }
            hint = story.T(s.time < feedbackUntil ? "lock.miss" : gaze.seen ? "lock.read" : "lock.gaze");
            if (Press(Key.Digit1)) LockResponse(0);
            else if (Press(Key.Digit2)) LockResponse(1);
            else if (Press(Key.Digit3)) LockResponse(2);
        }

        public void LockResponse(int answer)
        {
            if (!ResponseReady || answer < 0 || answer > 2) return;
            if (s.active == Subject.Watcher)
            {
                if (answer > 1) return;
                var route = answer == 0 ? CurrentPrompt.yes : CurrentPrompt.no;
                if (route == "next")
                {
                    C.interviewStep++; answerAt = float.PositiveInfinity;
                    s.Touch(); Save(); return;
                }
                if (route == "cross")
                {
                    StartWatcherCrossing();
                    return;
                }
            }
            else
            {
                if (!WatchesOnScreen(GargoyleActor.Focus(wire))) return;
                if (answer != LockSymbol)
                {
                    feedbackUntil = s.time + 1.25f; gaze.held = 0;
                    Sfx(Sound.Clip.Static); return;
                }
                Sfx(Sound.Clip.Record); gaze.held = 0; feedbackUntil = 0;
                if (C.puzzleState < 2) { C.puzzleState++; s.Touch(); Save(); return; }
            }
            s.Verify(s.active); Raise("puzzle.resolved", s.active);
            Begin(Cue.Collapse, s.active);
            sound?.Play(Sound.Clip.Scrape, s.active == Subject.Watcher ? Layout.Chair : Layout.Plinth, false, 0.9f);
            Save();
        }

        void CompleteCollapse()
        {
            int cell = s.active;
            C.entityLocation = Place.Gone; C.containmentState = Seal.Severed; C.threat = Threat.Dormant;
            C.poseTime = 0;
            C.displayedStatus = "status.severed";
            s.EndCue(); s.page = Page.Network; s.active = -1; feedStale[cell] = true;
            ResetExplore(); Log(story.T("lock.severed", story.cells[cell].code));
            Raise("lock.severed", cell); Save();
            if (InterviewDemo && cell == Subject.Watcher) { s.page = Page.Result; s.Touch(); }
        }

        void FailLock()
        {
            s.page = Page.Failed; roomView = false; gaze.Reset(); s.Touch();
            Raise("lock.failed", s.active); Save();
        }

        public void ReconnectLock()
        {
            if (!LockTrial || s.page != Page.Failed || !Active) return;
            int cell = s.active;
            s.cells[cell] = new CellRecord { visited = true, markPattern = C.markPattern, displayedStatus = "status.observing" };
            s.page = Page.Network; s.active = -1; s.crack = 0; s.blood = 0;
            s.crackPoint = Impact.Fracture; s.crackAge = 100; roomView = false;
            feedStale[cell] = true; ResetExplore();
            if (!live) SimCentre();
            Raise("link.recovered", cell);
            Save();
        }
    }
}
