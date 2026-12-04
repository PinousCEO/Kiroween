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
        static readonly Vector2 FractureOrigin = new Vector2(0.11f, 0.035f), SlamPoint = new Vector2(-0.085f, 0.02f);
        bool slamDone, landedRaised;
        float clueHold;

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
            return Faces(pixel, 15f);
        }

        // ------------------------------------------------------------------ navigation
        /// <summary>Opens a node. Ignored while anything is already opening, so a double click cannot open it twice.</summary>
        public void Open(int cell)
        {
            if (transition > 0 || CueRunning || s.page != Page.Network || cell < 0 || cell > 2 || !s.Unlocked(cell)) return;
            transitionTarget = cell; transitionBack = false; transition = transitionLength = 1.25f;
            sound.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.7f);
        }

        public void OpenReverse()
        {
            if (transition > 0 || CueRunning || s.page != Page.Network || !s.AllVerified || s.AllRestored) return;
            transitionTarget = 3; transitionBack = false; transition = transitionLength = 1.25f;
            sound.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.7f);
        }

        /// <summary>Folds the cell back into its node.</summary>
        public void Leave()
        {
            if (transition > 0 || CueRunning || s.page != Page.Cell || !Active || !C.Verified) return;
            // leaving ends observation: a statue that was never given an interval takes this one
            invadeOnReturn = s.active == 0 && C.entityLocation == Place.Prison;
            transitionBack = true; transition = transitionLength = 0.8f; transitionTarget = -1;
            sound.Play(Sound.Clip.Unfold, Vector3.zero, false, 0.5f);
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
            else if (transitionTarget == 3)
            {
                s.page = Page.Reverse; s.active = -1; s.narrativePhase = Mathf.Max(s.narrativePhase, 6); s.reverseHold = 0;
                while (s.reverseIndex < 3 && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;
                gaze.Reset(); s.Touch();
                Raise("reverse.open");
                if (s.reverseIndex >= 3) Finish();
            }
            else Enter(transitionTarget);
            Save();
        }

        void Enter(int cell)
        {
            s.page = Page.Cell; s.active = cell; s.narrativePhase = Mathf.Max(s.narrativePhase, cell + 2);
            ResetExplore(); clueHold = 0;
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
            slamDone = false; landedRaised = false;
        }

        /// <summary>The statue takes an unobserved interval to leave the picture.</summary>
        void Invade()
        {
            if (!s.StartTransfer(0)) return;
            Raise("transfer.started", 0);
            s.Arrive(0); s.SetPose(0, 0);
            Begin(Cue.Invade, 0);
            Raise("entity.room", 0);
        }

        void TickCue(float dt)
        {
            switch (s.cue)
            {
                case Cue.Fracture:
                    s.crack = Mathf.Max(s.crack, 0.36f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 1.9f, s.cueTime)));
                    if (s.cueTime >= FractureLength)
                    {
                        s.EndCue(); s.page = Page.Network; s.narrativePhase = Mathf.Max(s.narrativePhase, 1);
                        Raise("linked"); Save();
                    }
                    break;
                case Cue.Invade:
                    if (s.cueTime >= InvadeLength) { s.EndCue(); Save(); }
                    break;
                case Cue.Exit:
                    if (!slamDone && s.cueTime >= WatcherActor.Slam)
                    {
                        slamDone = true;
                        s.crack = 1f; s.crackPoint = SlamPoint; s.crackAge = 0; s.blood = 1f; s.Touch();
                        sound.Play(Sound.Clip.Slam, new Vector3(SlamPoint.x, SlamPoint.y, 0), false, 1f);
                        sound.Play(Sound.Clip.Glass, new Vector3(SlamPoint.x, SlamPoint.y, -0.02f), true, 1f);
                    }
                    if (s.cueTime >= WatcherActor.ExitLength)
                    {
                        s.Arrive(1); s.EndCue();
                        Raise("entity.room", 1);
                        Save();
                    }
                    break;
                case Cue.Drop:
                    if (!landedRaised && s.cueTime >= 1.02f)
                    {
                        landedRaised = true;
                        s.SetPose(2, 4);
                        sound.Play(Sound.Clip.Land, new Vector3(head.landing.x, head.FloorY, head.landing.z), true, 1f);
                    }
                    if (s.cueTime >= CrawlerActor.DropLength)
                    {
                        s.cells[2].threat = Threat.Dormant; s.EndCue();
                        Raise("entity.room", 2);
                        if (s.cells[0].entityLocation == Place.Room && s.cells[1].entityLocation == Place.Room) { s.narrativePhase = Mathf.Max(s.narrativePhase, 5); Raise("all.out"); }
                        Save();
                    }
                    break;
                case Cue.Return:
                    int e = s.cueEntity;
                    float length = e == 0 ? GargoyleReturnLength : e == 1 ? WatcherActor.ExitLength : CrawlerActor.ReturnLength;
                    if (s.cueTime >= length)
                    {
                        s.Restore(e); s.EndCue();
                        Log(story.T("log.sealed", story.cells[e].code));
                        Raise("containment.completed", e); Raise("contained", e);
                        s.reverseIndex = e + 1; s.reverseHold = 0;
                        while (s.reverseIndex < 3 && s.cells[s.reverseIndex].entityLocation != Place.Room) s.reverseIndex++;
                        gaze.Reset();
                        if (s.reverseIndex >= 3) Finish();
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
            switch (s.active)
            {
                case 0: TickGargoyle(dt, record); break;
                case 1: TickWatcher(dt, record); break;
                case 2: TickCrawler(dt, record); break;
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
                    sound.Play(Sound.Clip.Scrape, GargoyleActor.Focus(wire), false, 0.9f);
                    Log(story.T("log.motion"));
                    Raise("observation.changed", 0);
                    if (!c.learned) { c.learned = true; Raise("cell.learned", 0); }
                }
                else if (c.threat == Threat.Active && c.pose < 3)
                {
                    s.SetPose(0, c.pose + 1);
                    sound.Play(Sound.Clip.Scrape, GargoyleActor.Focus(wire), true, 1f);
                }
            }
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            hint = inRoom ? (gaze.seen ? story.T("hint.gargoyle.record", c.puzzleState + 1) : story.T("hint.gargoyle.room"))
                          : (gaze.seen && gaze.held > 0.8f ? story.T("hint.gargoyle.record", c.puzzleState + 1) : story.T("hint.gargoyle.observe"));
            if (!record) return;
            if (!gaze.seen) { Log(story.T("log.needView")); return; }
            if (gaze.held < 0.8f) { Log(story.T("log.needDwell")); return; }
            Log(story.T("log.recorded", story.cells[0].glyphs[Mathf.Min(c.puzzleState, 2)]));
            sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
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
                    sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.6f);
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
                sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
                Raise("transfer.started", 2);
                Raise("crawler.trail", 2);
                gaze.Reset();
                return;
            }
            if (c.Verified) { hint = story.T("hint.verified"); return; }
            // it has to have arrived at the site before the site can be recorded
            float arrive = c.pose == 1 ? 2.6f : c.pose == 2 ? 2.7f : 4.5f;
            bool there = c.poseTime >= arrive;
            bool watching = there && Faces(CrawlerActor.Focus(wire), c.pose == 3 ? 24f : 19f);
            gaze.Step(watching, dt, 0.2f, 0.35f);
            hint = story.T("hint.crawler.site", c.puzzleState + 1);
            if (!record) return;
            if (!gaze.seen) { Log(story.T("log.needView")); return; }
            c.puzzleState++; s.Touch();
            Log(story.T("log.contact", c.puzzleState));
            sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f);
            Raise("observation.changed", 2);
            gaze.Reset();
            if (c.puzzleState >= 3)
            {
                Verified(2);
                Begin(Cue.Drop, 2);
                sound.Play(Sound.Clip.Shriek, head.ceiling, true, 1f);
            }
            else
            {
                s.SetPose(2, c.pose + 1);
                sound.Play(Sound.Clip.Skitter, CrawlerActor.Focus(wire), true, 1f);
            }
        }

        // ------------------------------------------------------------------ the way back
        void TickReverse(float dt, bool record)
        {
            int i = s.reverseIndex;
            if (i > 2) return;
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
                        if (record && gaze.seen) { c.hooked = true; s.reverseHold = 0; s.Touch(); sound.Play(Sound.Clip.Record, Vector3.zero, false, 0.8f); }
                        else if (record) Log(story.T("log.needView"));
                    }
                    else
                    {
                        s.reverseHold = FacesMonitor(14f) ? s.reverseHold + dt : 0;
                        if (s.reverseHold >= 0.9f) { c.hooked = false; StartReturn(1); }
                    }
                    break;
                }
                default:
                {
                    // it hides from a steady gaze: a steady gaze is what drives it home
                    bool onIt = Faces(CrawlerActor.Focus(wire), 20f);
                    s.reverseHold = onIt ? s.reverseHold + dt : Mathf.Max(0, s.reverseHold - dt);
                    if (s.reverseHold >= 3f) StartReturn(2);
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
            sound.Play(entity == 0 ? Sound.Clip.Scrape : entity == 1 ? Sound.Clip.Glass : Sound.Clip.Skitter, Vector3.zero, true, 1f);
        }

        // ------------------------------------------------------------------ the cipher
        public void TurnRing(int ring, int step)
        {
            if (s.page != Page.Cipher || CueRunning) return;
            s.rings[ring] = ((s.rings[ring] + step) % 6 + 6) % 6; s.Touch();
            sound.Play(Sound.Clip.Tick, Vector3.zero, false, 0.6f);
        }

        public bool RingAligned(int ring) => s.rings[ring] == story.cipherKey[ring] % 6;

        public void EstablishLink()
        {
            if (s.page != Page.Cipher || CueRunning) return;
            if (!(RingAligned(0) && RingAligned(1) && RingAligned(2))) { Log(story.T("cipher.mismatch")); sound.Play(Sound.Clip.Deny, Vector3.zero, false, 0.7f); return; }
            Log(story.T("cipher.accepted"));
            s.crackPoint = FractureOrigin; s.crackAge = 0;
            Begin(Cue.Fracture, -1);
            sound.Play(Sound.Clip.Crack, new Vector3(FractureOrigin.x, FractureOrigin.y, 0), false, 0.9f);
            Raise("puzzle.resolved", -1);
        }

        // ------------------------------------------------------------------ developer shortcuts
        public void DevCheckpoint(int cell)
        {
            s.EndCue(); transition = 0;
            for (int i = 0; i < 3; i++) if (i >= cell) s.cells[i] = new CellRecord();
            for (int i = 0; i < cell; i++) { s.Verify(i); if (s.cells[i].entityLocation == Place.Prison) { s.cells[i].entityLocation = Place.Room; s.cells[i].containmentState = Seal.Breached; s.cells[i].pose = i == 2 ? 4 : 0; } }
            if (s.crack < 0.3f) s.crack = 0.36f;
            if (cell > 1) { s.crack = 1; s.blood = 1; s.crackPoint = SlamPoint; }
            s.reverseIndex = 0;
            if (cell >= 3) { s.page = Page.Network; s.active = -1; s.narrativePhase = 5; }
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
                case Cue.Return:
                    DevCheckpoint(3); s.page = Page.Reverse; s.reverseIndex = entity;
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
