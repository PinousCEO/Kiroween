using System;
using UnityEngine;

namespace BlackGate
{
    public enum Place { Prison, Crossing, Room, Returning, Gone }
    public enum Seal { Held, Unstable, Breached, Restored, Severed }
    public enum Threat { Dormant, Warning, Active, Recovering }
    public enum View { Site, Explore, Window }

    /// <summary>A staged event with a shared clock. Both displays play it from <see cref="GateWire.cueTime"/>.</summary>
    public enum Cue { None, Fracture, Invade, Exit, Peek, Climb, Drop, Return, Mirror, Blackout, Collapse, GhostPortal, MonsterDefense, GhostHunt, RogueRun }

    /// <summary>The five subjects, in the order their nodes unlock.</summary>
    public static class Subject
    {
        public const int Count = 5;
        public const int Gargoyle = 0, Watcher = 1, Crawler = 2, Imitator = 3, Unlit = 4;
    }

    public enum GripPhase { None, Holding, Released, Lost }

    /// <summary>What the headset reports, all in the monitor's frame: metres from the centre of the picture, +z into it.</summary>
    [Serializable]
    public class HeadSample
    {
        public Vector3 eye, forward;
        public Vector3 hand, handForward;                              // right controller: the torch, and the hand the Imitator copies
        public bool handValid;
        public Vector3 finger, fingerForward;
        public bool fingerValid, selectRayValid;
        public Vector3 selectOrigin, selectDirection;
        public int selectSerial, castSerial, recallSerial, spellSwitchSerial;
        public bool reportsArenaReady;
        public int scanLevel; // Yonder monitor search. Zero hides the marker.
        public int readyArenaSeed;
        // One sequence per physical press. Its release pose survives dropped UDP samples.
        public int gripSequence;
        public GripPhase gripPhase;
        public Vector3 gripStart, gripStartAim, gripPalm, gripAim;
        public Vector3 palm, palmForward;
        public bool palmValid;
        public Vector3 castOrigin, castDirection;
        public Vector3 desk, seat, behind, watch, ceiling, landing;   // surveyed anchors of the real room
        public Vector2 size;                                           // lit area of the monitor
        public bool tracked;
        public double sent;

        public float FloorY => desk.y - 0.74f;                         // a desk top is about 74 cm off the floor

        public static HeadSample Simulated()
        {
            return new HeadSample
            {
                eye = new Vector3(0, 0.07f, -0.66f), seat = new Vector3(0, 0.07f, -0.66f), forward = Vector3.forward,
                hand = new Vector3(0.24f, -0.14f, -0.5f), handForward = Vector3.forward, handValid = true,
                size = new Vector2(0.598f, 0.336f), tracked = true,
                desk = new Vector3(0.2f, -0.245f, -0.25f), behind = new Vector3(0.45f, -0.985f, -2.05f),
                watch = new Vector3(-1.25f, -0.985f, -0.55f), ceiling = new Vector3(0.05f, 1.42f, -0.75f),
                landing = new Vector3(0.62f, -0.985f, -1.25f),
            };
        }
    }

    [Serializable]
    public struct EntityWire
    {
        public int place;        // Place
        public int pose;         // subject-specific stage (statue shift, crawler site, ...)
        public float poseTime;   // seconds since that stage began
        public int threat;       // Threat
    }

    /// <summary>
    /// The complete picture the PC sends thirty times a second. It is a snapshot, not a stream of commands: a headset
    /// that reconnects simply draws the newest one, so nothing replays and nothing is duplicated.
    /// </summary>
    [Serializable]
    public class GateWire
    {
        public double echo, hostTime;
        public int version;
        public bool paused;
        public int scanLevel; // Last marker brightness drawn on the physical game display.
        public bool scanDismissed;
        public float scanWidthM, scanHeightM, scanAspect;
        // Set locally on Quest immediately before rendering. True index-tip joints, in monitor metres.
        [NonSerialized] public int titleTipsMask; // left = bit 0, right = bit 1
        [NonSerialized] public Vector3 titleLeftTip, titleRightTip;
        public float time;                       // unpaused session clock
        public int cell = -1;                    // cell shown on the PC, -1 while on the site
        public int view;                         // View
        public int cue, cueEntity = -1;          // Cue in progress
        public float cueTime;
        public EntityWire[] entities = new EntityWire[Subject.Count];
        public float crack;                      // 0..1 damage to the glass
        public Vector2 crackPoint;               // where it was struck, metres from the centre
        public float crackAge = 100;             // seconds since the last strike
        public float blood;                      // 0..1
        public int glyph;                        // record progress of the active cell
        public bool observed;
        public bool lockTrial;
        public bool portalVisitor, casual, rogueSurvey;
        public int draftFocus = -1;
        public string swarm;
        // JsonUtility expands a null inline class to a default instance. A zero-
        // or one-element array preserves absence for the other game modes.
        public Vector3 palm, palmForward;
        public bool palmValid;
        [NonSerialized] public bool simulatedPalm;
        public RogueRun[] rogueRuns;
        public RogueRun rogue => rogueRuns != null && rogueRuns.Length == 1 ? rogueRuns[0] : null;
        public HuntRound[] huntRounds;
        public HuntRound hunt => rogue != null ? rogue.boss : huntRounds != null && huntRounds.Length == 1 ? huntRounds[0] : null;
        public float lean;
        public Vector3 eye = new Vector3(0, 0.07f, -0.66f), forward = Vector3.forward;
        public Vector3 hand, handForward = Vector3.forward;
        public bool handValid, torch;            // torch: the controller is a light, through the glass and in the room
        public float dark;                       // 0..1: how far the light of the real room has failed
        public float lead;                       // seconds the Imitator runs ahead of the head it copies
        public Vector3 desk, seat, behind, watch, ceiling, landing;
        public Vector2 size = new Vector2(0.598f, 0.336f);
        public float intensity = 1, volume = 0.8f, flash = 0.5f;
        public Vector3 camPosition;              // exploration camera, so the room preview can show the PC picture
        public Quaternion camRotation = Quaternion.identity;

        public float FloorY => desk.y - 0.74f;
        public bool Is(Cue c) => cue == (int)c;
        public Place PlaceOf(int i) => (Place)entities[i].place;
        /// <summary>The free floor on the other side of the seat from the surveyed "beside the desk" point.</summary>
        public Vector3 Beside => new Vector3(2 * seat.x - watch.x, FloorY, watch.z);
        /// <summary>Behind the chair, on the other side from the surveyed point.</summary>
        public Vector3 Lurk => new Vector3(2 * seat.x - behind.x, FloorY, behind.z + 0.45f);
    }
}
