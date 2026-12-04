using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    public enum Page { Cipher, Network, Cell, Reverse, Result, Failed }

    /// <summary>
    /// One containment cell. The five things the design keeps apart are five separate fields: solving the puzzle
    /// does not move the subject, a subject in the room does not un-solve the puzzle, and what the site shows the
    /// player (<see cref="displayedStatus"/>) is a claim, not the truth.
    /// </summary>
    [Serializable]
    public class CellRecord
    {
        public int puzzleState;                               // marks recorded, 3 = record complete
        public Place entityLocation = Place.Prison;
        public Seal containmentState = Seal.Held;
        public string displayedStatus = "status.unread";      // key into Scenario.strings
        public Threat threat = Threat.Dormant;
        public int pose;                                      // subject stage (statue shift, crawler site)
        public float poseTime;
        public int interviewStep;
        public int clues;                                     // Watcher: bit 0 left mark read, bit 1 right mark read
        public int markPattern = -1;
        public bool visited, learned, hooked;
        public bool Verified => puzzleState >= 3;
    }

    [Serializable]
    public class Dispatch
    {
        public string id, from, sender, body, stamp;
        public float delay, typing, shown;                    // seconds to wait, seconds of "is typing", characters revealed
        public bool cut, read, instant;
        public List<ReplyDef> replies;
        public int chosen = -1;
        public bool Arrived => delay <= 0 && typing <= 0;
        public bool Complete => Arrived && shown >= body.Length;
    }

    /// <summary>A thing that happened, numbered so that neither display ever acts on it twice or out of order.</summary>
    [Serializable]
    public struct GameEvent
    {
        public int id, version, cell;
        public string name;
        public float time;
    }

    /// <summary>Everything that is saved. The PC owns it; the headset only ever receives snapshots derived from it.</summary>
    [Serializable]
    public class Session
    {
        public const int Format = 4;
        public int format = Format;
        public string id = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
        public int version;                                   // bumps on every state change
        public Page page = Page.Cipher;
        public int active = -1;                               // cell being shown, -1 on the site
        public int narrativePhase;                            // 0 cipher, 1 linked, 2..4 cells, 5 all out, 6 reversing, 7 closed
        public int mode;                                      // scenario variant
        public int[] rings = { 0, 0, 0 };
        public Cue cue = Cue.None;
        public int cueEntity = -1;
        public float cueTime, time;
        public float crack, blood, crackAge = 100;
        public Vector2 crackPoint;
        public int reverseIndex;
        public float reverseHold;
        public CellRecord[] cells = { new CellRecord(), new CellRecord(), new CellRecord(), new CellRecord(), new CellRecord() };
        public List<Dispatch> history = new List<Dispatch>();
        public List<string> spoken = new List<string>();      // dialogue lines already sent
        public List<GameEvent> events = new List<GameEvent>();
        public int nextEvent = 1;
        public string log = "";

        public bool Unlocked(int cell) => cell == 0 || (cell > 0 && cell < Subject.Count && cells[cell - 1].Verified);
        public bool AllVerified { get { foreach (var c in cells) if (!c.Verified) return false; return true; } }
        public bool AllInRoom { get { foreach (var c in cells) if (c.entityLocation != Place.Room) return false; return true; } }
        public bool AnyInRoom { get { foreach (var c in cells) if (c.entityLocation == Place.Room) return true; return false; } }
        public bool AllRestored { get { foreach (var c in cells) if (c.containmentState != Seal.Restored) return false; return true; } }

        public void Touch() { version++; }

        public void Begin(Cue next, int entity)
        {
            cue = next; cueEntity = entity; cueTime = 0; version++;
        }

        public void EndCue() { cue = Cue.None; cueEntity = -1; cueTime = 0; version++; }

        public void SetPose(int cell, int pose)
        {
            cells[cell].pose = pose; cells[cell].poseTime = 0; version++;
        }

        public GameEvent Record(string name, int cell)
        {
            var e = new GameEvent { id = nextEvent++, version = ++version, cell = cell, name = name, time = time };
            events.Add(e);
            if (events.Count > 64) events.RemoveAt(0);
            return e;
        }

        /// <summary>The record is complete. Says nothing about where the subject is.</summary>
        public bool Verify(int cell)
        {
            var c = cells[cell];
            if (c.Verified) return false;
            c.puzzleState = 3; c.displayedStatus = "status.verified"; version++;
            return true;
        }

        /// <summary>The subject starts to leave its cell. Refuses to start twice.</summary>
        public bool StartTransfer(int cell)
        {
            var c = cells[cell];
            if (c.entityLocation != Place.Prison) return false;
            c.entityLocation = Place.Crossing; c.containmentState = Seal.Unstable; c.threat = Threat.Warning; version++;
            return true;
        }

        public bool Arrive(int cell)
        {
            var c = cells[cell];
            if (c.entityLocation == Place.Room) return false;
            c.entityLocation = Place.Room; c.containmentState = Seal.Breached; c.threat = c.Verified ? Threat.Dormant : Threat.Active; version++;
            return true;
        }

        public bool StartReturn(int cell)
        {
            var c = cells[cell];
            if (c.entityLocation != Place.Room) return false;
            c.entityLocation = Place.Returning; c.threat = Threat.Recovering; version++;
            return true;
        }

        public bool Restore(int cell)
        {
            var c = cells[cell];
            if (c.containmentState == Seal.Restored) return false;
            c.entityLocation = Place.Prison; c.containmentState = Seal.Restored; c.displayedStatus = "status.sealed"; c.threat = Threat.Dormant; c.pose = 0; c.poseTime = 0; version++;
            return true;
        }
    }

    /// <summary>Observation with hysteresis: one dropped frame of tracking never counts as looking away.</summary>
    public sealed class ObservationLatch
    {
        public bool seen;
        public float held;          // seconds continuously seen
        float pending;

        public void Reset() { seen = false; pending = 0; held = 0; }

        /// <returns>true on the frame the state flips.</returns>
        public bool Step(bool visible, float dt, float enter = 0.25f, float leave = 0.55f)
        {
            held = seen ? held + dt : 0;
            if (visible == seen) { pending = 0; return false; }
            pending += dt;
            if (pending < (visible ? enter : leave)) return false;
            seen = visible; pending = 0; held = 0;
            return true;
        }
    }
}
