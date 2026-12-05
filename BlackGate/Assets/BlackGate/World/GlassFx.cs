using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    /// <summary>Where the glass was struck, shared by the PC picture and the room so the damage lines up.</summary>
    public static class Impact
    {
        public static readonly Vector2 Fracture = new Vector2(0.11f, 0.035f);   // the hairline crack of the handshake
        public static readonly Vector2 Slam = new Vector2(-0.19f, -0.005f);      // the blow from inside BLOCK_7A
        public const float FirstLevel = 0.36f;                                   // wire.crack at which the first is complete
    }

    /// <summary>
    /// The full-screen pane that composites the site over the cell and draws the damage to the glass into the PC
    /// picture (see Shaders/Glass.shader). It is ordinary scene geometry in front of the camera, so the grade,
    /// the bloom and the grain treat the site and the cell as one image.
    /// </summary>
    public sealed class GlassComposite
    {
        public const int Layer = 8;
        readonly Material material;
        readonly GameObject pane;
        readonly SiteUI ui;
        float flashLevel;
        static readonly int UiTex = Shader.PropertyToID("_UiTex"), Pane = Shader.PropertyToID("_Pane"), ImpactA = Shader.PropertyToID("_ImpactA"),
            ImpactB = Shader.PropertyToID("_ImpactB"), Fx = Shader.PropertyToID("_Fx"), Smear = Shader.PropertyToID("_Smear"),
            BrittleGlass = Shader.PropertyToID("_BrittleGlass"), PressureResponse = Shader.PropertyToID("_PressureResponse");

        public GlassComposite(GateCatalog catalog, Camera cam, SiteUI ui)
        {
            this.ui = ui;
            material = new Material(catalog.Get<Shader>("shader/BlackGate/Glass")) { name = "Glass pane" };
            pane = new GameObject("Glass pane") { layer = Layer };
            pane.transform.SetParent(cam.transform, false);
            pane.transform.localPosition = new Vector3(0, 0, 1);
            var mesh = Object.Instantiate(Kit.Quad());
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);       // never culled: its vertices are already in clip space
            pane.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = pane.AddComponent<MeshRenderer>();
            r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.allowOcclusionWhenDynamic = false;
        }

        public void Apply(GateWire w, float siteOpacity, float intensity, float flash)
        {
            material.SetTexture(UiTex, ui.Texture);
            if (w.casual)
            {
                material.SetVector(Pane, new Vector4(w.size.x, w.size.y, siteOpacity, w.time));
                var boss = w.rogue != null ? w.rogue.boss : w.hunt;
                bool laminated = boss != null && boss.guidedBreach;
                material.SetFloat(BrittleGlass, laminated ? 2f : 1f);
                material.SetFloat(PressureResponse, Mathf.Clamp01(flash));
                float age = boss == null ? 100f : w.cueTime - boss.glassAt;
                bool broken = boss != null && boss.glassAt >= 0 && age >= 0;
                float level = 0;
                if (broken)
                {
                    level = laminated ? 1f : .66f * Mathf.Clamp01(.3f + age * 9);
                    if (!laminated && boss.phase == HuntPhase.Won)
                        level *= 1 - Mathf.SmoothStep(0, 1, (w.cueTime - boss.phaseAt) / .82f);
                }
                float hurtAge=boss==null?100f:w.cueTime-boss.hurtAt;
                float hurt=w.rogue!=null && hurtAge>=0?Mathf.Pow(Mathf.Clamp01(1-hurtAge/.48f),1.6f):0;
                material.SetVector(ImpactA, new Vector4(0,0,0,hurt*flash));
                var site=broken?boss.glassPoint:Vector2.zero;
                material.SetVector(ImpactB, new Vector4(site.x,site.y,level,age));
                float pulse = broken && !laminated ? Mathf.Exp(-age * 18) * flash * .48f : 0;
                material.SetVector(Fx, new Vector4(0,0,pulse,0));
                return;
            }
            material.SetFloat(BrittleGlass, 0);
            material.SetVector(Pane, new Vector4(w.size.x, w.size.y, siteOpacity, w.time));
            float first = Mathf.Clamp01(w.crack / Impact.FirstLevel) * 0.2f, second = Mathf.Clamp01((w.crack - Impact.FirstLevel) / (1 - Impact.FirstLevel));
            // the second blow spreads in a few frames, not instantly
            second *= Mathf.Clamp01(0.55f + w.crackAge * 3f);
            material.SetVector(ImpactA, new Vector4(Impact.Fracture.x, Impact.Fracture.y, first, w.time));
            material.SetVector(ImpactB, new Vector4(Impact.Slam.x, Impact.Slam.y, second, w.crackAge));
            float glitch = w.lockTrial ? 0f : 0.04f;
            if (w.Is(Cue.Fracture)) glitch = Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(w.cueTime / 1.8f)) * Mathf.Clamp01((3.0f - w.cueTime) * 2f);
            else if (w.Is(Cue.Exit)) glitch = w.lockTrial ? 0 : w.cueTime < WatcherActor.Slam ? 0.2f + w.cueTime * 0.15f : 1f;
            else if (w.cue != (int)Cue.None && !w.Is(Cue.GhostPortal) && !w.Is(Cue.MonsterDefense)) glitch = 0.5f;
            float target = 0;
            if (!w.lockTrial && w.Is(Cue.Exit)) target = Mathf.Exp(-Mathf.Abs(w.cueTime - WatcherActor.Slam) * 16f);
            if (w.Is(Cue.Fracture)) target = Mathf.Max(target, Mathf.Exp(-Mathf.Abs(w.cueTime - 1.9f) * 22f) * 0.5f);
            flashLevel = target * flash;
            material.SetVector(Fx, new Vector4(glitch * intensity, w.lockTrial ? glitch * intensity : 1f, flashLevel, w.blood));
            float wide = w.size.x * 0.5f, half = w.size.y * 0.5f;
            material.SetVector(Smear, new Vector4(Impact.Slam.x, Impact.Slam.y, Impact.Slam.x + 0.03f, -half * 0.6f));
        }

        public void Dispose() { if (material) Object.Destroy(material); if (pane) Object.Destroy(pane); }
    }

    /// <summary>
    /// What the damage does on the room side of the glass: shards standing out of the screen, blood running off
    /// the lower edge of the frame and pooling on the desk. On the headset it also carries the invisible stand-in
    /// for the real monitor that hides anything behind it.
    /// </summary>
    public sealed class GlassFx
    {
        readonly Transform root, firstShards, slamShards, runoff, pool, occluder;
        readonly List<Transform> runs = new List<Transform>();
        readonly Material glass, blood;
        readonly TextMesh accessWarning;
        const int L = Realm.RoomLayer; const uint R = Realm.RoomLight;
        static Mesh shard, disc;

        public GlassFx(Kit kit, Transform parent, bool headset)
        {
            root = Kit.Node(parent, "Glass damage", Vector3.zero, L);
            glass = kit.Own(new Material(kit.Mat("bezel"))); glass.SetColor("_BaseColor", new Color(0.09f, 0.11f, 0.12f)); glass.SetFloat("_Smoothness", 0.96f); glass.SetFloat("_Cull", (float)CullMode.Off);
            glass.SetColor("_EmissionColor", new Color(0.05f, 0.08f, 0.09f));
            blood = kit.Own(new Material(kit.Mat("bezel"))); blood.SetColor("_BaseColor", new Color(0.085f, 0.004f, 0.005f)); blood.SetFloat("_Smoothness", 0.88f);
            firstShards = Shards(Impact.Fracture, 6, 0.016f, 0.035f, 11);
            slamShards = Shards(Impact.Slam, 12, 0.022f, 0.034f, 29);
            runoff = Kit.Node(root, "Runoff", Vector3.zero, L);
            for (int i = 0; i < 5; i++)
            {
                var run = kit.Box(runoff, "Run", Vector3.zero, Vector3.one, blood, L, R, false);
                runs.Add(run);
            }
            pool = Kit.Node(root, "Pool", Vector3.zero, L);
            pool.gameObject.AddComponent<MeshFilter>().sharedMesh = Disc();
            var pr = pool.gameObject.AddComponent<MeshRenderer>(); pr.sharedMaterial = blood; pr.renderingLayerMask = R; pr.shadowCastingMode = ShadowCastingMode.Off;
            if (headset)
            {
                var label = Kit.Node(root, "Access warning", Vector3.zero, L);
                accessWarning = label.gameObject.AddComponent<TextMesh>();
                accessWarning.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial = accessWarning.font.material;
                accessWarning.text = Scenario.Load(true).T("access.warning");
                accessWarning.anchor = TextAnchor.MiddleCenter; accessWarning.fontSize = 64;
                accessWarning.characterSize = 0.008f; accessWarning.color = new Color(1f, 0.4f, 0.27f);
                label.gameObject.SetActive(false);
                var hidden = kit.Own(new Material(kit.Shader("BlackGate/Occluder")));
                occluder = kit.Box(root, "Monitor occluder", new Vector3(0, 0, 0.021f), new Vector3(0.6f, 0.34f, 0.04f), hidden, L, R, false);
            }
        }

        static Mesh Shard()
        {
            if (shard) return shard;
            shard = new Mesh { name = "Shard" };
            shard.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.1f, 1, 0), new Vector3(0, 0.3f, 0.12f) });
            shard.SetTriangles(new[] { 0, 1, 3, 1, 2, 3, 2, 0, 3, 0, 2, 1 }, 0);
            shard.RecalculateNormals(); shard.RecalculateTangents(); shard.RecalculateBounds();
            return shard;
        }

        static Mesh Disc()
        {
            if (disc) return disc;
            var v = new List<Vector3> { Vector3.zero }; var tri = new List<int>();
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, r = 0.8f + 0.25f * Mathf.PerlinNoise(i * 0.6f, 3.3f);
                v.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < n; i++) { tri.Add(0); tri.Add(1 + (i + 1) % n); tri.Add(1 + i); }
            disc = new Mesh { name = "Pool" };
            disc.SetVertices(v); disc.SetTriangles(tri, 0); disc.RecalculateNormals(); disc.RecalculateTangents(); disc.RecalculateBounds();
            return disc;
        }

        /// <summary>Splinters standing out of the screen around an impact, pointing into the room.</summary>
        Transform Shards(Vector2 at, int count, float spread, float length, int seed)
        {
            var group = Kit.Node(root, "Shards", new Vector3(at.x, at.y, -0.001f), L);
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2), d = spread * (0.25f + (float)rng.NextDouble());
                var t = Kit.Node(group, "Shard", new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0), L);
                // +Y of the shard leans out of the glass, away from the centre of the blow
                Vector3 outward = new Vector3(Mathf.Cos(a) * 0.55f, Mathf.Sin(a) * 0.55f, -1f).normalized;
                t.localRotation = Quaternion.LookRotation(Vector3.Cross(outward, new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0)), outward) * Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
                float size = length * (0.35f + (float)rng.NextDouble() * 0.75f);
                t.localScale = new Vector3(size * (0.18f + (float)rng.NextDouble() * 0.25f), size, size * 0.3f);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = Shard();
                var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = glass; r.renderingLayerMask = R; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            group.gameObject.SetActive(false);
            return group;
        }

        public void Apply(GateWire w, float dt)
        {
            if (accessWarning)
            {
                bool alert = w.lockTrial && w.Is(Cue.Fracture) && w.cueTime >= 0.9f && w.cueTime < 2.8f;
                accessWarning.gameObject.SetActive(alert);
                if (alert) accessWarning.transform.localPosition = new Vector3(0, w.size.y * 0.58f, -0.055f);
            }
            float first = Mathf.Clamp01(w.crack / Impact.FirstLevel);
            bool slammed = w.crack > Impact.FirstLevel + 0.01f;
            firstShards.gameObject.SetActive(first > 0.55f);
            firstShards.localScale = Vector3.one * Mathf.SmoothStep(0, 1, (first - 0.55f) / 0.45f);
            slamShards.gameObject.SetActive(slammed);
            slamShards.localScale = Vector3.one * Mathf.Clamp01(0.3f + w.crackAge * 9f);
            if (occluder) { occluder.localScale = new Vector3(w.size.x + 0.02f, w.size.y + 0.02f, 0.04f); }

            // blood leaves the glass at the lower edge of the frame, runs down the stand side and gathers on the desk
            bool bleeding = slammed && w.blood > 0.01f;
            runoff.gameObject.SetActive(bleeding); pool.gameObject.SetActive(bleeding);
            if (!bleeding) return;
            float half = w.size.y * 0.5f, drop = Mathf.Max(0.02f, -half - 0.012f - w.desk.y);
            float age = w.crackAge;
            for (int i = 0; i < runs.Count; i++)
            {
                float x = Impact.Slam.x + (i - 2) * 0.017f + Mathf.Sin(i * 12.9f) * 0.006f;
                float grown = Mathf.Clamp01((age - 2.5f - i * 0.8f) / 6f) * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(i * 7.1f)));
                float len = drop * grown;
                runs[i].gameObject.SetActive(len > 0.002f);
                runs[i].localPosition = new Vector3(x, -half - 0.012f - len * 0.5f, -0.0035f);
                runs[i].localScale = new Vector3(0.0035f + 0.002f * Mathf.Abs(Mathf.Cos(i * 3.3f)), len, 0.0025f);
            }
            float radius = 0.085f * Mathf.Clamp01((age - 7f) / 16f);
            pool.gameObject.SetActive(radius > 0.002f);
            pool.localPosition = new Vector3(Impact.Slam.x, w.desk.y + 0.0015f, -0.03f - radius * 0.6f);
            pool.localScale = new Vector3(radius, 1, radius * 0.8f);
        }
    }
}
