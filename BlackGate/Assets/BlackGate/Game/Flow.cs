using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// The rules. Each cell is one Tick method that reads observation and input and changes the session; staged
    /// events are cues with a shared clock. To add a cell: a CellDef in Scenario.json, a Tick here, an actor in
    /// World/Actors.cs and a node in the graph data.
    /// </summary>
    public partial class BlackGateGame
    {
        const float FractureLength = 3.0f, InvadeLength = 2.6f, GargoyleReturnLength = 2.6f;
        static readonly Vector2 FractureOrigin = Impact.Fracture, SlamPoint = Impact.Slam;
        bool slamDone, landedRaised, arrived;
        bool ghostDemo, ghostPreview, ghostAutoStart, portalVisitor;
        float visitorWait;
        bool visitorLookingForPlayer;
        public bool CanOpenGhostPortal => !Busy && !Frozen && (s.page == Page.Network || s.page == Page.Failed || s.page == Page.Result
            || (CrossingPreview && Active && C.entityLocation == Place.Room));
        public void OpenGhostPortal()
        {
            if (!CanOpenGhostPortal) return;
            ghostAutoStart = false;
            visitorWait = 0;
            visitorLookingForPlayer = false;
            Begin(Cue.GhostPortal, -1);
        }
        float clueHold, markHold, darkHold;

        // ------------------------------------------------------------------ observation
        /// <summary>Is the real head turned toward this point of the room?</summary>
        bool Faces(Vector3 point, float cone)
        {
            return Vector3.Angle(head.forward, point - head.eye) < cone;
        }

        bool FacesMonitor(float cone = 24f) => Faces(Vector3.zero, cone);

        /// <summary>
        /// Something inside the picture counts as watched only if the PC view actually shows it AND the real head
        /// points at the part of the real monitor where it is drawn. Turning the game camera away or turning your
        /// own head away each break observation, separately.
        /// </summary>
        bool WatchesOnScreen(Vector3 focus)
        {
            if (roomView || CurrentView == View.Site) return false;
            Vector3 vp = pcCam.WorldToViewportPoint(gate.frame.TransformPoint(focus));
            if (vp.z <= 0 || vp.x < 0.04f || vp.x > 0.96f || vp.y < 0.04f || vp.y > 0.96f) return false;
            var pixel = new Vector3((vp.x - 0.5f) * gate.size.x, (vp.y - 0.5f) * gate.size.y, 0);
            return Faces(pixel, 24f);
        }

        // ------------------------------------------------------------------ navigation
        /// <summary>Opens a node. Ignored while anything is already opening, so a double click cannot open it twice.</summary>
        public void Open(int cell)
        {
            if (transition > 0 || CueRunning || s.page != Page.Network || cell < 0 || cell >= Subject.Count || !Unlocked(cell) || s.cells[cell].containmentState == Seal.Severed) return;
            transitionTarget = cell; transitionBack = false; transition = transitionLength = 1.25f;
            sound?.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.7f);
        }

        public void OpenReverse()
        {
            if (LockTrial)
            {
                if (s.page == Page.Network && !Busy && LocksComplete) { s.page = Page.Result; s.Touch(); Save(); }
                return;
            }
            if (transition > 0 || CueRunning || s.page != Page.Network || !s.AllVerified || s.AllRestored) return;
            transitionTarget = Subject.Count; transitionBack = false; transition = transitionLength = 1.25f;
            sound?.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.7f);
        }

        /// <summary>Folds the cell back into its node.</summary>
        public void Leave()
        {
            if (LockTrial || transition > 0 || CueRunning || s.page != Page.Cell || !Active || !C.Verified) return;
            // leaving ends observation: a statue that was never given an interval takes this one
            invadeOnReturn = s.active == 0 && C.entityLocation == Place.Prison;
            transitionBack = true; transition = transitionLength = 0.8f; transitionTarget = -1;
            sound?.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.5f);
        }

        void TickTransition(float dt)
        {
            if (transition <= 0) return;
            transition -= dt;
            if (transition > 0) return;
            transition = 0;
            if (transitionBack)
            {
                s.page = Page.Network; s.active = -1; s.Touch();
                ResetExplore();
                if (invadeOnReturn) { invadeOnReturn = false; Invade(); }
            }
            else if (transitionTarget == Subject.Count)
            {
                s.page = Page.Reverse; s.active = -1; s.narrativePhase = Mathf.Max(s.narrativePhase, 6); s.reverseHold = 0;
                while (s.reverseIndex < Subject.Count && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;
                gaze.Reset(); s.Touch();
                Raise("reverse.open");
                if (s.reverseIndex >= Subject.Count) Finish();
            }
            else Enter(transitionTarget);
            Save();
        }

        void Enter(int cell)
        {
            s.page = Page.Cell; s.active = cell; s.narrativePhase = Mathf.Max(s.narrativePhase, cell + 2);
            ResetExplore(); clueHold = 0; markHold = 0; darkHold = 0;
            if (LockTrial) { chatOpen = false; feedbackUntil = 0; s.log = ""; }
            var c = s.cells[cell];
            if (!c.visited) { c.visited = true; c.displayedStatus = "status.observing"; }
            s.Touch();
            Raise("node.opened", cell);
            Raise("cell.enter", cell);
        }

        // ------------------------------------------------------------------ cues
        void Begin(Cue cue, int entity)
        {
            s.Begin(cue, entity);
            slamDone = false; landedRaised = false; arrived = false;
        }

        /// <summary>The statue takes an unobserved interval to leave the picture.</summary>
        void Invade()
        {
            if (!s.StartTransfer(0)) return;
            Raise("transfer.started", 0);
            s.Arrive(0); s.SetPose(0, 0);
            Begin(Cue.Invade, 0);
            if (!live) sound?.Play(Sound.Clip.Scrape, new Vector3(head.behind.x, head.FloorY, head.behind.z), true, 1f);
            Raise("entity.room", 0);
        }

        void TickCue(float dt)
        {
            switch (s.cue)
            {
                case Cue.RogueRun: TickRogueRun(dt); break;
                case Cue.GhostHunt: TickGhostHunt(); break;
                case Cue.GhostPortal:
                    const float peek = 13.42f;
                    visitorLookingForPlayer = portalVisitor && s.cueTime >= peek && s.cueTime <= peek + dt + .0001f
                        && visitorWait < 2.4f && !FacesMonitor(26f);
                    if (visitorLookingForPlayer) { visitorWait += dt; s.cueTime = peek; }
                    if (s.cueTime >= GhostPortal.Length(portalVisitor))
                    {
                        s.EndCue();
                        if (defenseAfterPortal) OpenDefense();
                    }
                    break;
                case Cue.MonsterDefense:
                    TickDefense(dt);
                    break;
                case Cue.Collapse:
                    if (s.cueTime >= 1.65f) CompleteCollapse();
                    break;
                case Cue.Fracture:
                    s.crack = Mathf.Max(s.crack, Impact.FirstLevel * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 1.9f, s.cueTime)));
                    if (s.cueTime >= FractureLength)
                    {
                        s.EndCue(); s.page = Page.Network; s.narrativePhase = Mathf.Max(s.narrativePhase, 1);
                        if (LockTrial) { s.crack = 0; s.crackAge = 100; }
                        Raise("linked"); Save();
                    }
                    break;
                case Cue.Invade:
                    if (s.cueTime >= InvadeLength) { s.EndCue(); feedStale[0] = true; Save(); }
                    break;
                case Cue.Exit:
                    if (!LockTrial && !slamDone && s.cueTime >= WatcherActor.Slam)
                    {
                        slamDone = true;
                        s.crack = 1f; s.crackPoint = SlamPoint; s.crackAge = 0; s.blood = 1f; s.Touch();
                        sound?.Play(Sound.Clip.Slam, new Vector3(SlamPoint.x, SlamPoint.y, 0), false, 1f);
                        sound?.Play(Sound.Clip.Glass, new Vector3(SlamPoint.x, SlamPoint.y, -0.02f), true, 1f);
                    }
                    if (s.cueTime >= (LockTrial ? WatcherActor.CrawlLength : WatcherActor.ExitLength))
                    {
                        s.Arrive(1); s.EndCue();
                        Raise("entity.room", 1);
                        if (LockTrial && !CrossingPreview) FailLock();
                        Save();
                    }
                    break;
                case Cue.Drop:
                    if (!landedRaised && s.cueTime >= CrawlerActor.ImpactAt)
                    {
                        landedRaised = true;
                        s.SetPose(2, 4);
                        sound?.Play(Sound.Clip.Land, new Vector3(head.landing.x, head.FloorY, head.landing.z), true, 1f);
                    }
                    if (s.cueTime >= CrawlerActor.DropLength)
                    {
                        s.cells[2].threat = Threat.Dormant; s.EndCue();
                        Raise("entity.room", 2);
                        Save();
                    }
                    break;
                case Cue.Mirror:
                    // the figure is gone from its stool and standing beside you
                    if (!arrived && s.cueTime >= ImitatorActor.Arrive)
                    {
                        arrived = true; s.Arrive(Subject.Imitator); s.cells[Subject.Imitator].threat = Threat.Dormant;
                        sound?.Play(Sound.Clip.Scrape, wire.Beside, true, 0.8f);
                        Raise("entity.room", Subject.Imitator);
                    }
                    if (s.cueTime >= ImitatorActor.MirrorLength) { s.EndCue(); Save(); }
                    break;
                case Cue.Blackout:
                    // the torch gutters, then the light of the real room goes with it
                    if (!arrived && s.cueTime >= UnlitActor.Arrive)
                    {
                        arrived = true; s.Arrive(Subject.Unlit); s.cells[Subject.Unlit].threat = Threat.Active;
                        sound?.Play(Sound.Clip.Land, wire.Lurk, true, 0.8f);
                        Raise("entity.room", Subject.Unlit);
                    }
                    if (s.cueTime >= UnlitActor.BlackoutLength) { s.EndCue(); darkHold = 0; Save(); }
                    break;
                case Cue.Return:
                    int e = s.cueEntity;
                    float length = e == 0 ? GargoyleReturnLength : e == 2 ? CrawlerActor.ReturnLength : Figure.ExitLength;
                    if (s.cueTime >= length)
                    {
                        s.Restore(e); s.EndCue();
                        Log(story.T("log.sealed", story.cells[e].code));
                        Raise("containment.completed", e); Raise("contained", e);
                        s.reverseIndex = e + 1; s.reverseHold = 0;
                        while (s.reverseIndex < Subject.Count && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;
                        gaze.Reset();
                        if (s.reverseIndex >= Subject.Count) Finish();
                        Save();
                    }
                    break;
            }
        }

        void Finish()
        {
            s.page = Page.Result; s.active = -1; s.narrativePhase = 7;
            s.crack = 0; s.blood = 0; s.Touch();
            Raise("ending");
        }

        // ------------------------------------------------------------------ rules, once per frame
        void TickFlow(float dt, bool record)
        {
            hint = "";
            if (CueRunning) { TickCue(dt); return; }
            if (transition > 0) return;
            if (s.page == Page.Reverse) { TickReverse(dt, record); return; }
            if (s.page != Page.Cell || !Active) return;
            if (LockTrial) { TickLockRoom(dt); return; }
            switch (s.active)
            {
                case 0: TickGargoyle(dt, record); break;
                case 1: TickWatcher(dt, record); break;
                case 2: TickCrawler(dt, record); break;
                case 3: TickImitator(dt, record); break;
                case 4: TickUnlit(dt, record); break;
            }
        }

        void Log(string text) { s.log = text; s.Touch(); }

        // ------------------------------------------------------------------ CELL 01
        void TickGargoyle(float dt, bool record)
        {
            var c = C;
            bool inRoom = c.entityLocation == Place.Room;
            bool watching = inRoom ? Faces(GargoyleActor.Focus(wire), 21f) : WatchesOnScreen(GargoyleActor.Focus(wire));
            bool flipped = gaze.Step(watching, dt);
            if (flipped && gaze.seen && !c.learned && c.pose > 0) { }
            if (flipped && !gaze.seen && c.visited)
            {
                // the interval it was waiting for
                if (!inRoom)
                {
                    if (c.pose >= 3) { Invade(); return; }
                    s.SetPose(0, c.pose + 1);
                    sound?.Play(Sound.Clip.Scrape, GargoyleActor.Focus(wire), false, 0.9f);
                    Log(story.T("log.motion"));
                    Raise("observation.changed", 0);
                    if (!c.learned) { c.learned = true; Raise("cell.learned", 0); }
                }
                else if (c.threat == Threat.Active && c.pose < 3)
                {
                    s.SetPose(0, c.pose + 1);
                    sound?.Play(Sound.Clip.Scrape, GargoyleActor.Focus(wire), true, 1f);
                }
            }
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            hint = inRoom ? (gaze.seen ? story.T("hint.gargoyle.record", c.puzzleState + 1) : story.T("hint.gargoyle.room"))
                          : (gaze.seen && gaze.held > 0.8f ? story.T("hint.gargoyle.record", c.puzzleState + 1) : story.T("hint.gargoyle.observe"));
            if (!record) return;
            if (!gaze.seen) { Log(story.T("log.needView")); return; }
            if (gaze.held < 0.8f) { Log(story.T("log.needDwell")); return; }
            Log(story.T("log.recorded", story.cells[0].glyphs[Mathf.Min(c.puzzleState, 2)]));
            sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            c.puzzleState++; gaze.held = 0; s.Touch();
            if (c.puzzleState >= 3) Verified(0);
        }

        void Verified(int cell)
        {
            s.Verify(cell);
            s.cells[cell].threat = Threat.Dormant;
            Raise("puzzle.resolved", cell);
            Raise("cell.verified", cell);
            Save();
        }

        // ------------------------------------------------------------------ CELL 02
        void TickWatcher(float dt, bool record)
        {
            var c = C;
            gaze.Step(FacesMonitor(26f), dt);
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            float lean = head.eye.x - head.seat.x;
            int side = lean < -0.05f ? 1 : lean > 0.05f ? 2 : 0;
            // the left mark is on his right side of the neck as you see it from your left, and the reverse
            if (gaze.seen && side != 0)
            {
                clueHold += dt;
                if (clueHold > 0.55f && (c.clues & side) == 0)
                {
                    bool first = c.clues == 0;
                    c.clues |= side; s.Touch();
                    sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.6f);
                    Raise("observation.changed", 1);
                    if (first) Raise("watcher.leaned", 1);
                    if (c.clues == 3) Raise("watcher.read", 1);
                }
            }
            else clueHold = 0;
            if (c.clues == 3) hint = story.T("hint.watcher.answer");
            else if (gaze.seen && side != 0 && (c.clues & side) != 0) hint = story.T("hint.watcher.read", story.cells[1].glyphs[side - 1]);
            else hint = story.T("hint.watcher.lean");
        }

        /// <summary>The order of the two marks, as picked in the relay or typed.</summary>
        public bool Answer(string value)
        {
            if (s.page != Page.Cell || s.active != 1 || C.Verified || C.clues != 3 || CueRunning) return false;
            string expected = string.Join(" ", story.cells[1].glyphs);
            Say("player", value.Trim().ToUpperInvariant(), 0, 0);
            if (value.Trim().ToUpperInvariant().Replace(",", " ").Replace("  ", " ") != expected)
            {
                Log(story.T("log.order"));
                Say("operator", story.T("log.order"), 0.6f, 0.8f);
                return false;
            }
            // the right answer and the escape are two different things: first the record, then what it sets off
            Verified(1);
            if (s.StartTransfer(1)) { Begin(Cue.Exit, 1); Raise("transfer.started", 1); }
            return true;
        }

        // ------------------------------------------------------------------ CELL 03
        void TickCrawler(float dt, bool record)
        {
            var c = C;
            if (c.entityLocation == Place.Prison)
            {
                // nothing is in the cell; the trail starts at the scored plate
                Vector3 plate = Layout.Plate + Vector3.up * 0.05f;
                Vector3 vp = pcCam.WorldToViewportPoint(gate.frame.TransformPoint(plate));
                bool near = Vector3.Distance(new Vector3(walk.x, 0, walk.z), new Vector3(plate.x, 0, plate.z)) < 1.7f;
                bool aimed = vp.z > 0 && Mathf.Abs(vp.x - 0.5f - ui.ViewportCentre.x * 0.5f) < 0.3f && vp.y > 0 && vp.y < 1;
                hint = story.T(near && aimed ? "hint.crawler.plate" : "hint.crawler.far");
                if (!record || !near || !aimed) return;
                if (!s.StartTransfer(2)) return;
                s.Arrive(2); c.threat = Threat.Active; s.SetPose(2, 1);
                sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
                sound?.Play(Sound.Clip.Glass, new Vector3(0, 0, -0.05f), true, 0.9f);
                sound?.Play(Sound.Clip.Scrape, new Vector3(0, 0, -0.05f), true, 1f);
                Raise("transfer.started", 2);
                Raise("crawler.trail", 2);
                gaze.Reset();
                return;
            }
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            // it has to have arrived at the site before the site can be recorded
            float arrive = c.pose == 1 ? CrawlerActor.EmergeLength : c.pose == 2 ? 2.7f : 4.5f;
            bool there = c.poseTime >= arrive;
            bool watching = there && Faces(CrawlerActor.Focus(wire), c.pose == 3 ? 24f : 19f);
            gaze.Step(watching, dt, 0.2f, 0.35f);
            hint = story.T("hint.crawler.site", c.puzzleState + 1);
            if (!record) return;
            if (!gaze.seen) { Log(story.T("log.needView")); return; }
            c.puzzleState++; s.Touch();
            Log(story.T("log.contact", c.puzzleState));
            sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            Raise("observation.changed", 2);
            gaze.Reset();
            if (c.puzzleState >= 3)
            {
                Verified(2);
                Begin(Cue.Drop, 2);
                sound?.Play(Sound.Clip.Shriek, head.ceiling, true, 1f);
            }
            else
            {
                s.SetPose(2, c.pose + 1);
                sound?.Play(Sound.Clip.Skitter, CrawlerActor.Focus(wire), true, 1f);
            }
        }

        // ------------------------------------------------------------------ CELL 04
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
            sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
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
                if (s.cue == Cue.Exit) return !LockTrial && s.cueTime > Figure.Slam ? pulse * 0.8f : 0;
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
                sound?.Play(Sound.Clip.Shriek, wire.Lurk + Vector3.up, true, 0.7f);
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
                sound?.Play(Sound.Clip.Land, UnlitActor.Focus(wire), false, 0.5f);
                if (!c.learned) { c.learned = true; Raise("cell.learned", 4); }
            }
            bool onMark = Lit(UnlitActor.Mark(c.puzzleState), 6.5f);
            markHold = onMark ? markHold + dt : Mathf.Max(0, markHold - dt * 2);
            hint = story.T(onMark ? "hint.unlit.mark.hold" : "hint.unlit.mark", c.puzzleState + 1);
            if (markHold < 0.85f) return;
            markHold = 0; c.puzzleState++; s.Touch();
            Log(story.T("log.recorded", story.cells[4].glyphs[Mathf.Min(c.puzzleState - 1, 2)]));
            sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            Raise("observation.changed", 4);
            if (c.puzzleState < 3) return;
            Verified(4);
            if (s.StartTransfer(4)) { Begin(Cue.Blackout, 4); Raise("transfer.started", 4); sound?.Play(Sound.Clip.Static, Vector3.zero, false, 0.9f); }
        }

        // ------------------------------------------------------------------ the way back
        void TickReverse(float dt, bool record)
        {
            int i = s.reverseIndex;
            if (i >= Subject.Count) return;
            var c = s.cells[i];
            hint = story.T("reverse." + i);
            switch (i)
            {
                case 0:
                {
                    // it only moves unseen: give it the interval, on purpose this time
                    bool lookingAway = FacesMonitor(22f) && !Faces(GargoyleActor.Focus(wire), 40f);
                    s.reverseHold = lookingAway ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt * 2f);
                    if (s.reverseHold >= 3.2f) StartReturn(0);
                    break;
                }
                case 1:
                {
                    // he goes where you look: catch his eyes, then lead them into the glass
                    bool onHim = Faces(WatcherActor.Focus(wire), 20f);
                    gaze.Step(onHim, dt, 0.2f, 0.3f);
                    if (!c.hooked)
                    {
                        if (record && gaze.seen) { c.hooked = true; s.reverseHold = 0; s.Touch(); sound?.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f); }
                        else if (record) Log(story.T("log.needView"));
                    }
                    else
                    {
                        s.reverseHold = FacesMonitor(14f) ? s.reverseHold + dt : 0;
                        if (s.reverseHold >= 0.9f) { c.hooked = false; StartReturn(1); }
                    }
                    break;
                }
                case 2:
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
                }
            }
        }

        void StartReturn(int entity)
        {
            if (!s.StartReturn(entity)) return;
            s.reverseHold = 0;
            Begin(Cue.Return, entity);
            Raise("containment.started", entity);
            sound?.Play(entity == 0 || entity == 3 ? Sound.Clip.Scrape : entity == 1 ? Sound.Clip.Glass : Sound.Clip.Skitter, Vector3.zero, true, 1f);
        }

        // ------------------------------------------------------------------ the cipher
        public void TurnRing(int ring, int step)
        {
            if (s.page != Page.Cipher || CueRunning) return;
            s.rings[ring] = ((s.rings[ring] + step) % 6 + 6) % 6; s.Touch();
            sound?.Play(LockTrial && RingAligned(ring) ? Sound.Clip.Record : Sound.Clip.Tick, Vector3.zero, false, 0.6f);
        }

        public bool RingAligned(int ring) => s.rings[ring] == story.cipherKey[ring] % 6;

        public void EstablishLink()
        {
            if (s.page != Page.Cipher || CueRunning) return;
            if (!(RingAligned(0) && RingAligned(1) && RingAligned(2))) { Log(story.T("cipher.mismatch")); sound?.Play(Sound.Clip.Deny, Vector3.zero, false, 0.7f); return; }
            Log(story.T("cipher.accepted"));
            s.crackPoint = FractureOrigin; s.crackAge = 0;
            Begin(Cue.Fracture, -1);
            sound?.Play(Sound.Clip.Crack, new Vector3(FractureOrigin.x, FractureOrigin.y, 0), false, 0.9f);
            Raise("puzzle.resolved", -1);
        }

        // ------------------------------------------------------------------ developer shortcuts
        public void DevCheckpoint(int cell)
        {
            s.EndCue(); transition = 0;
            for (int i = 0; i < Subject.Count; i++) if (i >= cell) s.cells[i] = new CellRecord();
            for (int i = 0; i < cell && i < Subject.Count; i++) { s.Verify(i); if (s.cells[i].entityLocation == Place.Prison) { s.cells[i].entityLocation = Place.Room; s.cells[i].containmentState = Seal.Breached; s.cells[i].pose = i == 2 ? 4 : 0; s.cells[i].threat = Threat.Dormant; } }
            if (s.crack < 0.3f) s.crack = Impact.FirstLevel;
            if (cell > 1) { s.crack = 1; s.blood = 1; s.crackPoint = SlamPoint; }
            s.reverseIndex = 0;
            if (cell >= Subject.Count) { s.page = Page.Network; s.active = -1; s.narrativePhase = 5; }
            else Enter(cell);
            devOpen = false; paused = false;
        }

        public void DevCue(Cue cue, int entity)
        {
            s.EndCue(); transition = 0; devOpen = false; paused = false;
            switch (cue)
            {
                case Cue.Fracture: s.page = Page.Cipher; s.active = -1; s.crack = 0; s.crackPoint = FractureOrigin; s.crackAge = 0; Begin(Cue.Fracture, -1); break;
                case Cue.Invade: DevCheckpoint(0); s.cells[0].pose = 3; Invade(); break;
                case Cue.Exit: DevCheckpoint(1); s.cells[1].clues = 3; Verified(1); s.StartTransfer(1); Begin(Cue.Exit, 1); break;
                case Cue.Peek: DevCheckpoint(2); s.StartTransfer(2); s.Arrive(2); s.SetPose(2, 1); break;
                case Cue.Climb: DevCheckpoint(2); s.StartTransfer(2); s.Arrive(2); s.cells[2].puzzleState = 2; s.SetPose(2, 3); break;
                case Cue.Drop: DevCheckpoint(2); s.StartTransfer(2); s.Arrive(2); s.SetPose(2, 3); s.cells[2].poseTime = 5; Verified(2); Begin(Cue.Drop, 2); break;
                case Cue.Mirror: DevCheckpoint(3); s.cells[3].puzzleState = 2; Verified(3); s.StartTransfer(3); Begin(Cue.Mirror, 3); break;
                case Cue.Blackout: DevCheckpoint(4); Verified(4); s.StartTransfer(4); Begin(Cue.Blackout, 4); break;
                case Cue.Return:
                    DevCheckpoint(Subject.Count); s.page = Page.Reverse; s.reverseIndex = entity;
                    StartReturn(entity);
                    break;
            }
            if (!live && cue != Cue.Fracture && cue != Cue.Exit) roomView = true;
        }

        public void DevScar() { s.crack = 1; s.blood = 1; s.crackPoint = SlamPoint; s.crackAge = 0; s.Touch(); devOpen = false; }
        public void DevMessage() { Say("unknown", "That sound is on your side of the glass.", 0.2f, 1f); devOpen = false; }
        public void DevMode2() { s.mode = 1 - s.mode; s.Touch(); }
    }
}
