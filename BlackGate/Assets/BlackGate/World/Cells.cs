using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>Where things stand inside the screen, in the monitor's frame (metres, +z into the picture).</summary>
    public static class Layout
    {
        public const float HalfWidth = 2.3f, Depth = 6.6f;
        public static readonly Vector3 Plinth = new Vector3(0, Realm.FloorY, 3.5f);
        public const float PlinthHeight = 0.62f;
        public static readonly Vector3 Chair = new Vector3(0, Realm.FloorY, 1.95f);
        public static readonly Vector3 Plate = new Vector3(0.35f, Realm.FloorY, 2.7f);
        public static readonly Vector3 Hatch = new Vector3(-1.2f, Realm.CeilingY - 0.3f, 3.3f);
        public static readonly Vector3 ExploreStart = new Vector3(0, Realm.FloorY + 1.6f, 0.25f);
    }

    /// <summary>A lamp that breathes, buzzes or dies. Evaluated from the shared clock so both displays agree.</summary>
    public sealed class Flicker
    {
        public Light light; public Renderer glow; public Renderer shaft;
        public float baseIntensity; public int mode; public float seed;
        Color glowBase, shaftBase; bool cached;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor"), Tint = Shader.PropertyToID("_Color");

        public float Level(float time, float panic)
        {
            float t = time + seed;
            float n = Mathf.PerlinNoise(t * 9f, seed), slow = Mathf.PerlinNoise(t * 0.7f, seed + 4);
            switch (mode)
            {
                case 1: // tired tungsten: mostly steady, occasional sag
                    return Mathf.Lerp(1f, 0.55f + 0.5f * n, Mathf.SmoothStep(0.62f, 0.8f, slow) + panic * 0.7f);
                case 2: // dying fluorescent tube: hard dropouts
                    float gate = Mathf.PerlinNoise(t * 3.1f, seed + 9);
                    float drop = gate > 0.63f - panic * 0.3f ? (Mathf.PerlinNoise(t * 31f, seed) > 0.45f ? 1f : 0.06f) : 1f;
                    return drop * (0.92f + 0.08f * n);
                case 3: // emergency beacon
                    return 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2.1f), 3f);
                default: return 1f;
            }
        }

        public void Apply(float time, float panic, float dim)
        {
            float k = Level(time, panic) * dim;
            if (light) light.intensity = baseIntensity * k;
            if (!cached)
            {
                if (glow) { glow.material = new Material(glow.sharedMaterial); glowBase = glow.sharedMaterial.GetColor(Emission); }
                if (shaft) shaftBase = shaft.sharedMaterial.GetColor(Tint);
                cached = true;
            }
            if (glow) glow.sharedMaterial.SetColor(Emission, glowBase * k);
            if (shaft) shaft.sharedMaterial.SetColor(Tint, shaftBase * k);
        }
    }

    /// <summary>The three archive cells. Built once from scanned props and photographic surfaces; one is shown at a time.</summary>
    public sealed class Cells
    {
        public readonly Transform root;
        public readonly Transform[] rooms = new Transform[Subject.Count];
        public readonly List<Flicker>[] lamps = { new List<Flicker>(), new List<Flicker>(), new List<Flicker>(), new List<Flicker>(), new List<Flicker>() };
        public readonly ReflectionProbe[] probes = new ReflectionProbe[Subject.Count];
        public Transform chair, plate, gateDoor;
        readonly Kit kit;
        const int L = Realm.ScreenLayer;
        const uint R = Realm.ScreenLight;
        const float W = Layout.HalfWidth, D = Layout.Depth, F = Realm.FloorY, C = Realm.CeilingY;
        static Mesh cone;

        public Cells(Kit kit, Transform parent)
        {
            this.kit = kit;
            root = Kit.Node(parent, "Cells", Vector3.zero, L);
            Lithic(rooms[0] = Kit.Node(root, "NODE_01 lithic archive", Vector3.zero, L));
            Ward(rooms[1] = Kit.Node(root, "BLOCK_7A interview ward", Vector3.zero, L));
            Void(rooms[2] = Kit.Node(root, "HASH_FRAGMENT service void", Vector3.zero, L));
            Mirror(rooms[3] = Kit.Node(root, "MIRROR_1F mirror ward", Vector3.zero, L));
            Store(rooms[4] = Kit.Node(root, "VOID_C4 dark store", Vector3.zero, L));
            for (int i = 0; i < Subject.Count; i++)
            {
                var p = Kit.Node(rooms[i], "Reflections", new Vector3(0, 0.2f, 2.6f), L).gameObject.AddComponent<ReflectionProbe>();
                p.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                p.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                p.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                p.size = new Vector3(W * 2 + 0.4f, C - F + 0.4f, D + 1.5f);
                p.center = new Vector3(0, (C + F) * 0.5f - 0.2f, D * 0.5f - 2.6f + 0.2f);
                p.boxProjection = true; p.resolution = 256; p.cullingMask = 1 << L; p.intensity = 1f; p.hdr = true;
                p.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor; p.backgroundColor = Color.black;
                probes[i] = p;
                rooms[i].gameObject.SetActive(false);
            }
        }

        public void Show(int cell)
        {
            for (int i = 0; i < Subject.Count; i++)
            {
                bool on = i == cell;
                if (rooms[i].gameObject.activeSelf == on) continue;
                rooms[i].gameObject.SetActive(on);
                if (on) probes[i].RenderProbe();
            }
        }

        public void Tick(int cell, float time, float panic, float dim)
        {
            if (cell < 0) return;
            foreach (var f in lamps[cell]) f.Apply(time, panic, dim);
        }

        // ------------------------------------------------------------------ shared architecture
        Light Shell(Transform room, Material wall, Material floor, Material ceiling, Material trim, float fill = 1f)
        {
            float h = C - F, mid = (C + F) * 0.5f;
            kit.Box(room, "Floor", new Vector3(0, F - 0.15f, D * 0.5f - 0.6f), new Vector3(W * 2 + 1, 0.3f, D + 1.6f), floor, L, R);
            kit.Box(room, "Ceiling", new Vector3(0, C + 0.15f, D * 0.5f - 0.6f), new Vector3(W * 2 + 1, 0.3f, D + 1.6f), ceiling, L, R);
            kit.Box(room, "Left wall", new Vector3(-W - 0.2f, mid, D * 0.5f - 0.6f), new Vector3(0.4f, h, D + 1.6f), wall, L, R);
            kit.Box(room, "Right wall", new Vector3(W + 0.2f, mid, D * 0.5f - 0.6f), new Vector3(0.4f, h, D + 1.6f), wall, L, R);
            kit.Box(room, "Back wall", new Vector3(0, mid, D + 0.2f), new Vector3(W * 2 + 1, h, 0.4f), wall, L, R);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 3; i++)
                    kit.Box(room, "Pilaster", new Vector3(s * (W - 0.12f), mid, 1.1f + i * 2.25f), new Vector3(0.26f, h, 0.34f), trim, L, R);
                kit.Box(room, "Skirting", new Vector3(s * (W - 0.03f), F + 0.09f, D * 0.5f), new Vector3(0.07f, 0.18f, D), trim, L, R);
            }
            var bounce = kit.Lamp(room, "Bounce", new Vector3(0, mid + 0.2f, 2.8f), LightType.Point, new Color(0.5f, 0.6f, 0.66f), 1.7f * fill, 9f, R, false);
            // whatever comes up to the glass is caught by the light of the screen it is looking through
            var glassGlow = kit.Lamp(room, "Glass glow", new Vector3(0, 0.12f, -0.55f), LightType.Spot, new Color(0.56f, 0.72f, 0.78f), 5.0f * fill, 4.2f, R, false, 110, 50);
            glassGlow.transform.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            for (int i = 0; i < 3; i++)
                kit.Box(room, "Beam", new Vector3(0, C - 0.13f, 1.1f + i * 2.25f), new Vector3(W * 2, 0.26f, 0.3f), trim, L, R);
            return glassGlow;
        }

        public static Mesh Cone()
        {
            if (cone) return cone;
            const int n = 40;
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n; Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(dir * 0.06f); v.Add(dir + Vector3.down);
                nrm.Add(dir); nrm.Add(dir);
                uv.Add(new Vector2(i / (float)n, 0)); uv.Add(new Vector2(i / (float)n, 1));
            }
            for (int i = 0; i < n; i++) { int k = i * 2; tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            cone = new Mesh { name = "Light shaft" };
            cone.SetVertices(v); cone.SetNormals(nrm); cone.SetUVs(0, uv); cone.SetTriangles(tri, 0); cone.RecalculateBounds();
            return cone;
        }

        /// <summary>A spot light with a visible beam and motes of dust drifting through it.</summary>
        Flicker Beam(Transform room, int cell, Vector3 position, Color colour, float intensity, float angle, float length, int mode, Renderer glow, float shaftStrength = 1, Vector3? aimAt = null)
        {
            var light = kit.Lamp(room, "Key light", position, LightType.Spot, colour, intensity, length + 2.5f, R, true, angle, angle * 0.45f);
            Vector3 direction = aimAt.HasValue ? (aimAt.Value - position).normalized : Vector3.down;
            light.transform.localRotation = Quaternion.LookRotation(direction, Vector3.forward);
            var shaftMat = kit.Own(new Material(kit.Shader("BlackGate/Glow")));
            shaftMat.SetColor("_Color", colour * 0.085f * shaftStrength); shaftMat.SetFloat("_Shaft", 1); shaftMat.SetFloat("_Soft", 0.5f); shaftMat.SetFloat("_Noise", 0.7f);
            var shaft = Kit.Node(room, "Light shaft", position, L);
            shaft.localRotation = Quaternion.FromToRotation(Vector3.down, direction);
            float radius = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) * length * 0.82f;
            shaft.localScale = new Vector3(radius, length, radius);
            shaft.gameObject.AddComponent<MeshFilter>().sharedMesh = Cone();
            var sr = shaft.gameObject.AddComponent<MeshRenderer>(); sr.sharedMaterial = shaftMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Dust(room, position + direction * length * 0.55f, new Vector3(radius * 1.3f, length * 0.9f, radius * 1.3f), colour);
            var f = new Flicker { light = light, glow = glow, shaft = sr, baseIntensity = intensity, mode = mode, seed = cell * 7.3f + position.z };
            lamps[cell].Add(f);
            // light escaping sideways from the fitting: shows the ceiling and the lamp itself
            var spill = kit.Lamp(room, "Lamp spill", position + Vector3.down * 0.12f, LightType.Point, colour, intensity * 0.05f, 4.5f, R, false);
            lamps[cell].Add(new Flicker { light = spill, baseIntensity = intensity * 0.05f, mode = mode, seed = f.seed });
            return f;
        }

        void Dust(Transform room, Vector3 centre, Vector3 size, Color colour)
        {
            var go = Kit.Node(room, "Dust", centre, L).gameObject;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(9, 16);
            main.startSpeed = 0.012f; main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.011f);
            main.startColor = new Color(colour.r, colour.g, colour.b, 0.5f); main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.useUnscaledTime = false;
            var emission = ps.emission; emission.rateOverTime = 22;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = size;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.035f; noise.frequency = 0.5f; noise.scrollSpeed = 0.12f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var m = kit.Own(new Material(kit.Shader("BlackGate/Glow")));
            m.SetColor("_Color", new Color(1.6f, 1.5f, 1.3f)); m.SetFloat("_Soft", 0.08f); m.SetTexture("_MainTex", Mote());
            renderer.sharedMaterial = m; renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Texture2D mote;
        static Texture2D Mote()
        {
            if (mote) return mote;
            mote = new Texture2D(32, 32, TextureFormat.RGBA32, true) { name = "Mote", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                byte a = (byte)(255 * Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f));
                px[y * 32 + x] = new Color32(a, a, a, 255);
            }
            mote.SetPixels32(px); mote.Apply();
            return mote;
        }

        Renderer Bulb(Transform room, Vector3 position, Vector3 size, string material)
        {
            return kit.Box(room, "Lamp glass", position, size, kit.Mat(material), L, R, false).GetComponent<Renderer>();
        }

        void PipeRun(Transform room, float x, float y, float fromZ, float toZ)
        {
            for (float z = fromZ; z < toZ - 0.5f; z += 1.9f)
                kit.Prop(room, "modular_industrial_pipes_01", "pipe02", new Vector3(x, y, z), Quaternion.Euler(90, 0, 0), L, R);
        }

        // ------------------------------------------------------------------ cell 1
        void Lithic(Transform room)
        {
            Shell(room, kit.Mat("plaster"), kit.Mat("floor_concrete"), kit.Mat("concrete"), kit.Mat("concrete_wall"));
            // the plinth: three courses of rough stone
            var rock = kit.Mat("rock");
            for (int i = 0; i < 3; i++)
                kit.Box(room, "Plinth course", Layout.Plinth + new Vector3(0, 0.1f + i * 0.205f, 0), new Vector3(1.5f - i * 0.16f, 0.2f, 1.25f - i * 0.14f), rock, L, R).localRotation = Quaternion.Euler(0, i * 1.5f - 1.2f, 0);
            // a barred passage behind it, lit from somewhere deeper in the archive
            kit.Box(room, "Passage", new Vector3(0, F + 1.35f, D + 1.4f), new Vector3(2.6f, 2.7f, 2.4f), kit.Mat("black"), L, R, false);
            kit.Box(room, "Lintel", new Vector3(0, F + 2.82f, D - 0.05f), new Vector3(3.3f, 0.36f, 0.5f), kit.Mat("concrete_wall"), L, R);
            gateDoor = kit.Prop(room, "large_iron_gate", null, new Vector3(0, F, D - 0.12f), Quaternion.identity, L, R, 2.95f);
            var back = kit.Lamp(room, "Passage light", new Vector3(0.5f, F + 1.9f, D + 1.5f), LightType.Point, new Color(0.45f, 0.62f, 0.7f), 16f, 7f, R, true);
            lamps[0].Add(new Flicker { light = back, baseIntensity = 16f, mode = 1, seed = 3 });
            // the single work lamp over the effigy
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(-0.9f, C - 0.02f, 2.55f), Quaternion.identity, L, R, 0.86f, true);
            Vector3 bulb = new Vector3(-0.9f, C - 0.85f, 2.55f);
            var glass = Bulb(room, bulb + Vector3.up * 0.03f, new Vector3(0.085f, 0.03f, 0.085f), "lamp_warm");
            Beam(room, 0, bulb, new Color(1f, 0.80f, 0.58f), 9.5f, 86f, C - 0.85f - F, 1, glass, 0.4f, Layout.Plinth + Vector3.up * 1.32f);
            // service pipes and a second, redder source low on the wall
            PipeRun(room, W - 0.36f, C - 0.62f, 0.2f, D);
            PipeRun(room, W - 0.62f, C - 0.62f, 0.2f, D);
            kit.Prop(room, "industrial_caged_sconce", "sconce_a", new Vector3(-W + 0.02f, F + 1.75f, 4.6f), Quaternion.Euler(0, 0, -90), L, R, 0.38f);
            var red = kit.Lamp(room, "Sconce light", new Vector3(-W + 0.35f, F + 1.9f, 4.6f), LightType.Point, new Color(1f, 0.2f, 0.12f), 4.5f, 5f, R, false);
            lamps[0].Add(new Flicker { light = red, baseIntensity = 4.5f, mode = 3, seed = 1 });
            kit.Prop(room, "power_box_01", "box", new Vector3(W - 0.04f, F + 1.2f, 1.9f), Quaternion.Euler(0, 90, 0), L, R, 0.5f);
            kit.Prop(room, "worn_metal_rack", null, new Vector3(-W + 0.42f, F, 1.7f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
            kit.Prop(room, "security_camera_01", null, new Vector3(W - 0.3f, C - 0.42f, 0.9f), Quaternion.Euler(12, 205, 0), L, R, 0.55f);
        }

        // ------------------------------------------------------------------ cell 2
        void Ward(Transform room)
        {
            var reflected = Shell(room, kit.Mat("concrete_wall"), kit.Mat("tiles_floor"), kit.Mat("concrete"), kit.Mat("concrete"), 0.82f);
            Vector3 eyeLine = Layout.Chair + new Vector3(0, 1.45f, -0.15f);
            reflected.transform.localPosition = new Vector3(0.31f, 0.19f, 0.14f);
            reflected.transform.localRotation = Quaternion.LookRotation(eyeLine - reflected.transform.localPosition);
            reflected.color = new Color(0.85f, 0.87f, 0.91f);
            reflected.range = 3.55f; reflected.spotAngle = 68f; reflected.innerSpotAngle = 37f;
            lamps[1].Add(new Flicker { light = reflected, baseIntensity = 3.6f });
            chair = kit.Prop(room, "wheelchair_01", null, Layout.Chair, Quaternion.identity, L, R, 1.1f);
            for (int side = -1; side <= 1; side += 2)
            {
                var steel = kit.Mat("iron");
                Vector3 bracket = new Vector3(side * 0.265f, 0.40f, -0.31f);
                Vector3 hinge = new Vector3(side * 0.222f, 0.14f, -0.47f);
                var hanger = kit.Box(chair, "Footrest hanger", (bracket + hinge) * 0.5f, new Vector3(0.018f, (bracket - hinge).magnitude, 0.018f), steel, L, R);
                hanger.localRotation = Quaternion.FromToRotation(Vector3.up, bracket - hinge);
                Vector3 board = new Vector3(side * 0.146f, 0.14f, -0.49f);
                kit.Box(chair, "Footplate", board, new Vector3(0.184f, 0.016f, 0.25f), steel, L, R);
                for (int i = -1; i <= 1; i++)
                    kit.Box(chair, "Non-slip tread", board + new Vector3(0, 0.009f, i * 0.055f), new Vector3(0.16f, 0.005f, 0.015f), kit.Mat("bezel"), L, R);
            }
            // One practical lights the near cheek; the cool fill from the monitor reaches the shadow side.
            kit.Prop(room, "caged_hanging_light", null, new Vector3(-1.05f, C - 0.02f, 0.72f), Quaternion.identity, L, R, 1.16f, true);
            Vector3 tube = new Vector3(-1.05f, C - 0.72f, 0.72f);
            var glass = Bulb(room, tube, new Vector3(0.95f, 0.035f, 0.07f), "lamp_cold");
            var key = Beam(room, 1, tube + Vector3.down * 0.03f, new Color(1f, 0.88f, 0.77f), 8.4f, 88f, 3.4f, 0, glass, 0.12f,
                Layout.Chair + new Vector3(0, 1.25f, -0.08f));
            key.light.shadowStrength = 0.68f;
            // a second tube far back that never quite catches
            kit.Prop(room, "caged_hanging_light", null, new Vector3(-0.6f, C - 0.02f, 5.2f), Quaternion.Euler(0, 25, 0), L, R, 1.16f, true);
            var glass2 = Bulb(room, new Vector3(-0.6f, C - 0.72f, 5.2f), new Vector3(0.95f, 0.035f, 0.07f), "lamp_cold");
            var far = kit.Lamp(room, "Far tube", new Vector3(-0.6f, C - 0.8f, 5.2f), LightType.Point, new Color(0.65f, 0.76f, 0.88f), 3.6f, 6f, R, true);
            lamps[1].Add(new Flicker { light = far, glow = glass2, baseIntensity = 3.6f, mode = 2, seed = 11 });
            kit.Prop(room, "metal_office_desk", null, new Vector3(-1.14f, F, 3.79f), Quaternion.Euler(0, -8, 0), L, R, 1.85f);
            kit.Prop(room, "power_box_01", "box", new Vector3(W - 0.04f, F + 1.3f, 2.6f), Quaternion.Euler(0, 90, 0), L, R, 0.5f);
            kit.Prop(room, "security_camera_01", null, new Vector3(-W + 0.3f, C - 0.42f, 0.8f), Quaternion.Euler(14, 150, 0), L, R, 0.55f);
            kit.Prop(room, "metal_stool_03", null, new Vector3(1.25f, F, 3.1f), Quaternion.Euler(0, 40, 0), L, R, 1.02f);
            PipeRun(room, -W + 0.36f, C - 0.62f, 0.2f, D);
            // steel door at the back, shut
            kit.Box(room, "Door", new Vector3(0.9f, F + 1.05f, D - 0.03f), new Vector3(1.05f, 2.1f, 0.08f), kit.Mat("rust_paint"), L, R);
            kit.Box(room, "Door frame", new Vector3(0.9f, F + 2.18f, D - 0.05f), new Vector3(1.3f, 0.14f, 0.14f), kit.Mat("rust"), L, R);
            kit.Box(room, "Hatch", new Vector3(0.9f, F + 1.55f, D - 0.08f), new Vector3(0.34f, 0.2f, 0.03f), kit.Mat("black"), L, R, false);
            var seam = Bulb(room, new Vector3(0.36f, F + 1.04f, D - 0.093f), new Vector3(0.018f, 2.04f, 0.014f), "lamp_warm");
            var corridor = kit.Lamp(room, "Corridor light through the door", new Vector3(0.36f, F + 0.58f, D - 0.16f),
                LightType.Spot, new Color(1f, 0.69f, 0.42f), 5.8f, 6f, R, true, 56, 20);
            corridor.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.27f, -0.27f, -1f));
            lamps[1].Add(new Flicker { light = corridor, glow = seam, baseIntensity = 5.8f });
            // floor drain under the chair
            kit.Box(room, "Drain", new Vector3(0, F + 0.004f, 2.25f), new Vector3(0.3f, 0.01f, 0.3f), kit.Mat("rust"), L, R, false);
        }

        // ------------------------------------------------------------------ cell 4: the mirror ward
        void Mirror(Transform room)
        {
            Shell(room, kit.Mat("concrete_wall"), kit.Mat("tiles_floor"), kit.Mat("concrete"), kit.Mat("rust_paint"));
            kit.Prop(room, "metal_stool_03", null, ImitatorActor.Stool + new Vector3(0, 0, 0.12f), Quaternion.Euler(0, 180, 0), L, R, 0.86f);
            // one warm lamp directly over the figure, and a frame of empty mirror bays along the back wall
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0.25f, C - 0.02f, 3.1f), Quaternion.identity, L, R, 1.36f, true);
            Vector3 bulb = new Vector3(0.25f, C - 1.33f, 3.1f);
            var glass = Bulb(room, bulb + Vector3.up * 0.03f, new Vector3(0.085f, 0.03f, 0.085f), "lamp_warm");
            Beam(room, 3, bulb, new Color(1f, 0.82f, 0.62f), 14f, 104f, C - 1.33f - F, 1, glass, 0.8f);
            var frame = kit.Mat("rust");
            for (int i = -2; i <= 2; i++)
            {
                kit.Box(room, "Mirror bay", new Vector3(i * 0.86f, F + 1.25f, D - 0.04f), new Vector3(0.74f, 2.2f, 0.03f), kit.Mat("bezel"), L, R, false);
                kit.Box(room, "Bay frame", new Vector3(i * 0.86f - 0.4f, F + 1.25f, D - 0.06f), new Vector3(0.05f, 2.3f, 0.06f), frame, L, R);
            }
            kit.Box(room, "Bay head", new Vector3(0, F + 2.42f, D - 0.06f), new Vector3(4.4f, 0.06f, 0.06f), frame, L, R);
            kit.Prop(room, "worn_metal_rack", null, new Vector3(-W + 0.42f, F, 3.9f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
            kit.Prop(room, "television_02", null, new Vector3(-W + 0.45f, F + 0.94f, 3.9f), Quaternion.Euler(0, 110, 0), L, R, 0.41f);
            kit.Prop(room, "old_bed_frame", null, new Vector3(W - 0.62f, F, 4.7f), Quaternion.Euler(0, -6, 0), L, R, 2.0f);
            kit.Prop(room, "security_camera_01", null, new Vector3(W - 0.3f, C - 0.42f, 0.8f), Quaternion.Euler(14, 210, 0), L, R, 0.55f);
            PipeRun(room, -W + 0.36f, C - 0.62f, 0.2f, D);
            var cold = kit.Lamp(room, "Bay light", new Vector3(1.4f, F + 2.2f, D - 0.6f), LightType.Point, new Color(0.55f, 0.7f, 0.85f), 5f, 5f, R, false);
            lamps[3].Add(new Flicker { light = cold, baseIntensity = 5f, mode = 2, seed = 21 });
        }

        // ------------------------------------------------------------------ cell 5: the dark store
        void Store(Transform room)
        {
            // no working light at all: what you see is what the torch in your own hand reaches
            Shell(room, kit.Mat("concrete_wall"), kit.Mat("floor_concrete"), kit.Mat("concrete"), kit.Mat("rust"), 0.05f);
            for (int i = 0; i < 3; i++)
            {
                kit.Prop(room, "worn_metal_rack", null, new Vector3(-W + 0.45f, F, 1.6f + i * 1.9f), Quaternion.Euler(0, 90, 0), L, R, 1.9f);
                kit.Prop(room, "worn_metal_rack", null, new Vector3(W - 0.45f, F, 2.5f + i * 1.7f), Quaternion.Euler(i == 1 ? 9 : 0, -90, 0), L, R, 1.9f);
            }
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0.3f, C - 0.02f, 3.0f), Quaternion.Euler(0, 0, 14), L, R, 1.36f, true);
            kit.Prop(room, "old_bed_frame", null, new Vector3(0.9f, F + 0.2f, 5.6f), Quaternion.Euler(68, 20, 0), L, R, 2.0f);
            kit.Prop(room, "metal_stool_03", null, new Vector3(-0.7f, F + 0.23f, 2.0f), Quaternion.Euler(90, 20, 0), L, R, 1.02f);
            kit.Prop(room, "power_box_01", "box", new Vector3(W - 0.04f, F + 1.3f, 1.3f), Quaternion.Euler(0, 90, 0), L, R, 0.5f);
            for (int i = 0; i < 4; i++)
                kit.Prop(room, "modular_airduct_rectangular_01", "tripple_01", new Vector3(1.1f, C - 0.56f, 0.9f + i * 1.8f), Quaternion.identity, L, R, 1.8f);
            PipeRun(room, -W + 0.36f, C - 0.62f, 0.2f, D);
            var standby = kit.Lamp(room, "Standby lamp", new Vector3(W - 0.3f, F + 1.5f, 1.3f), LightType.Point, new Color(1f, 0.1f, 0.06f), 0.5f, 2.2f, R, false);
            lamps[4].Add(new Flicker { light = standby, baseIntensity = 0.5f, mode = 3, seed = 2 });
        }

        // ------------------------------------------------------------------ cell 3
        void Void(Transform room)
        {
            Shell(room, kit.Mat("mossy"), kit.Mat("metal_plate"), kit.Mat("concrete"), kit.Mat("rust_paint"));
            // ductwork across the ceiling with one grille torn out
            for (int i = 0; i < 4; i++)
                kit.Prop(room, "modular_airduct_rectangular_01", "tripple_01", new Vector3(-1.2f, C - 0.56f, 0.9f + i * 1.8f), Quaternion.identity, L, R, 1.8f);
            kit.Box(room, "Torn opening", Layout.Hatch + new Vector3(0, -0.262f, 0), new Vector3(0.5f, 0.012f, 0.42f), kit.Mat("black"), L, R, false);
            kit.Prop(room, "modular_airduct_rectangular_01", "vent_01", new Vector3(-0.75f, F + 0.02f, 3.0f), Quaternion.Euler(84, 30, 0), L, R, 0.55f);
            // the plate the trail starts from
            plate = kit.Box(room, "Scored plate", Layout.Plate + new Vector3(0, 0.012f, 0), new Vector3(0.9f, 0.02f, 0.7f), kit.Mat("rust"), L, R);
            plate.localRotation = Quaternion.Euler(0, 12, 0);
            kit.Prop(room, "worn_metal_rack", null, new Vector3(W - 0.42f, F, 2.4f), Quaternion.Euler(0, -90, 0), L, R, 1.9f);
            kit.Prop(room, "worn_metal_rack", null, new Vector3(W - 0.5f, F, 3.5f), Quaternion.Euler(8, -84, 0), L, R, 1.9f);
            kit.Prop(room, "television_02", null, new Vector3(W - 0.45f, F + 0.94f, 2.4f), Quaternion.Euler(0, -110, 0), L, R, 0.41f);
            kit.Prop(room, "metal_stool_03", null, new Vector3(-0.9f, F + 0.23f, 4.7f), Quaternion.Euler(90, 70, 0), L, R, 1.02f);
            PipeRun(room, W - 0.36f, C - 0.62f, 0.2f, D);
            kit.Prop(room, "power_box_01", "box", new Vector3(-W + 0.04f, F + 1.3f, 4.2f), Quaternion.Euler(0, -90, 0), L, R, 0.5f);
            // one caged lamp, hung low and off-centre, and the red glow of an alarm that nobody answers
            kit.Prop(room, "hanging_industrial_lamp", null, new Vector3(0.9f, C - 0.02f, 3.4f), Quaternion.identity, L, R, 1.36f, true);
            Vector3 bulb = new Vector3(0.9f, C - 1.33f, 3.4f);
            var glass = Bulb(room, bulb + Vector3.up * 0.03f, new Vector3(0.085f, 0.03f, 0.085f), "lamp_warm");
            Beam(room, 2, bulb, new Color(0.95f, 0.8f, 0.6f), 36f, 100f, C - 1.33f - F, 2, glass, 0.9f);
            kit.Prop(room, "industrial_caged_sconce", "sconce_a", new Vector3(W - 0.02f, F + 1.9f, 5.3f), Quaternion.Euler(0, 0, 90), L, R, 0.38f);
            var red = kit.Lamp(room, "Alarm", new Vector3(W - 0.4f, F + 2.0f, 5.3f), LightType.Point, new Color(1f, 0.12f, 0.08f), 11f, 7f, R, true);
            lamps[2].Add(new Flicker { light = red, baseIntensity = 11f, mode = 3, seed = 5 });
            // claw scores down the left wall
            var black = kit.Mat("black");
            for (int i = 0; i < 4; i++)
                kit.Box(room, "Score", new Vector3(-W + 0.004f, F + 1.5f - i * 0.02f, 2.4f + i * 0.085f), new Vector3(0.012f, 1.3f - i * 0.12f, 0.016f), black, L, R, false).localRotation = Quaternion.Euler(14 + i * 1.5f, 0, 0);
        }
    }
}
