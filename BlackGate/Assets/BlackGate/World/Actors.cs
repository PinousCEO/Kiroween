using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>Everything a subject needs to draw itself for one display on one frame.</summary>
    public struct StageFrame
    {
        public GateWire wire;
        public Transform gate;      // the monitor's frame in this device's world
        public bool room;           // true: the half outside the screen (headset / room preview)
        public float dt;
        public Vector3 P(Vector3 local) => gate.TransformPoint(local);
        public Vector3 V(Vector3 local) => gate.TransformDirection(local);
        public Quaternion Q(Vector3 forward, Vector3 up) => Quaternion.LookRotation(gate.TransformDirection(forward), gate.TransformDirection(up));
        public Vector3 Eye => gate.TransformPoint(wire.eye);
    }

    static class Ease
    {
        public static float InOut(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        /// <summary>Time that advances in held, uneven steps: the stop-motion gait of something that should not move.</summary>
        public static float Stutter(float t, float rate, float seed)
        {
            float k = Mathf.Floor(t * rate);
            float hold = Mathf.PerlinNoise(k * 0.73f + seed, seed) > 0.72f ? 1f : 0f;   // sometimes freeze for a beat
            return (k - hold) / rate;
        }
    }

    // =====================================================================================  THE GARGOYLE
    /// <summary>Stone. It has no animation because it is never seen moving; it is only ever somewhere else.</summary>
    public sealed class GargoyleActor
    {
        readonly Puppet body;
        readonly Transform[] marks = new Transform[3];
        readonly Transform sealPlate;
        static readonly Vector3 SealCentre = Layout.Plinth + new Vector3(0.44f, 0.9f, -0.43f);
        readonly bool room;
        const float FacingOffset = 180f;     // model yaw that makes the head face +Z of its root
        int shownPose = -1, shownPlace = -1;

        public GargoyleActor(Kit kit, Transform parent, bool room)
        {
            this.room = room;
            int layer = room ? Realm.RoomLayer : Realm.ScreenLayer;
            uint light = room ? Realm.RoomLight : Realm.ScreenLight;
            body = new Puppet(kit.catalog.Get<GameObject>("subject/Gargoyle"), parent, "The Gargoyle", 1.32f, kit.catalog.Get<Material>("submat/Gargoyle"), layer, light);
            body.model.localRotation = Quaternion.Euler(0, FacingOffset, 0) * body.model.localRotation;
            var glyph = kit.Mat("glyph");
            if (!room) sealPlate = kit.Box(parent, "Seal tablet", SealCentre, new Vector3(0.30f, 0.55f, 0.06f), kit.Mat("iron"), layer, light);
            for (int i = 0; i < 3; i++)
            {
                marks[i] = Kit.Node(body.root, "Mark " + i, new Vector3(0.02f, 0.63f, 0.4f), layer);
                Vector2[] pts = Glyph(i);
                for (int k = 0; k + 1 < pts.Length; k += 2)
                {
                    Vector3 a = pts[k] * 0.085f, b = pts[k + 1] * 0.085f;
                    var s = kit.Box(marks[i], "Stroke", (a + b) * 0.5f, new Vector3(0.011f, (b - a).magnitude + 0.011f, 0.006f), glyph, layer, light, false);
                    s.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                }
            }
        }

        /// <summary>FORK, RING, SPIRE as line segments (pairs of points) in a unit square.</summary>
        static Vector2[] Glyph(int i)
        {
            switch (i)
            {
                case 0: return new[] { new Vector2(0, -1), new Vector2(0, 0.2f), new Vector2(0, 0.2f), new Vector2(-0.7f, 1), new Vector2(0, 0.2f), new Vector2(0.7f, 1), new Vector2(0, 0.2f), new Vector2(0, 1) };
                case 1:
                    var ring = new List<Vector2>();
                    for (int k = 0; k < 10; k++) { float a = k * Mathf.PI / 5, b = (k + 1) * Mathf.PI / 5; ring.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.85f); ring.Add(new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.85f); }
                    ring.Add(new Vector2(0, -0.3f)); ring.Add(new Vector2(0, 0.3f));
                    return ring.ToArray();
                default: return new[] { new Vector2(-0.8f, -1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.8f, -1), new Vector2(-0.45f, -0.1f), new Vector2(0.45f, -0.1f), new Vector2(0, -1), new Vector2(0, -0.1f) };
            }
        }

        /// <summary>Where the statue stands for a given shift, inside the screen.</summary>
        public static void PrisonPose(int shift, out Vector3 position, out float yaw, out float pitch)
        {
            switch (Mathf.Clamp(shift, 0, 3))
            {
                case 0: position = Layout.Plinth + Vector3.up * Layout.PlinthHeight; yaw = 128; pitch = 0; break;      // in profile, ignoring you
                case 1: position = Layout.Plinth + Vector3.up * Layout.PlinthHeight; yaw = 180; pitch = 4; break;     // it has turned
                case 2: position = new Vector3(0.62f, Realm.FloorY, 2.85f); yaw = 196; pitch = 5; break;                // it has stepped down
                default: position = new Vector3(-0.18f, Realm.FloorY, 1.72f); yaw = 176; pitch = 9; break;             // it is at the glass
            }
        }

        public static Vector3 RoomPosition(GateWire w, int step)
        {
            Vector3 from = new Vector3(w.behind.x, w.FloorY, w.behind.z), seat = new Vector3(w.seat.x, w.FloorY, w.seat.z);
            Vector3 toward = seat - from;
            float far = toward.magnitude;
            return from + toward.normalized * Mathf.Min(Mathf.Max(0, far - 0.55f), 0.42f * Mathf.Clamp(step, 0, 3));
        }

        /// <summary>The point a viewer has to look at to be "watching" it.</summary>
        public static Vector3 Focus(GateWire w)
        {
            var e = w.entities[0];
            if ((Place)e.place == Place.Room) return RoomPosition(w, e.pose) + Vector3.up * 0.95f;
            PrisonPose(e.pose, out var p, out _, out _);
            return p + Vector3.up * 0.85f;
        }

        public void Apply(in StageFrame f)
        {
            var w = f.wire; var e = w.entities[0];
            var place = (Place)e.place;
            bool visible;
            Vector3 position; float yaw, pitch = 0;
            if (!room)
            {
                visible = w.cell == 0 && w.view != (int)View.Site && place == Place.Prison;
                PrisonPose(e.pose, out position, out yaw, out pitch);
            }
            else
            {
                visible = place == Place.Room && !(w.Is(Cue.Invade) && w.cueEntity == 0 && w.cueTime < 1.4f);
                position = RoomPosition(w, e.pose);
                Vector3 to = new Vector3(w.seat.x, 0, w.seat.z) - new Vector3(position.x, 0, position.z);
                yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; pitch = 3 + e.pose * 3;
            }
            body.Show(visible);
            if (sealPlate) sealPlate.gameObject.SetActive(visible && w.lockTrial && !w.Is(Cue.Collapse));
            if (!visible) return;
            float collapse = w.Is(Cue.Collapse) && w.cueEntity == Subject.Gargoyle ? Ease.InOut(0.12f, 1.5f, w.cueTime) : 0;
            position.y -= collapse * 1.15f;
            body.root.localPosition = position;
            body.root.localRotation = Quaternion.Euler(pitch + collapse * 31, yaw, collapse * -16);
            body.SetProperty("_GateClip", 0);
            for (int i = 0; i < 3; i++)
            {
                var mark = marks[i];
                bool plinth = w.lockTrial && !room;
                mark.gameObject.SetActive(w.cell == 0 && w.observed && i == w.glyph && collapse == 0 && room == (place == Place.Room));
                if (plinth)
                {
                    mark.position = f.P(SealCentre + new Vector3(0, 0.018f, -0.035f));
                    mark.rotation = f.gate.rotation;
                    mark.localScale = Vector3.one * 1.4f;
                }
                else
                {
                    mark.localPosition = new Vector3(0.02f, 0.63f, 0.4f);
                    mark.localRotation = Quaternion.identity; mark.localScale = Vector3.one;
                }
            }
            shownPose = e.pose; shownPlace = e.place;
        }
    }

    // =====================================================================================  THE CRAWLER
    /// <summary>The thing in the ductwork. It is never inside the picture: it is heard, then found, then overhead.</summary>
    public sealed class CrawlerActor
    {
        public const float DropLength = 3.0f, PeekLength = 4.2f, ReturnLength = 5.2f, EmergeLength = 4.4f;
        public const float ReleaseAt = 0.42f, ImpactAt = 1.02f;
        List<Figure.Key> emergeKeys;
        Vector2 emergeSize;
        readonly Puppet body;
        readonly bool room;
        Vector3 gaze; bool hasGaze;

        public CrawlerActor(Kit kit, Transform parent, bool room)
        {
            this.room = room;
            int layer = room ? Realm.RoomLayer : Realm.ScreenLayer;
            uint light = room ? Realm.RoomLight : Realm.ScreenLight;
            body = new Puppet(kit.catalog.Get<GameObject>("subject/Crawler"), parent, "The Crawler", 2.05f, kit.catalog.Get<Material>("submat/Crawler"), layer, light);
        }

        /// <summary>Behind the monitor, squatting on the desk.</summary>
        static Vector3 Lair(GateWire w) => new Vector3(0.03f, w.desk.y + 0.34f, 0.34f);
        /// <summary>Half-way up the wall behind the desk.</summary>
        public static Vector3 WallPoint(GateWire w) => new Vector3(w.size.x * 0.5f + 0.35f, Mathf.Lerp(w.desk.y, w.ceiling.y, 0.62f), 0.42f);
        static Vector3 Landing(GateWire w) => new Vector3(w.landing.x, w.FloorY, w.landing.z);

        /// <summary>Where it is for each recorded site: 1 behind the monitor, 2 on the wall, 3 overhead, 4 landed.</summary>
        public static Vector3 Focus(GateWire w)
        {
            var e = w.entities[2];
            if (w.Is(Cue.Drop) && w.cueEntity == Subject.Crawler)
            {
                float t = Mathf.InverseLerp(ReleaseAt, ImpactAt, w.cueTime);
                Vector3 high = w.ceiling + Vector3.down * 0.3f, low = Landing(w) + Vector3.up * 0.55f;
                Vector3 target = Vector3.Lerp(high, low, Mathf.SmoothStep(0, 1, t));
                target.y = Mathf.Lerp(high.y, low.y, t * t) + 0.4f * Ease.InOut(ImpactAt, DropLength, w.cueTime);
                return target;
            }
            switch (e.pose)
            {
                case 1: return e.poseTime < 2.8f ? new Vector3(0, 0, -0.1f) : Perch(w) + new Vector3(0, 0.1f, -0.1f);
                case 2: return WallPoint(w) + new Vector3(0, 0, -0.25f);
                case 3: return w.ceiling + Vector3.down * 0.3f;
                default: return Landing(w) + Vector3.up * 0.95f;
            }
        }

        /// <summary>Squatting on the top edge of the monitor, a claw clamped on each upper corner.</summary>
        public static Vector3 Perch(GateWire w) => new Vector3(0, w.size.y * 0.5f + 0.3f, 0.03f);

        /// <summary>
        /// Out of the picture: one claw through the glass to the right edge of the monitor, one to the left, then
        /// the head between them, then it draws the rest of itself up and out and settles on top of the frame.
        /// </summary>
        static List<Figure.Key> EmergeKeys(GateWire w)
        {
            float half = w.size.y * 0.5f, wide = w.size.x * 0.5f, floor = Realm.FloorY;
            var keys = new List<Figure.Key>();
            var k = new Figure.Key
            {
                t = 0, hips = new Vector3(0, -0.55f, 0.78f), up = new Vector3(0, 0.74f, -0.67f), fwd = new Vector3(0, -0.67f, -0.74f), curl = 22,
                handL = new Vector3(0.27f, -0.3f, 0.34f), handR = new Vector3(-0.27f, -0.34f, 0.36f),
                footL = new Vector3(0.24f, floor + 0.1f, 1.0f), footR = new Vector3(-0.24f, floor + 0.1f, 1.15f),
                palmL = Vector3.back, palmR = Vector3.back, fingersL = Vector3.up, fingersR = Vector3.up,
            };
            keys.Add(k);
            // the first claw goes through and closes on the edge of the monitor
            k.t = 0.55f; k.twist = -8;
            k.handR = new Vector3(-wide - 0.035f, 0.02f, 0.0f); k.palmR = new Vector3(1, 0, 0.1f); k.fingersR = new Vector3(-0.15f, 0, 1);
            k.elbowR = new Vector3(-wide - 0.4f, 0.6f, 0.08f); k.elbowL = new Vector3(wide + 0.5f, 0.2f, 0.5f);
            keys.Add(k);
            // the second
            k.t = 1.15f; k.twist = 0; k.hips = new Vector3(0, -0.5f, 0.66f);
            k.handL = new Vector3(wide + 0.035f, 0.05f, 0.0f); k.palmL = new Vector3(-1, 0, 0.1f); k.fingersL = new Vector3(0.15f, 0, 1);
            k.elbowL = new Vector3(wide + 0.4f, 0.62f, 0.08f);
            keys.Add(k);
            // it pulls; the head comes out between its own elbows
            k.t = 2.0f; k.hips = new Vector3(0, -0.24f, 0.5f); k.up = new Vector3(0, 0.3f, -0.95f); k.fwd = new Vector3(0, -0.95f, -0.3f); k.curl = -10;
            k.elbowL = new Vector3(wide + 0.45f, 0.35f, -0.3f); k.elbowR = new Vector3(-wide - 0.45f, 0.3f, -0.3f);
            k.footL = new Vector3(0.22f, -1.0f, 0.62f); k.footR = new Vector3(-0.22f, -0.95f, 0.7f);
            keys.Add(k);
            // and holds there, looking
            k.t = 2.55f; k.hips = new Vector3(0.02f, -0.22f, 0.46f); k.twist = 6; k.curl = -14; keys.Add(k);
            // up: the claws walk to the top corners and the body follows them out and over
            k.t = 3.25f; k.twist = 0; k.hips = new Vector3(0, 0.02f, 0.16f); k.up = new Vector3(0, 0.78f, -0.62f); k.fwd = new Vector3(0, -0.62f, -0.78f); k.curl = 26;
            k.handR = new Vector3(-wide - 0.03f, half - 0.03f, 0.0f); k.handL = new Vector3(wide + 0.03f, half - 0.02f, 0.0f);
            k.elbowL = new Vector3(wide + 0.4f, half + 0.3f, -0.25f); k.elbowR = new Vector3(-wide - 0.4f, half + 0.3f, -0.25f);
            k.footL = new Vector3(0.2f, -0.12f, 0.3f); k.footR = new Vector3(-0.2f, -0.3f, 0.45f);
            keys.Add(k);
            // perched on the frame, folded over you
            Vector3 perch = Perch(w);
            k.t = EmergeLength - 0.4f; k.hips = perch; k.up = new Vector3(0, 0.8f, -0.6f); k.fwd = new Vector3(0, -0.6f, -0.8f); k.curl = 52;
            k.footL = new Vector3(0.17f, half + 0.03f, 0.0f); k.footR = new Vector3(-0.17f, half + 0.03f, 0.0f);
            k.elbowL = new Vector3(wide + 0.3f, half + 0.45f, -0.1f); k.elbowR = new Vector3(-wide - 0.3f, half + 0.45f, -0.1f);
            keys.Add(k);
            k.t = EmergeLength; k.curl = 40; keys.Add(k);
            return keys;
        }

        /// <summary>Stateless crawl: every limb's footing is a function of distance travelled, so it never slides.</summary>
        void Crawl(in StageFrame f, Vector3 from, Vector3 to, Vector3 normal, float u, float clearance, Vector3 look)
        {
            Vector3 path = to - from; float length = path.magnitude; Vector3 heading = length > 0.001f ? path / length : Vector3.up;
            float d = length * u;
            Vector3 side = Vector3.Cross(normal, heading).normalized;
            Vector3 centre = from + heading * d + normal * clearance;
            body.Begin();
            // torso runs along the heading with its belly to the surface
            body.Body(f.P(centre - heading * 0.18f), f.Q(-normal, heading));
            body.Bend(-14 + Mathf.Sin(d * 9f) * 5f, Mathf.Sin(d * 7.5f) * 9f, 0);
            const float stride = 0.46f;
            for (int i = 0; i < 4; i++)
            {
                bool arm = i < 2; bool left = i % 2 == 0;
                float phase = (i == 0 || i == 3) ? 0f : 0.5f;
                float s = d / stride + phase, k = Mathf.Floor(s), frac = s - k;
                float lead = arm ? 0.52f : -0.5f, spread = (left ? -1 : 1) * (arm ? 0.34f : 0.3f);
                Vector3 Footing(float step) => from + heading * ((step - phase + 0.5f) * stride + lead) + side * spread;
                Vector3 p = Footing(k);
                if (frac > 0.62f)
                {
                    float v = (frac - 0.62f) / 0.38f;
                    p = Vector3.Lerp(p, Footing(k + 1), Mathf.SmoothStep(0, 1, v)) + normal * Mathf.Sin(v * Mathf.PI) * 0.11f;
                }
                var limb = (Limb)i;
                Vector3 hint = body.Start(limb).position + f.V(side * (left ? -0.5f : 0.5f) + normal * 0.6f + heading * (arm ? -0.1f : 0.35f));
                body.Reach(limb, f.P(p), hint);
                body.Plant(limb, f.V(heading), f.V(-normal));
            }
            Stare(f, look, 95, 80);
        }

        void Stare(in StageFrame f, Vector3 target, float yaw, float pitch)
        {
            gaze = hasGaze ? Vector3.Lerp(gaze, target, 1 - Mathf.Exp(-f.dt * 9f)) : target; hasGaze = true;
            body.Look(gaze, 1, yaw, pitch, Mathf.Sin(f.wire.time * 3.3f) * 4f);
        }

        /// <summary>Squatting on a surface: hips over the feet, hands down in front or hanging.</summary>
        void Crouch(in StageFrame f, Vector3 feet, Vector3 facing, float rise, Vector3 look, float support)
        {
            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized;
            body.Begin();
            float hip = Mathf.Lerp(0.42f, body.hipHeight * 0.84f, rise);
            Vector3 up = (Vector3.up + facing * Mathf.Lerp(0.75f, 0.28f, rise)).normalized;
            body.Body(f.P(feet + Vector3.up * hip - facing * Mathf.Lerp(0.16f, 0.05f, rise)), f.Q(Vector3.ProjectOnPlane(facing, up).normalized, up));
            body.Bend(Mathf.Lerp(42, 24, rise) + Mathf.Sin(f.wire.time * 1.1f) * 1.5f, 0, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = s < 0 ? Limb.LeftLeg : Limb.RightLeg; var arm = s < 0 ? Limb.LeftArm : Limb.RightArm;
                Vector3 foot = feet + side * s * 0.2f + Vector3.up * 0.06f + facing * 0.06f;
                body.Reach(leg, f.P(foot), body.Start(leg).position + f.V(facing * 0.9f + side * s * 0.45f + Vector3.up * 0.2f));
                body.Plant(leg, f.V(facing), f.V(Vector3.down));
                Vector3 rest = feet + side * s * 0.42f + facing * 0.22f + Vector3.up * Mathf.Lerp(0.25f, 0.62f, rise);
                Vector3 contact = feet + side * s * 0.36f + facing * 0.5f + Vector3.up * 0.025f;
                Vector3 hand = Vector3.Lerp(rest, contact, support);
                body.Reach(arm, f.P(hand), body.Start(arm).position + f.V(-facing * 0.5f + side * s * 0.5f));
                body.Plant(arm, f.V(Vector3.Slerp(Vector3.down + facing * 0.4f, facing, support)), f.V(Vector3.Slerp(-side * s, Vector3.down, support)));
            }
            Stare(f, look, 80, 60);
        }

        public void Apply(in StageFrame f)
        {
            var w = f.wire; var e = w.entities[2];
            var place = (Place)e.place;
            bool returning = w.Is(Cue.Return) && w.cueEntity == 2;
            bool emerging = place == Place.Room && e.pose == 1 && e.poseTime < EmergeLength;
            bool visible = room ? (place == Place.Room && e.pose >= 1) || returning : (returning || (emerging && w.view == (int)View.Window)) && w.cell == 2;
            body.Show(visible);
            if (!visible) return;
            body.root.localPosition = Vector3.zero; body.root.localRotation = Quaternion.identity;
            body.SetProperty("_GateClip", returning || emerging ? 1 : 0);
            Vector3 eye = f.Eye;
            float half = w.size.y * 0.5f;

            if (returning)
            {
                // from the landing point up onto the desk and head-first into the glass; inside, it goes for the ceiling
                float t = w.cueTime;
                Vector3 land = Landing(w), sill = new Vector3(0, -0.02f, -0.45f), inside = new Vector3(0, -0.02f, 1.3f), duct = Layout.Hatch + Vector3.down * 0.6f;
                if (t < 1.4f) Crouch(f, Vector3.Lerp(land, new Vector3(0.15f, w.FloorY, -0.75f), Ease.InOut(0, 1.4f, t)), new Vector3(-0.2f, 0, 1).normalized, 0.2f, f.P(new Vector3(0, 0, 0)), 1);
                else if (t < 3.6f) Crawl(f, sill, inside, Vector3.up, Ease.InOut(1.4f, 3.6f, t), 0.02f, f.P(inside + Vector3.forward));
                else Crawl(f, inside, duct, new Vector3(0, -0.5f, -0.86f).normalized, Ease.InOut(3.6f, ReturnLength, t), 0.25f, f.P(duct + Vector3.up));
                return;
            }

            bool dropping = w.Is(Cue.Drop);
            if (dropping || e.pose >= 4)
            {
                Vector3 land = Landing(w);
                Vector3 facing = new Vector3(w.seat.x - land.x, 0, w.seat.z - land.z).normalized;
                float t = dropping ? w.cueTime : DropLength;
                const float release = ReleaseAt, impact = ImpactAt;
                if (t < impact)
                {
                    Vector3 wallEnd = WallPoint(w);
                    Vector3 start = new Vector3(wallEnd.x, w.ceiling.y, wallEnd.z - 0.1f);
                    float load = Ease.InOut(0, release, t);
                    Crawl(f, start, w.ceiling, Vector3.down, 1, 0.26f - 0.055f * load, eye);
                    if (t <= release) return;
                    body.CaptureRelease();
                    Crouch(f, land, facing, 0.29f, eye, 1);
                    body.FallFromRelease(Mathf.InverseLerp(release, impact, t));
                }
                else
                {
                    float compression = 0.29f * (1 - Ease.InOut(impact, impact + 0.16f, t));
                    float recover = Ease.InOut(1.37f, DropLength, t);
                    Crouch(f, land, facing, compression + recover * (0.75f + 0.05f * Mathf.Sin(w.time * 0.8f)),
                        eye, 1 - Ease.InOut(1.65f, 2.35f, t));
                }
                return;
            }

            if (e.pose == 1)
            {
                // out of the glass with a claw on each side of the monitor, then up onto the frame
                float t = Mathf.Min(e.poseTime, EmergeLength);
                if (emergeKeys == null || emergeSize != w.size) { emergeKeys = EmergeKeys(w); emergeSize = w.size; }
                var key = Figure.Blend(emergeKeys, t);
                Figure.Pose(body, f, key, Mathf.Sin(w.time * 2.1f));
                Stare(f, eye, 75, 65);
                return;
            }
            if (e.pose == 2)
            {
                // up the wall behind the desk; it stops half-way and waits to be found
                Vector3 from = new Vector3(w.size.x * 0.2f, half + 0.2f, 0.42f), to = WallPoint(w);
                Crawl(f, from, to, Vector3.back, Ease.InOut(0, 2.6f, e.poseTime), 0.2f, eye);
                return;
            }
            // pose 3: across the ceiling until it is over the seat
            Vector3 wall = WallPoint(w), corner = new Vector3(wall.x, w.ceiling.y, wall.z - 0.1f), over = w.ceiling;
            float c = e.poseTime;
            if (c < 1.3f) Crawl(f, wall, corner, Vector3.back, Ease.InOut(0, 1.3f, c), 0.2f, eye);
            else Crawl(f, corner, over, Vector3.down, Ease.InOut(1.3f, 4.4f, c), 0.26f, eye);
        }
    }
}
