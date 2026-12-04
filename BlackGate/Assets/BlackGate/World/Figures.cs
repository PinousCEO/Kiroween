using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// Poses for the three human-shaped subjects, as numbers in the monitor's frame. They share one crossing: the
    /// climb through the glass, over the desk and out to a standing place in the room. Played forward it is an
    /// escape; played backward it is a seal.
    /// </summary>
    public static class Figure
    {
        public const float ExitLength = 9.2f, Slam = 2.35f;

        public struct Key
        {
            public float t;
            public Vector3 hips, up, fwd;           // pelvis and torso frame
            public float curl, twist;               // spine
            public Vector3 handL, handR, footL, footR;
            public Vector3 palmL, palmR, fingersL, fingersR;
            public Vector3 elbowL, elbowR;          // where the elbows point, in the monitor frame; zero leaves them natural
            public float elbowWeight, plantedFeet;
        }

        public static Key Seated(Vector3 chair, float lean, float seat = 0.56f)
        {
            return new Key
            {
                hips = chair + new Vector3(0, seat, 0.02f), up = new Vector3(0, 1, -0.08f - lean * 0.3f), fwd = Vector3.back, curl = 10 + lean * 22,
                handL = chair + new Vector3(0.24f, seat + 0.13f, -0.24f), handR = chair + new Vector3(-0.24f, seat + 0.13f, -0.24f),
                footL = chair + new Vector3(0.13f, 0.17f, -0.48f), footR = chair + new Vector3(-0.13f, 0.17f, -0.48f),
                palmL = Vector3.down, palmR = Vector3.down, fingersL = Vector3.back, fingersR = Vector3.back,
            };
        }

        public static Key Standing(float hipHeight, Vector3 feet, Vector3 facing, float stoop)
        {
            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized;   // the subject's right
            return new Key
            {
                hips = feet + Vector3.up * (hipHeight - 0.03f - stoop * 0.1f) - facing * stoop * 0.12f, up = (Vector3.up + facing * stoop * 0.5f).normalized, fwd = facing, curl = 6 + stoop * 40,
                handL = feet - side * 0.27f + Vector3.up * 0.78f + facing * (0.03f + stoop * 0.25f), handR = feet + side * 0.27f + Vector3.up * 0.78f + facing * (0.03f + stoop * 0.25f),
                footL = feet - side * 0.11f + Vector3.up * 0.09f, footR = feet + side * 0.11f + Vector3.up * 0.09f,
                palmL = side, palmR = -side, fingersL = Vector3.down, fingersR = Vector3.down,
            };
        }

        /// <summary>How much of the cell's light is left at each moment of the escape: three blackouts on the way to the glass.</summary>
        public static float ExitLight(float t)
        {
            if (t < 1.2f) return 1;
            if (t < Slam - 0.03f) return (t > 1.2f && t < 1.44f) || (t > 1.68f && t < 1.9f) || t > 2.1f ? 0.015f : 1f;
            if (t < Slam + 0.1f) return 1.5f;                                   // the blow lands in a flash
            float aftershock = Mathf.Exp(-(t - Slam) * 1.7f);
            return 1f - aftershock * (0.5f + 0.45f * Mathf.Cos((t - Slam) * 25f));
        }

        static void Hold(List<Key> keys, Key k, float from, float to) { k.t = from; keys.Add(k); k.t = to; keys.Add(k); }

        /// <summary>
        /// The crossing. <paramref name="start"/> is the pose it begins from inside the screen, <paramref name="stand"/>
        /// the floor point in the room where it ends. Heights of the desk and the glass come from the survey.
        /// It does not walk to the glass: the light fails three times and each time it is nearer. Then it puts its
        /// hands through the picture, closes them on the two sides of the real monitor and hauls itself out.
        /// </summary>
        public static List<Key> ExitKeys(GateWire w, float hipHeight, Key start, Key leaning, Vector3 stand)
        {
            float half = w.size.y * 0.5f, wide = w.size.x * 0.5f, desk = w.desk.y, floor = Realm.FloorY;
            Vector3 toSeat = new Vector3(w.seat.x - stand.x, 0, w.seat.z - stand.z).normalized;
            float dir = stand.x >= w.seat.x ? 1 : -1;                       // which side of the desk it leaves by
            var keys = new List<Key>();
            Key k = start; k.t = 0; keys.Add(k);
            Hold(keys, leaning, 0.75f, 1.21f);
            // first blackout: on its feet in front of the chair
            k = Standing(hipHeight, new Vector3(0.07f, floor, 1.62f), Vector3.back, 0.3f); k.twist = 7;
            k.hips = new Vector3(0.07f, floor + 0.74f, 1.62f); k.up = new Vector3(0, 0.8f, -0.6f); k.curl = 24;
            Hold(keys, k, 1.43f, 1.69f);
            // second: half the distance gone, one arm already coming up
            k = Standing(hipHeight, new Vector3(-0.06f, floor, 1.12f), Vector3.back, 0.4f); k.twist = -9;
            k.hips = new Vector3(-0.06f, floor + 0.66f, 1.14f); k.up = new Vector3(0, 0.66f, -0.75f); k.curl = 26;
            k.handR = new Vector3(-0.2f, -0.2f, 0.42f); k.palmR = Vector3.back; k.fingersR = Vector3.up;
            k.footL = new Vector3(0.12f, floor + 0.09f, 0.98f);
            Hold(keys, k, 1.89f, 2.11f);
            // third: at the glass, both arms drawn back
            k = new Key
            {
                t = 2.26f, hips = new Vector3(0, floor + 0.8f, 0.84f), up = new Vector3(0, 0.78f, -0.62f), fwd = new Vector3(0, -0.62f, -0.78f), curl = 2,
                handL = new Vector3(0.34f, 0.2f, 0.44f), handR = new Vector3(-0.33f, 0.16f, 0.48f),
                footL = new Vector3(0.14f, floor + 0.09f, 0.86f), footR = new Vector3(-0.15f, floor + 0.09f, 1.08f),
                palmL = Vector3.back, palmR = Vector3.back, fingersL = Vector3.up, fingersR = new Vector3(-0.3f, 1, 0),
            };
            keys.Add(k);
            // the blow: both palms flat on the glass, the face behind them
            k.t = Slam; k.hips = new Vector3(0, floor + 0.76f, 0.76f); k.up = new Vector3(0, 0.7f, -0.71f); k.fwd = new Vector3(0, -0.71f, -0.7f); k.curl = 12;
            k.handL = new Vector3(wide * 0.56f, half * 0.35f, 0.012f); k.handR = new Vector3(Impact.Slam.x, Impact.Slam.y, 0.012f);
            keys.Add(k);
            // leaning its weight into it; the struck hand drags down
            k.t = 2.9f; k.hips = new Vector3(0.02f, floor + 0.78f, 0.7f); k.curl = 17; k.twist = 5;
            k.handR = new Vector3(Impact.Slam.x - 0.02f, -half * 0.5f, 0.012f); k.fingersR = new Vector3(-0.5f, 0.8f, 0); keys.Add(k);
            // both hands slide out to the edges of the picture
            k.t = 3.3f; k.twist = -4; k.hips = new Vector3(-0.01f, floor + 0.82f, 0.6f);
            k.handL = new Vector3(wide * 0.74f, 0.0f, 0.012f); k.fingersL = new Vector3(-0.25f, 0.95f, 0);
            k.handR = new Vector3(-wide * 0.74f, -0.03f, 0.012f); k.fingersR = new Vector3(0.25f, 0.95f, 0); keys.Add(k);
            k.t = 3.58f; k.twist = -8; k.hips += new Vector3(-0.03f, 0.035f, -0.052f);
            k.handR = new Vector3(-wide - 0.025f, 0, -0.064f); k.palmR = Vector3.right; k.fingersR = Vector3.forward;
            k.handL = new Vector3(wide * 0.88f, 0.03f, -0.02f); keys.Add(k);
            // through, and closed on the two sides of the monitor: palms on its flanks, fingers round the back
            k.t = 3.8f; k.twist = 0; k.hips = new Vector3(0, floor + 0.9f, 0.5f); k.up = new Vector3(0, 0.62f, -0.78f); k.fwd = new Vector3(0, -0.78f, -0.62f); k.curl = 10;
            k.handL = new Vector3(wide + 0.025f, 0.05f, -0.064f); k.palmL = Vector3.left; k.fingersL = Vector3.forward;
            k.elbowL = new Vector3(wide + 0.16f, -0.17f, 0.16f); k.elbowR = new Vector3(-wide - 0.16f, -0.21f, 0.16f);
            k.footL = new Vector3(0.14f, floor + 0.09f, 0.7f); k.footR = new Vector3(-0.15f, floor + 0.09f, 0.9f);
            keys.Add(k);
            // it pulls: the head comes through between its own arms, turned up at you
            k.t = 4.55f; k.hips = new Vector3(0, -0.11f, 0.33f); k.up = new Vector3(0, 0.16f, -0.99f); k.fwd = new Vector3(0, -0.99f, -0.16f); k.curl = -7;
            k.elbowL = new Vector3(wide + 0.22f, -0.16f, 0.04f); k.elbowR = new Vector3(-wide - 0.22f, -0.14f, 0.08f);
            k.footL = new Vector3(0.13f, -1.0f, 0.5f); k.footR = new Vector3(-0.14f, -0.92f, 0.56f);
            keys.Add(k);
            // shoulders out, the body turning for the side of the desk it will leave by; the near hand lets go and finds the desk
            k.t = 5.4f; k.hips = new Vector3(dir * 0.03f, -0.1f, 0.08f); k.up = new Vector3(dir * 0.86f, -0.2f, -0.47f); k.fwd = new Vector3(dir * 0.1f, -0.97f, -0.22f); k.curl = -14; k.twist = dir * -8;
            Vector3 near = new Vector3(dir * (wide * 0.5f + 0.36f), desk + 0.025f, -0.3f);
            Vector3 flat = new Vector3(dir * 0.5f, 0, -0.85f);
            if (dir > 0) { k.handL = near; k.palmL = Vector3.down; k.fingersL = flat; k.elbowL = near + new Vector3(dir * 0.2f, 0.3f, 0.1f); k.elbowR = new Vector3(-wide - 0.16f, -0.13f, 0.12f); }
            else { k.handR = near; k.palmR = Vector3.down; k.fingersR = flat; k.elbowR = near + new Vector3(dir * 0.2f, 0.3f, 0.1f); k.elbowL = new Vector3(wide + 0.16f, -0.13f, 0.12f); }
            k.footL = new Vector3(0.12f, -0.6f, 0.62f); k.footR = new Vector3(-0.12f, -0.5f, 0.7f);
            keys.Add(k);
            // the hips are through; it lies along the desk, dragging its legs out of the picture behind it
            k.t = 6.3f; k.hips = new Vector3(dir * 0.22f, desk + 0.17f, -0.16f); k.up = new Vector3(dir * 0.97f, 0.08f, -0.22f); k.fwd = new Vector3(dir * 0.05f, -0.98f, -0.18f); k.curl = -12; k.twist = 0;
            Vector3 far = new Vector3(dir * (wide * 0.5f + 0.08f), desk + 0.025f, -0.36f);
            // The leading palm bears the weight while the other hand leaves the glass.
            if (dir > 0) { k.handL = near; k.handR = far; k.palmR = Vector3.down; k.fingersR = flat; } else { k.handR = near; k.handL = far; k.palmL = Vector3.down; k.fingersL = flat; }
            k.elbowL = k.handL + new Vector3(-0.12f, 0.3f, 0.12f); k.elbowR = k.handR + new Vector3(0.12f, 0.3f, 0.12f);
            k.footL = new Vector3(0.1f, -0.06f, 0.42f); k.footR = new Vector3(-0.1f, -0.1f, 0.6f);
            keys.Add(k);
            // on hands and knees at the end of the desk
            Vector3 edge = new Vector3(dir * (wide + 0.42f), desk, -0.3f);
            k.t = 7.2f; k.hips = edge + new Vector3(-dir * 0.12f, 0.3f, 0.02f); k.up = new Vector3(dir * 0.82f, 0.38f, -0.2f); k.fwd = new Vector3(dir * 0.4f, -0.9f, -0.1f); k.curl = 18;
            k.handL = edge + new Vector3(dir * 0.28f, 0.02f, -0.13f); k.handR = edge + new Vector3(dir * 0.24f, 0.02f, 0.13f);
            k.palmL = k.palmR = Vector3.down; k.fingersL = k.fingersR = new Vector3(dir, 0, 0);
            k.elbowL = k.handL + new Vector3(0, 0.3f, -0.2f); k.elbowR = k.handR + new Vector3(0, 0.3f, 0.2f);
            k.footL = edge + new Vector3(-dir * 0.42f, 0.08f, 0.1f); k.footR = edge + new Vector3(-dir * 0.48f, 0.08f, -0.14f); keys.Add(k);
            // down off it, crouched, one hand still on the desk
            Vector3 brace = dir > 0 ? k.handR : k.handL;
            Key landing = Standing(hipHeight, stand, toSeat, 0.9f);
            // Lower one foot to its final floor contact before the trailing knee leaves the desk.
            Key step = k; step.t = 7.84f;
            step.hips = Vector3.Lerp(k.hips, landing.hips, 0.56f) + Vector3.down * 0.11f;
            step.up = Vector3.Slerp(k.up, landing.up, 0.58f);
            step.fwd = Vector3.Slerp(k.fwd, landing.fwd, 0.58f);
            if (dir > 0) step.footL = landing.footL; else step.footR = landing.footR;
            keys.Add(step);
            k = landing; k.t = 8.27f; k.hips.y -= 0.22f;
            if (dir > 0) { k.handR = brace; k.palmR = Vector3.down; k.fingersR = new Vector3(dir, 0, 0); }
            else { k.handL = brace; k.palmL = Vector3.down; k.fingersL = new Vector3(dir, 0, 0); }
            keys.Add(k);
            // standing where it will stay
            k = Standing(hipHeight, stand, toSeat, 0.22f); k.t = 8.75f; keys.Add(k);
            k = Standing(hipHeight, stand, toSeat, 0.1f); k.t = ExitLength; keys.Add(k);
            return keys;
        }

        static Vector3 Elbow(Vector3 a, Vector3 b, float u) => a == Vector3.zero ? b : b == Vector3.zero ? a : Vector3.Lerp(a, b, u);

        // Harmonic-mean tangents carry velocity through consecutive pulls. Zero on a hold or
        // reversal, so a wrist cannot overshoot the bezel or drift during a planted interval.
        static float ContactSlope(float before, float after)
        {
            return before * after > 0 ? 2f * before * after / (before + after) : 0;
        }

        static Vector3 Path(Vector3 p, Vector3 a, Vector3 b, Vector3 n, float before, float span, float after, float u)
        {
            Vector3 v = (b - a) / span;
            Vector3 incoming = before > 0 ? (a - p) / before : Vector3.zero;
            Vector3 outgoing = after > 0 ? (n - b) / after : Vector3.zero;
            Vector3 m0 = new Vector3(ContactSlope(incoming.x, v.x), ContactSlope(incoming.y, v.y), ContactSlope(incoming.z, v.z));
            Vector3 m1 = new Vector3(ContactSlope(v.x, outgoing.x), ContactSlope(v.y, outgoing.y), ContactSlope(v.z, outgoing.z));
            float rest = 1 - u;
            return Vector3.Lerp(a, b, u * u * (3 - 2 * u)) + span * u * rest * (rest * m0 - u * m1);
        }

        public static Key Blend(List<Key> keys, float t, bool continuousPull = false, bool crawl = false)
        {
            if (t <= keys[0].t) return keys[0];
            for (int i = 0; i + 1 < keys.Count; i++)
            {
                Key a = keys[i], b = keys[i + 1];
                if (t > b.t) continue;
                float u = Mathf.SmoothStep(0, 1, (t - a.t) / Mathf.Max(0.001f, b.t - a.t));
                var pose = new Key
                {
                    t = t, hips = Vector3.Lerp(a.hips, b.hips, u), up = Vector3.Slerp(a.up.normalized, b.up.normalized, u), fwd = Vector3.Slerp(a.fwd.normalized, b.fwd.normalized, u),
                    curl = Mathf.Lerp(a.curl, b.curl, u), twist = Mathf.Lerp(a.twist, b.twist, u), plantedFeet = Mathf.Lerp(a.plantedFeet, b.plantedFeet, u),
                    handL = Vector3.Lerp(a.handL, b.handL, u), handR = Vector3.Lerp(a.handR, b.handR, u), footL = Vector3.Lerp(a.footL, b.footL, u), footR = Vector3.Lerp(a.footR, b.footR, u),
                    palmL = Vector3.Slerp(a.palmL, b.palmL, u), palmR = Vector3.Slerp(a.palmR, b.palmR, u), fingersL = Vector3.Slerp(a.fingersL, b.fingersL, u), fingersR = Vector3.Slerp(a.fingersR, b.fingersR, u),
                    elbowL = Elbow(a.elbowL, b.elbowL, u), elbowR = Elbow(a.elbowR, b.elbowR, u), elbowWeight = Mathf.Lerp(a.elbowL == Vector3.zero ? 0 : 1, b.elbowL == Vector3.zero ? 0 : 1, u),
                };
                if (crawl || (continuousPull && a.t >= Slam))
                {
                    Key p = i > 0 ? keys[i - 1] : a, n = keys[Mathf.Min(i + 2, keys.Count - 1)];
                    float dt = b.t - a.t, phase = (t - a.t) / dt;
                    Vector3 Through(Vector3 prev, Vector3 start, Vector3 end, Vector3 next) =>
                        Path(prev, start, end, next, a.t - p.t, dt, n.t - b.t, phase);
                    pose.hips = Through(p.hips, a.hips, b.hips, n.hips);
                    pose.handL = Through(p.handL, a.handL, b.handL, n.handL);
                    pose.handR = Through(p.handR, a.handR, b.handR, n.handR);
                    pose.footL = Through(p.footL, a.footL, b.footL, n.footL);
                    pose.footR = Through(p.footR, a.footR, b.footR, n.footR);
                    if (a.t < 7.2f)
                    {
                        pose.up = Through(p.up, a.up, b.up, n.up).normalized;
                        pose.fwd = Through(p.fwd, a.fwd, b.fwd, n.fwd).normalized;
                    }
                    // Lift the free palm clear of the edge before setting it onto the desktop.
                    float lift = 0.075f * Mathf.Sin(Mathf.PI * phase) * Mathf.Sin(Mathf.PI * phase);
                    if (crawl)
                    {
                        float strideL = Vector3.Distance(a.handL, b.handL), strideR = Vector3.Distance(a.handR, b.handR);
                        pose.handL.y += lift * Mathf.Clamp01(strideL / 0.3f);
                        pose.handR.y += lift * Mathf.Clamp01(strideR / 0.3f);
                    }
                    else if (a.t == 4.55f || a.t == 5.4f)
                    {
                        if (a.handL != b.handL) pose.handL.y += lift;
                        else pose.handR.y += lift;
                    }
                }
                return pose;
            }
            return keys[keys.Count - 1];
        }

        /// <summary>Puts a puppet into a key. Everything except the head, which each subject aims for itself.</summary>
        public static void Pose(Puppet man, in StageFrame f, Key k, float breath, bool crawl = false)
        {
            man.root.localPosition = Vector3.zero; man.root.localRotation = Quaternion.identity;
            man.Begin();
            man.Body(f.P(k.hips), f.Q(k.fwd, k.up));
            man.Bend(k.curl + breath * 0.9f, k.twist, 0);
            Quaternion frame = man.ChestFrame;
            Vector3 right = frame * Vector3.right, back = frame * Vector3.back, down = frame * Vector3.down;
            Vector3 hintL = man.Start(Limb.LeftArm).position - right * 0.35f + back * 0.3f + down * 0.25f, hintR = man.Start(Limb.RightArm).position + right * 0.35f + back * 0.3f + down * 0.25f;
            float ew = k.elbowL != Vector3.zero && k.elbowWeight <= 0 ? 1 : k.elbowWeight;
            if (k.elbowL != Vector3.zero) hintL = Vector3.Lerp(hintL, f.P(k.elbowL), ew);
            if (k.elbowR != Vector3.zero) hintR = Vector3.Lerp(hintR, f.P(k.elbowR), ew);
            man.Reach(Limb.LeftArm, f.P(k.handL), hintL);
            man.Reach(Limb.RightArm, f.P(k.handR), hintR);
            Quaternion hip = man.BodyFrame;
            Plane? kneeSupport = null;
            float kneel = crawl ? Ease.InOut(1.35f, 1.83f, k.t) : 0;
            if (kneel > 0)
            {
                float height = f.wire.desk.y + .065f - .55f * (1 - kneel);
                kneeSupport = new Plane(f.V(Vector3.up), f.P(Vector3.up * height));
            }
            float spread = Mathf.Lerp(.12f, 1.4f, kneel);
            man.Reach(Limb.LeftLeg, f.P(k.footL), man.Start(Limb.LeftLeg).position + hip * new Vector3(-spread, 0.1f, 1f), kneeSupport);
            man.Reach(Limb.RightLeg, f.P(k.footR), man.Start(Limb.RightLeg).position + hip * new Vector3(spread, 0.1f, 1f), kneeSupport);
            man.Plant(Limb.LeftArm, f.V(k.fingersL), f.V(k.palmL));
            man.Plant(Limb.RightArm, f.V(k.fingersR), f.V(k.palmR));
            Vector3 toes = Vector3.Slerp(hip * new Vector3(0, -0.25f, 1), f.V(Vector3.back), k.plantedFeet);
            Vector3 soles = Vector3.Slerp(hip * Vector3.down, f.V(Vector3.down), k.plantedFeet);
            if (kneel > 0)
            {
                Vector3 trail = -Vector3.ProjectOnPlane(k.up, Vector3.up).normalized;
                toes = Vector3.Slerp(toes, f.V(trail), kneel);
                soles = Vector3.Slerp(soles, f.V(Vector3.up), kneel);
            }
            man.Plant(Limb.LeftLeg, toes, soles);
            man.Plant(Limb.RightLeg, toes, soles);
        }

        /// <summary>The same continuous contact timeline plays in both directions.</summary>
        public static float CrossingTime(GateWire w)
        {
            float t = w.Is(Cue.Return) ? ExitLength - w.cueTime : w.cueTime;
            return Mathf.Clamp(t, 0, ExitLength);
        }
    }

    // =====================================================================================  THE WATCHER
    /// <summary>
    /// The seated man. He keeps his eyes on the real head position sent by the headset, and when the record is
    /// accepted he comes through the glass: the PC draws what is still inside, the headset what is already out.
    /// </summary>
    public sealed class WatcherActor
    {
        public const float ExitLength = Figure.ExitLength, Slam = Figure.Slam;
        public const float CrawlLength = 2.15f;
        readonly Puppet man;
        readonly EyeRig eyes;
        readonly SkinnedMeshRenderer jacket;
        readonly int sleeveLeft, sleeveRight, hemLeft, hemRight, tailFront, tailBack;
        readonly bool room;
        readonly Transform[] collar = new Transform[2];
        readonly Transform ring;
        readonly Material iron;
        static Mesh collarMesh;
        List<Figure.Key> exitKeys;
        bool keysForCrawl;
        Vector3 keyDesk, keySeat, keyStand;
        Vector2 keySize;
        Vector3 gaze; bool hasGaze;
        const float RingRadius = 0.078f;

        public WatcherActor(Kit kit, Transform parent, bool room)
        {
            this.room = room;
            int layer = room ? Realm.RoomLayer : Realm.ScreenLayer;
            uint light = room ? Realm.RoomLight : Realm.ScreenLight;
            man = new Puppet(kit.catalog.Get<GameObject>("subject/Watcher"), parent, "The Watcher", 1.8f, kit.catalog.Get<Material>("submat/Watcher"), layer, light,
                new Dictionary<string, Material> {
                    { "InterviewerFace", kit.catalog.Get<Material>("submat/WatcherHead") },
                    { "InterviewerEyes", kit.catalog.Get<Material>("submat/WatcherEyes") }
                });
            eyes = new EyeRig(man);
            foreach (var renderer in man.renderers)
            {
                if (!(renderer is SkinnedMeshRenderer skin)) continue;
                var mesh = skin.sharedMesh;
                int left = mesh.GetBlendShapeIndex("SleeveLeft");
                if (left < 0) continue;
                sleeveLeft = left;
                sleeveRight = mesh.GetBlendShapeIndex("SleeveRight");
                hemLeft = mesh.GetBlendShapeIndex("HemLeft");
                hemRight = mesh.GetBlendShapeIndex("HemRight");
                tailFront = mesh.GetBlendShapeIndex("CoatTailFront");
                tailBack = mesh.GetBlendShapeIndex("CoatTailBack");
                if (sleeveRight >= 0 && hemLeft >= 0 && hemRight >= 0 && tailFront >= 0 && tailBack >= 0) jacket = skin;
                break;
            }
            // The archived collar puzzle has a physical mark on each side.
            iron = kit.Own(new Material(kit.Mat("iron")));
            iron.SetColor("_BaseColor", new Color(0.4f, 0.41f, 0.43f)); iron.SetFloat("_RoughnessScale", 0.7f);
            ring = Kit.Node(man.root, "Restraint collar", Vector3.zero, layer);
            if (!collarMesh) collarMesh = CollarMesh();
            ring.gameObject.AddComponent<MeshFilter>().sharedMesh = collarMesh;
            var band = ring.gameObject.AddComponent<MeshRenderer>();
            band.sharedMaterial = iron; band.renderingLayerMask = light;
            // the lock sits on the nape; two rivets either side of the throat
            kit.Box(ring, "Lock", new Vector3(0, 0, RingRadius + 0.008f), new Vector3(0.03f, 0.05f, 0.016f), iron, layer, light);
            for (int e = -1; e <= 1; e += 2) kit.Box(ring, "Rivet", new Vector3(e * 0.022f, 0, -RingRadius - 0.004f), new Vector3(0.008f, 0.008f, 0.006f), iron, layer, light);
            var glyph = kit.Mat("glyph");
            for (int i = 0; i < 2; i++)
            {
                // one mark on each side of the collar: each is only readable from its own side of the glass
                collar[i] = Kit.Node(ring, i == 0 ? "HOOK" : "EYE", new Vector3((i == 0 ? -1 : 1) * (RingRadius + 0.0075f), 0, 0), layer);
                Vector2[] pts = i == 0
                    ? new[] { new Vector2(-0.5f, 1), new Vector2(-0.5f, -0.4f), new Vector2(-0.5f, -0.4f), new Vector2(0, -1), new Vector2(0, -1), new Vector2(0.6f, -0.4f), new Vector2(0.6f, -0.4f), new Vector2(0.6f, 0.1f) }
                    : new[] { new Vector2(-1, 0), new Vector2(0, 0.6f), new Vector2(0, 0.6f), new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, -0.6f), new Vector2(0, -0.6f), new Vector2(-1, 0), new Vector2(0, 0.25f), new Vector2(0, -0.25f) };
                for (int k = 0; k + 1 < pts.Length; k += 2)
                {
                    Vector3 a = new Vector3(0, pts[k].y, pts[k].x) * 0.021f, b = new Vector3(0, pts[k + 1].y, pts[k + 1].x) * 0.021f;
                    var stroke = kit.Box(collar[i], "Stroke", (a + b) * 0.5f, new Vector3(0.002f, (b - a).magnitude + 0.004f, 0.004f), glyph, layer, light, false);
                    stroke.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                }
            }
        }

        void Drape(Limb arm, Limb leg, int sleeve, int hem)
        {
            var elbow = man.Mid(arm).position;
            float bend = Vector3.Angle(elbow - man.Start(arm).position, man.End(arm).position - elbow);
            var thigh = man.Mid(leg).position - man.Start(leg).position;
            float forward = Vector3.Dot(thigh.normalized, man.BodyFrame * Vector3.forward);
            jacket.SetBlendShapeWeight(sleeve, 100 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(15, 112, bend)));
            jacket.SetBlendShapeWeight(hem, 100 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .94f, forward)));
        }

        public string Describe() => man.Describe();

        static Mesh CollarMesh()
        {
            // A rolled rim, a recessed band and its inner wall. Clockwise section in radius/height.
            Vector2[] profile = { new Vector2(-0.005f,-0.016f), new Vector2(0,-0.019f), new Vector2(0.003f,-0.016f),
                new Vector2(0,-0.012f), new Vector2(0,0.012f), new Vector2(0.003f,0.016f), new Vector2(0,0.019f), new Vector2(-0.005f,0.016f) };
            const int sides = 64;
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                for (int j = 0; j < profile.Length; j++)
                {
                    Vector2 p = profile[j];
                    vertices.Add(new Vector3(Mathf.Sin(angle) * (RingRadius + p.x), p.y, Mathf.Cos(angle) * (RingRadius + p.x)));
                    uv.Add(new Vector2(i / (float)sides, (p.y + 0.019f) / 0.038f));
                    if (i == sides) continue;
                    int a = i * profile.Length + j, b = i * profile.Length + (j + 1) % profile.Length;
                    triangles.Add(a); triangles.Add(a + profile.Length); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + profile.Length); triangles.Add(b + profile.Length);
                }
            }
            var mesh = new Mesh { name = "Rolled collar" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); return mesh;
        }

        /// <summary>Seated in the wheelchair: hands over the ends of the armrests, feet on the footplates.</summary>
        static Figure.Key InChair(float lean)
        {
            var k = Figure.Seated(Layout.Chair, lean, 0.672f);
            Vector3 c = Layout.Chair;
            k.handL = c + new Vector3(0.276f, 0.951f, -0.23f - lean * 0.055f);
            k.handR = c + new Vector3(-0.277f, 0.951f, -0.247f - lean * 0.045f);
            k.elbowL = c + new Vector3(0.31f, 0.93f, 0.23f); k.elbowR = c + new Vector3(-0.31f, 0.93f, 0.23f);
            k.footL = c + new Vector3(0.146f, 0.232f, -0.435f); k.footR = c + new Vector3(-0.146f, 0.232f, -0.415f);
            k.plantedFeet = 1;
            return k;
        }

        public static Vector3 CrawlRest(GateWire w)
        {
            float side = w.watch.x >= w.seat.x ? 1f : -1f;
            return new Vector3(side * (w.size.x * 0.5f + 0.22f), w.desk.y + 0.20f, -0.31f);
        }

        // A push off the chair and three alternating palm contacts. All targets are in
        // monitor metres; a planted hand keeps the same point as the pelvis passes it.
        // The turn follows the surveyed clear side of the seat before the head reaches it.
        static List<Figure.Key> CrawlKeys(GateWire w)
        {
            var keys = new List<Figure.Key>(11);
            var k = InChair(0);
            keys.Add(k);
            float side = w.watch.x >= w.seat.x ? 1 : -1;
            float lane = Mathf.Min(0.15f, w.size.x * 0.32f);
            float sill = -w.size.y * 0.12f, palm = w.desk.y + 0.033f;
            Vector3 rest = CrawlRest(w);
            Vector3 lead = new Vector3(side * lane, palm, -0.105f);
            Vector3 follow = new Vector3(-side * lane, palm, -0.285f);
            Vector3 reach = new Vector3(rest.x + side * 0.19f, palm, rest.z - 0.08f);
            Vector3 finalPalm = new Vector3(rest.x + side * 0.48f, palm, rest.z + 0.08f);
            void Step(float t, Vector3 hips, Vector3 axis, Vector3 frontHand, Vector3 backHand, Vector3 frontFoot, Vector3 backFoot)
            {
                var up = axis.normalized;
                var across = Vector3.Cross(up, Vector3.up).normalized;
                k = new Figure.Key {
                    t = t, hips = hips, up = up, fwd = Vector3.Cross(across, up).normalized * -1f, curl = 4,
                    handL = side > 0 ? frontHand : backHand, handR = side > 0 ? backHand : frontHand,
                    footL = side > 0 ? frontFoot : backFoot, footR = side > 0 ? backFoot : frontFoot,
                    palmL = Vector3.down, palmR = Vector3.down,
                    fingersL = Vector3.ProjectOnPlane(up, Vector3.up).normalized, fingersR = Vector3.ProjectOnPlane(up, Vector3.up).normalized
                };
                keys.Add(k);
            }
            Vector3 Foot(float x, float y, float z) => new Vector3(side * x, y, z);
            Vector3 seatLead = side > 0 ? k.handL : k.handR, seatFollow = side > 0 ? k.handR : k.handL;
            Step(0.16f, new Vector3(0,-0.51f,1.86f), new Vector3(0,.83f,-.55f),
                seatLead, seatFollow, Foot(.14f,-1.01f,1.51f), Foot(-.14f,-1.01f,1.51f));
            Step(0.43f, new Vector3(0,-0.38f,1.38f), new Vector3(0,.48f,-.88f),
                Foot(lane,-.30f,.56f), Foot(-lane,-.31f,.86f), Foot(.14f,-1.00f,1.50f), Foot(-.14f,-.91f,1.72f));
            Step(0.62f, new Vector3(0,sill-.19f,1.04f), new Vector3(0,.32f,-.95f),
                Foot(lane,sill,.025f), Foot(-lane,-.26f,.54f), Foot(.14f,-.79f,1.52f), Foot(-.14f,-.81f,1.39f));
            Step(0.73f, new Vector3(0,sill-.12f,.89f), new Vector3(0,.23f,-.97f),
                lead, Foot(-lane,-.24f,.34f), Foot(.13f,-.63f,1.48f), Foot(-.13f,-.68f,1.21f));
            Step(0.86f, new Vector3(0,sill-.08f,.67f), new Vector3(side*.04f,.17f,-.98f),
                lead, Foot(-lane,sill,.015f), Foot(.13f,-.50f,1.33f), Foot(-.13f,-.48f,1.05f));
            Step(0.99f, new Vector3(0,sill-.05f,.47f), new Vector3(side*.10f,.12f,-.99f),
                lead, follow, Foot(.13f,-.39f,1.15f), Foot(-.14f,-.29f,.94f));
            Step(1.25f, new Vector3(side*.045f,sill-.015f,.16f), new Vector3(side*.46f,.07f,-.89f),
                reach, follow, Foot(.13f,-.24f,.67f), Foot(-.13f,-.20f,.77f));
            Step(1.52f, new Vector3(side*.16f,w.desk.y+.18f,-.10f), new Vector3(side*.78f,.10f,-.62f),
                reach, follow, Foot(.09f,sill,.41f), Foot(-.13f,sill-.02f,.28f));
            Step(1.82f, new Vector3(rest.x*.69f,rest.y+.025f,-.24f), new Vector3(side*.96f,.16f,-.25f),
                reach, finalPalm, Foot(.06f,sill,.19f), Foot(-.12f,sill-.018f,-.14f));
            Step(CrawlLength, rest, new Vector3(side*.98f,.17f,-.10f),
                rest + new Vector3(side*.46f,-.167f,-.23f), finalPalm,
                rest + new Vector3(-side*.43f,-.13f,-.14f), Foot(-.12f,palm,-.14f));
            return keys;
        }

        public static Vector3 Focus(GateWire w)
        {
            var e = w.entities[Subject.Watcher];
            if ((Place)e.place == Place.Room) return new Vector3(w.watch.x, w.FloorY + 1.67f, w.watch.z);
            return Layout.Chair + new Vector3(0, 1.445f, -0.147f);
        }

        public void Apply(in StageFrame f)
        {
            var w = f.wire; var e = w.entities[Subject.Watcher];
            var place = (Place)e.place;
            bool crossing = (w.Is(Cue.Exit) || w.Is(Cue.Return)) && w.cueEntity == Subject.Watcher;
            bool visible = room ? (place == Place.Room || crossing) : (w.cell == Subject.Watcher && w.view != (int)View.Site && (place == Place.Prison || crossing)) || (crossing && w.view == (int)View.Window);
            man.Show(visible);
            if (!visible) return;

            Figure.Key k;
            Vector3 stand = new Vector3(w.watch.x, w.FloorY, w.watch.z);
            bool crawl = w.lockTrial && (w.Is(Cue.Exit) || place == Place.Room);
            if (crossing || crawl)
            {
                if (exitKeys == null || keysForCrawl != crawl || keySize != w.size || keyDesk != w.desk || keyStand != stand || keySeat != w.seat)
                {
                    exitKeys = crawl ? CrawlKeys(w) : Figure.ExitKeys(w, man.hipHeight, InChair(0), InChair(1), stand);
                    keysForCrawl = crawl;
                    keyDesk = w.desk; keySize = w.size; keySeat = w.seat; keyStand = stand;
                }
                float poseTime = crawl && !crossing ? CrawlLength : Figure.CrossingTime(w);
                k = Figure.Blend(exitKeys, poseTime, true, crawl);
            }
            else if (place == Place.Room)
            {
                Vector3 toSeat = new Vector3(w.seat.x - stand.x, 0, w.seat.z - stand.z).normalized;
                k = Figure.Standing(man.hipHeight, stand, toSeat, 0.1f + 0.03f * Mathf.Sin(w.time * 0.6f));
            }
            else
            {
                k = InChair(0);
            }
            float slack = w.Is(Cue.Collapse) && w.cueEntity == Subject.Watcher ? Ease.InOut(0.12f, 1.15f, w.cueTime) : 0;
            if (slack > 0)
            {
                k.hips += new Vector3(0.055f, -0.07f, -0.04f) * slack;
                k.curl += 43 * slack; k.twist -= 14 * slack;
                k.handR += new Vector3(-0.06f, -0.31f, -0.06f) * slack;
            }
            Figure.Pose(man, f, k, Mathf.Sin(w.time * 1.35f), crawl);
            float t = Figure.CrossingTime(w);
            if (jacket)
            {
                Drape(Limb.LeftArm, Limb.LeftLeg, sleeveLeft, hemLeft);
                Drape(Limb.RightArm, Limb.RightLeg, sleeveRight, hemRight);
                // Sample the same recent motion on both displays, including after reconnection.
                float drag = 0;
                if (!crawl && crossing && t > 3.3f)
                {
                    float previous = t + (w.Is(Cue.Return) ? .14f : -.14f);
                    var lag = Figure.Blend(exitKeys, previous, true).hips - k.hips;
                    drag = Mathf.Clamp(Vector3.Dot(f.V(lag), man.BodyFrame * Vector3.forward) * 8, -1, 1);
                }
                jacket.SetBlendShapeWeight(tailFront, 100 * Mathf.Max(0, drag));
                jacket.SetBlendShapeWeight(tailBack, 100 * Mathf.Max(0, -drag));
            }
            bool leftReleasesFirst = stand.x >= w.seat.x;
            float Contact(float start, bool first) => Ease.InOut(start, start + 0.27f, t)
                * (1f - Ease.InOut(first ? 4.56f : 5.4f, first ? 4.93f : 5.83f, t));
            float rest = place == Place.Prison && !crossing ? 0.26f : 0.08f;
            man.Grip(Limb.LeftArm, crossing ? Contact(3.78f, leftReleasesFirst) : rest);
            man.Grip(Limb.RightArm, crossing ? Contact(3.54f, !leftReleasesFirst) : rest);

            // his attention never leaves the real viewer
            // The eyes are on you at once and stay there; the head comes round after them and never quite
            // squares up, so the last of every look is done by the eyes alone.
            Vector3 eye = f.Eye;
            gaze = hasGaze && !crossing ? Vector3.Lerp(gaze, eye, 1 - Mathf.Exp(-f.dt * 2.4f)) : eye; hasGaze = true;
            float tilt = crawl ? 0 : crossing ? Mathf.Sin(w.cueTime * 2.7f) * 9f : Mathf.Sin(w.time * 0.31f) * 1.25f;
            man.Look(gaze, (crossing ? 1f : 0.8f) * (1 - slack), 80, 82, tilt);
            bool stare = crossing || place == Place.Room;
            float question = !stare && w.observed ? (0.5f + 0.5f * Mathf.Sin(w.time * 0.87f)) * (1-slack) : 0;
            eyes.Aim(eye + f.V(EyeRig.Fixation(w.time)), Mathf.Max(slack, EyeRig.Blink(w.time, stare)), question);

            float blood = w.Is(Cue.Exit) && w.cueEntity == Subject.Watcher ? Mathf.Clamp01((w.cueTime - Slam) * 4f) : (place != Place.Prison || w.blood > 0.5f ? 1 : 0);
            man.SetProperty("_Blood", w.lockTrial ? 0 : blood * 0.68f);
            // 2 keeps the physical plane and the scanned fabric on both sides during the crawl.
            man.SetProperty("_GateClip", crossing ? (crawl ? 2 : 1) : 0);
            // the collar sits where neck meets skull and follows the neck more than the turning head
            Quaternion neckFrame = Quaternion.Slerp(man.ChestFrame, man.HeadFrame, 0.5f);
            ring.position = man.Head.position + neckFrame * new Vector3(0, 0.012f, 0.006f);
            ring.rotation = neckFrame * Quaternion.Euler(-8, 0, 0);
            ring.gameObject.SetActive(!w.lockTrial);
            iron.SetFloat("_GateClip", crossing ? 1 : 0);
            for (int i = 0; i < 2; i++) collar[i].gameObject.SetActive(place == Place.Prison && !crossing && !w.lockTrial);
        }
    }

    // =====================================================================================  THE IMITATOR
    /// <summary>
    /// A faceless lay figure that does what the real viewer does, as a mirror would: turn your head and it turns
    /// its own, raise the controller and it raises a hand. After the first record it starts a fraction ahead of
    /// you. In the room it stops being a mirror and becomes a copy standing beside you, facing where you face, so
    /// that when you turn to look at it you only ever find the back of its head.
    /// </summary>
    public sealed class ImitatorActor
    {
        public const float MirrorLength = 4.0f, Arrive = 2.3f;
        readonly Puppet body;
        readonly bool room;
        readonly Transform[] marks = new Transform[3];
        Vector3 aim; bool hasAim;
        public static readonly Vector3 Stool = new Vector3(0, Realm.FloorY, 2.95f);
        public static Vector3 HeadPoint => Stool + new Vector3(0, 1.27f, -0.06f);

        /// <summary>The three marks on the walls of its cell. It has to face each one, which means you have to turn away.</summary>
        public static Vector3 Mark(int i)
        {
            Vector3 h = HeadPoint;
            switch (i)
            {
                case 0: return h + new Vector3(-1.75f, 0.2f, -1.15f);
                case 1: return h + new Vector3(1.75f, 0.2f, -1.15f);
                default: return h + new Vector3(0.1f, 1.45f, -0.95f);
            }
        }

        /// <summary>Where a mirror image of the viewer's head would be looking.</summary>
        public static Vector3 MirrorDirection(Vector3 forward) => new Vector3(forward.x, forward.y, -forward.z).normalized;

        public static Vector3 Focus(GateWire w)
        {
            return (Place)w.entities[Subject.Imitator].place == Place.Room ? w.Beside + Vector3.up * 1.5f : HeadPoint;
        }

        public ImitatorActor(Kit kit, Transform parent, bool room)
        {
            this.room = room;
            int layer = room ? Realm.RoomLayer : Realm.ScreenLayer;
            uint light = room ? Realm.RoomLight : Realm.ScreenLight;
            body = new Puppet(kit.catalog.Get<GameObject>("subject/Imitator"), parent, "The Imitator", 1.78f, kit.catalog.Get<Material>("submat/Imitator"), layer, light);
            if (room) return;
            var glyph = kit.Mat("glyph");
            for (int i = 0; i < 3; i++)
            {
                marks[i] = Kit.Node(parent, "Wall mark " + i, Mark(i), layer);
                marks[i].localRotation = Quaternion.LookRotation(HeadPoint - Mark(i));
                for (int k = 0; k < 3 + i; k++)
                {
                    float a = k * Mathf.PI * 2 / (3 + i), b = (k + 1) * Mathf.PI * 2 / (3 + i);
                    Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 0.11f, q = new Vector3(Mathf.Cos(b), Mathf.Sin(b)) * 0.11f;
                    var s = kit.Box(marks[i], "Stroke", (p + q) * 0.5f, new Vector3(0.012f, (q - p).magnitude + 0.012f, 0.006f), glyph, layer, light, false);
                    s.localRotation = Quaternion.FromToRotation(Vector3.up, (q - p).normalized);
                }
            }
        }

        public void Apply(in StageFrame f)
        {
            var w = f.wire; var e = w.entities[Subject.Imitator];
            var place = (Place)e.place;
            bool returning = w.Is(Cue.Return) && w.cueEntity == Subject.Imitator;
            bool arriving = w.Is(Cue.Mirror) && w.cueEntity == Subject.Imitator;
            bool inCell = w.cell == Subject.Imitator && w.view != (int)View.Site;
            bool visible = room ? (place == Place.Room && !(arriving && w.cueTime < Arrive)) || returning
                                : inCell && (place == Place.Prison || returning || (arriving && w.cueTime < Arrive));
            body.Show(visible);
            if (!room) for (int i = 0; i < 3; i++) marks[i].gameObject.SetActive(inCell && i <= w.glyph && place != Place.Room);
            if (!visible) return;
            body.SetProperty("_GateClip", returning ? 1 : 0);
            Vector3 beside = w.Beside;
            Vector3 lookAt;
            if (returning)
            {
                var keys = Figure.ExitKeys(w, body.hipHeight, Figure.Seated(Stool, 0, 0.6f), Figure.Seated(Stool, 1, 0.6f), beside);
                Figure.Pose(body, f, Figure.Blend(keys, Figure.CrossingTime(w)), 0);
                lookAt = f.Eye;
            }
            else if (place == Place.Room)
            {
                // a copy, not a mirror: it faces the monitor as you do and turns its head exactly as you turn yours
                var k = Figure.Standing(body.hipHeight, beside, Vector3.forward, 0.04f);
                if (w.handValid)
                {
                    // its right hand goes where yours is, relative to the head
                    Vector3 offset = w.hand - w.eye;
                    k.handR = beside + Vector3.up * (body.headHeight + 0.08f) + offset; k.palmR = Vector3.forward; k.fingersR = Vector3.up;
                }
                Figure.Pose(body, f, k, 0);
                lookAt = body.Head.position + f.V(w.forward) * 2f;
            }
            else
            {
                var k = Figure.Seated(Stool, 0, 0.6f);
                k.hips.x += Mathf.Clamp(w.lean, -0.2f, 0.2f);                        // a mirror image leans to the same side of the glass
                if (arriving)
                {
                    // it gets up, a moment before you would have
                    var up = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 2.5f), Vector3.back, 0.05f); up.t = 0.8f;
                    var near = Figure.Standing(body.hipHeight, new Vector3(0, Realm.FloorY, 1.3f), Vector3.back, 0.2f); near.t = 1.35f;
                    var bent = near; bent.t = 1.85f;
                    bent.hips = new Vector3(0, Realm.FloorY + 0.78f, 1.02f); bent.up = new Vector3(0, 0.66f, -0.75f); bent.fwd = new Vector3(0, -0.75f, -0.66f); bent.curl = 14;
                    bent.handL = new Vector3(0.3f, Realm.FloorY + 0.62f, 0.62f); bent.handR = new Vector3(-0.3f, Realm.FloorY + 0.62f, 0.62f);
                    bent.footL = new Vector3(0.13f, Realm.FloorY + 0.09f, 1.08f); bent.footR = new Vector3(-0.13f, Realm.FloorY + 0.09f, 1.22f);
                    k.t = 0;
                    k = Figure.Blend(new List<Figure.Key> { k, up, near, bent }, w.cueTime);
                }
                if (w.handValid && !arriving)
                {
                    Vector3 rel = w.hand - w.seat;
                    k.handL = HeadPoint + new Vector3(rel.x, rel.y, -rel.z - 0.25f); k.palmL = Vector3.back; k.fingersL = Vector3.up;
                }
                Figure.Pose(body, f, k, 0);
                // once the record is complete it stops copying and simply looks at you
                lookAt = arriving || w.glyph >= 3 ? f.Eye : body.Head.position + f.V(MirrorDirection(w.forward)) * 2f;
            }
            // no easing: the horror of it is that it is exactly on time, and then early
            aim = hasAim ? Vector3.Lerp(aim, lookAt, 1 - Mathf.Exp(-f.dt * (26f + w.lead * 40f))) : lookAt; hasAim = true;
            body.Look(aim, 1, 95, 75, 0);
        }
    }

    // =====================================================================================  THE UNLIT
    /// <summary>
    /// The flayed figure in the dark store. Light holds it; darkness lets it walk. The light is the controller in
    /// the viewer's real hand, shining through the glass into the cell, and later the only light left in the room.
    /// </summary>
    public sealed class UnlitActor
    {
        public const float BlackoutLength = 4.2f, Arrive = 2.3f;
        readonly Puppet body;
        readonly bool room;
        readonly Transform[] marks = new Transform[3];
        Vector3 gaze; bool hasGaze;
        static readonly Vector3[] Steps =
        {
            new Vector3(0.95f, Realm.FloorY, 5.2f), new Vector3(-0.75f, Realm.FloorY, 3.8f), new Vector3(0.5f, Realm.FloorY, 2.45f), new Vector3(-0.08f, Realm.FloorY, 1.12f),
        };

        public static Vector3 Mark(int i)
        {
            switch (i)
            {
                case 0: return new Vector3(-Layout.HalfWidth + 0.03f, 0.25f, 3.1f);
                case 1: return new Vector3(Layout.HalfWidth - 0.03f, 0.55f, 4.5f);
                default: return new Vector3(-0.9f, 0.85f, Layout.Depth - 0.03f);
            }
        }

        public static Vector3 Focus(GateWire w)
        {
            var e = w.entities[Subject.Unlit];
            return (Place)e.place == Place.Room ? w.Lurk + Vector3.up * 1.35f : Steps[Mathf.Clamp(e.pose, 0, 3)] + Vector3.up * 1.4f;
        }

        public UnlitActor(Kit kit, Transform parent, bool room)
        {
            this.room = room;
            int layer = room ? Realm.RoomLayer : Realm.ScreenLayer;
            uint light = room ? Realm.RoomLight : Realm.ScreenLight;
            body = new Puppet(kit.catalog.Get<GameObject>("subject/Unlit"), parent, "The Unlit", 1.86f, kit.catalog.Get<Material>("submat/Unlit"), layer, light);
            if (room) return;
            var paint = kit.Mat("mark_paint");
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = Mark(i);
                Vector3 normal = i == 0 ? Vector3.right : i == 1 ? Vector3.left : Vector3.back;
                marks[i] = Kit.Node(parent, "Painted mark " + i, p, layer);
                marks[i].localRotation = Quaternion.LookRotation(-normal);
                // ASH: three bars. WIRE: a cross in a square. TOOTH: a triangle with a stem.
                Vector2[] pts = i == 0 ? new[] { new Vector2(-1, 0.7f), new Vector2(1, 0.7f), new Vector2(-1, 0), new Vector2(1, 0), new Vector2(-1, -0.7f), new Vector2(1, -0.7f) }
                    : i == 1 ? new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(-1, -1), new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1) }
                    : new[] { new Vector2(-0.8f, 1), new Vector2(0.8f, 1), new Vector2(0.8f, 1), new Vector2(0, -0.4f), new Vector2(0, -0.4f), new Vector2(-0.8f, 1), new Vector2(0, -0.4f), new Vector2(0, -1) };
                for (int k = 0; k + 1 < pts.Length; k += 2)
                {
                    Vector3 a = pts[k] * 0.17f, b = pts[k + 1] * 0.17f;
                    var s = kit.Box(marks[i], "Stroke", (a + b) * 0.5f, new Vector3(0.03f, (b - a).magnitude + 0.03f, 0.004f), paint, layer, light, false);
                    s.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
                }
            }
        }

        public void Apply(in StageFrame f)
        {
            var w = f.wire; var e = w.entities[Subject.Unlit];
            var place = (Place)e.place;
            bool returning = w.Is(Cue.Return) && w.cueEntity == Subject.Unlit;
            bool arriving = w.Is(Cue.Blackout) && w.cueEntity == Subject.Unlit;
            bool inCell = w.cell == Subject.Unlit && w.view != (int)View.Site;
            bool visible = room ? (place == Place.Room && !(arriving && w.cueTime < Arrive)) || returning
                                : inCell && (place == Place.Prison || returning || (arriving && w.cueTime < 1.0f));
            body.Show(visible);
            if (!room) for (int i = 0; i < 3; i++) marks[i].gameObject.SetActive(inCell);
            if (!visible) return;
            body.SetProperty("_GateClip", returning ? 1 : 0);
            Vector3 lurk = w.Lurk;
            if (returning)
            {
                Vector3 inside = Steps[3];
                var start = Figure.Standing(body.hipHeight, inside + Vector3.forward * 0.6f, Vector3.back, 0.3f);
                var keys = Figure.ExitKeys(w, body.hipHeight, start, start, lurk);
                Figure.Pose(body, f, Figure.Blend(keys, Figure.CrossingTime(w)), 0);
            }
            else if (place == Place.Room)
            {
                Vector3 toSeat = new Vector3(w.seat.x - lurk.x, 0, w.seat.z - lurk.z).normalized;
                Figure.Pose(body, f, Figure.Standing(body.hipHeight, lurk, toSeat, 0.3f + 0.04f * Mathf.Sin(w.time * 0.9f)), Mathf.Sin(w.time * 1.7f));
            }
            else
            {
                int step = Mathf.Clamp(e.pose, 0, 3);
                Vector3 feet = Steps[step];
                Vector3 toGlass = new Vector3(-feet.x, 0, -feet.z - 0.6f).normalized;
                var k = Figure.Standing(body.hipHeight, feet, toGlass, 0.2f + step * 0.1f);
                if (step == 3) { k.handL = new Vector3(0.2f, 0.06f, 0.02f); k.handR = new Vector3(-0.22f, -0.02f, 0.02f); k.palmL = k.palmR = Vector3.back; k.fingersL = k.fingersR = Vector3.up; }
                Figure.Pose(body, f, k, Mathf.Sin(w.time * 1.7f));
            }
            Vector3 eye = f.Eye;
            gaze = hasGaze ? Vector3.Lerp(gaze, eye, 1 - Mathf.Exp(-f.dt * 5f)) : eye; hasGaze = true;
            body.Look(gaze, 1, 80, 60, Mathf.Sin(w.time * 0.7f) * 6f);
        }
    }
}
