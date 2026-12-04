using UnityEngine;
using Sculpt = BlackGate.PortalSkeleton.Sculpt;

namespace BlackGate
{
    sealed class SoulBombs
    {
        readonly Transform[,] bodies = new Transform[2, RogueRun.SoulBombCount];
        readonly Mesh mesh;

        public SoulBombs(Kit kit, Transform frame, bool inside, bool outside)
        {
            mesh = MakeRelic();
            var enamel = kit.Own(new Material(kit.Shader("BlackGate/SpectralBone")));
            enamel.SetFloat("_Enamel", 1);
            enamel.SetFloat("_Pull", 1); // also trim the crossing to the finite bezel
            for (int side = 0; side < 2; side++)
            {
                if (side == 0 ? !inside : !outside) continue;
                int layer = side == 0 ? Realm.ScreenLayer : Realm.RoomLayer;
                for (int i = 0; i < RogueRun.SoulBombCount; i++)
                {
                    var body = RogueStage.MeshPart(frame, "Soul bomb " + (i + 1), layer, mesh, enamel).transform;
                    body.gameObject.SetActive(false);
                    bodies[side, i] = body;
                }
            }
        }

        // A fired-glass charge with four brass claws and a waxed fuse. The
        // physical card uses this exact model as its raised enamel illustration.
        internal static Mesh MakeRelic()
        {
            var s = new Sculpt();
            var plum = new Color32(111, 72, 196, 255);
            var metal = new Color32(195, 134, 58, 255);
            var gold = new Color32(254, 211, 121, 255);
            var wick = new Color32(83, 53, 53, 255);
            s.Oval(Vector3.zero, new Vector3(.83f, .85f, .83f), plum);
            s.Oval(Vector3.up * .73f, new Vector3(.35f, .145f, .35f), metal);
            s.Oval(Vector3.up * .845f, new Vector3(.26f, .087f, .26f), gold);
            s.Oval(Vector3.down * .77f, new Vector3(.26f, .12f, .26f), metal);
            s.Oval(new Vector3(.075f, .948f, 0), new Vector3(.065f, .17f, .065f), Quaternion.Euler(0, 0, -24), wick);
            s.Oval(new Vector3(.14f, 1.065f, 0), new Vector3(.072f, .065f, .072f), gold);

            for (int rib = 0; rib < 4; rib++)
            {
                Vector3 prevLeft = default, prevRight = default, prevHigh = default;
                for (int section = 0; section <= 14; section++)
                {
                    float t = section / 14f, theta = Mathf.Lerp(-1.25f, 1.19f, t);
                    float a = rib * Mathf.PI * .5f + (.5f - t) * .87f;
                    Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Vector3 edge = new Vector3(-radial.z, 0, radial.x);
                    Vector3 normal = radial * Mathf.Cos(theta) + Vector3.up * Mathf.Sin(theta);
                    Vector3 p = normal * .85f;
                    float width = .050f + .065f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 2);
                    Vector3 left = p - edge * width, right = p + edge * width, high = p + normal * .037f;
                    if (section > 0)
                    {
                        s.Facet(prevLeft, left, high, metal);
                        s.Facet(prevLeft, high, prevHigh, metal);
                        s.Facet(prevHigh, high, right, gold);
                        s.Facet(prevHigh, right, prevRight, gold);
                    }
                    prevLeft = left; prevRight = right; prevHigh = high;
                }
            }
            return s.Finish("Violet enamel soul charge");
        }

        internal static Quaternion Pose(int slot, float time, float flight)
        {
            Quaternion orbit = Quaternion.Euler(9f * Mathf.Sin(time + slot), time * 31f + 115f * slot, 13f);
            return orbit * Quaternion.Euler(0, 0, 270f * Mathf.SmoothStep(0, 1, flight));
        }

        internal static float Conjured(SoulBombState bomb, float time) =>
            bomb.phase == SoulBombPhase.Orbit && bomb.duration <= 0
                ? Mathf.SmoothStep(0, 1, (time - bomb.at) / .14f) : 1f;

        public void Apply(GateWire w)
        {
            var run = w.rogue;
            float time = w.cueTime;
            bool combat = run.phase == RoguePhase.Wave || run.phase == RoguePhase.Boss;
            for (int i = 0; i < RogueRun.SoulBombCount; i++)
            {
                var bomb = run.soulBombs != null && i < run.soulBombs.Length ? run.soulBombs[i] : null;
                bool flying = bomb != null && bomb.phase == SoulBombPhase.Flying;
                bool visible = combat && bomb != null &&
                    (flying || (run.SoulBombsActive && bomb.phase != SoulBombPhase.Recharging));
                Vector3 p = visible ? run.SoulBombPosition(i, time, w.eye) : Vector3.zero;
                float size = visible ? RogueRun.SoulBombRadius * Conjured(bomb, time) : 0;
                float u = flying ? Mathf.Clamp01((time - bomb.at) / Mathf.Max(.01f, bomb.duration)) : 0;
                Quaternion pose = Pose(i, time, u);
                for (int side = 0; side < 2; side++)
                {
                    Transform body = bodies[side, i];
                    if (!body) continue;
                    bool show = visible && (side == 0
                        ? flying && !bomb.roomFlight && p.z > -size * 1.18f
                        : p.z < size * 1.18f);
                    if (body.gameObject.activeSelf != show) body.gameObject.SetActive(show);
                    if (!show) continue;
                    body.localPosition = p;
                    body.localRotation = pose;
                    body.localScale = Vector3.one * size;
                }
            }
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
