using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    /// <summary>
    /// What only mixed reality can do to the player's own room:
    ///  - the light of the real room failing (a veil over the passthrough picture, torn open by the torch),
    ///  - the controller in the real hand becoming a torch whose beam continues through the monitor into the cell,
    ///  - shadows that the subjects cast on the real floor and desk,
    ///  - the seal that burns onto the real desk when a route is restored.
    /// The same objects drive the room preview on the PC, so every one of these can be reviewed without a headset.
    /// </summary>
    public sealed class RoomFx
    {
        readonly Transform root, veil, seal;
        readonly Material veilMaterial, sealMaterial;
        readonly Light roomTorch, screenTorch;
        readonly Transform roomBeam, screenBeam;
        readonly Material roomBeamMaterial, screenBeamMaterial;
        readonly Transform[] shadows = new Transform[Subject.Count];
        readonly Material[] shadowMaterials = new Material[Subject.Count];
        readonly bool headset;
        float dark;
        static readonly int Dark = Shader.PropertyToID("_Dark"), Hand = Shader.PropertyToID("_Hand"), HandDir = Shader.PropertyToID("_HandDir"),
            Monitor = Shader.PropertyToID("_Monitor"), Strength = Shader.PropertyToID("_Strength"), Tint = Shader.PropertyToID("_Color"), Emission = Shader.PropertyToID("_EmissionColor");

        public RoomFx(Kit kit, Transform frame, bool headset)
        {
            this.headset = headset;
            const int L = Realm.RoomLayer;
            root = Kit.Node(frame, "Room effects", Vector3.zero, L);

            veilMaterial = kit.Own(new Material(kit.Shader("BlackGate/Veil")));
            veil = kit.Box(root, "Failing light", Vector3.zero, Vector3.one * 24f, veilMaterial, L, Realm.RoomLight, false);

            roomTorch = kit.Lamp(root, "Torch (room)", Vector3.zero, LightType.Spot, new Color(1f, 0.93f, 0.8f), 13f, 9f, Realm.RoomLight, true, 34, 16);
            roomBeam = Beam(kit, root, L, out roomBeamMaterial);
            if (!headset)
            {
                screenTorch = kit.Lamp(root, "Torch (through the glass)", Vector3.zero, LightType.Spot, new Color(1f, 0.93f, 0.8f), 40f, 12f, Realm.ScreenLight, true, 30, 14);
                screenBeam = Beam(kit, root, Realm.ScreenLayer, out screenBeamMaterial);
            }

            var shade = kit.Shader("BlackGate/Shade");
            for (int i = 0; i < Subject.Count; i++)
            {
                shadowMaterials[i] = kit.Own(new Material(shade));
                shadows[i] = kit.Panel(root, "Contact shadow", Vector3.zero, Quaternion.Euler(90, 0, 0), Vector2.one, shadowMaterials[i], L, Realm.RoomLight);
            }

            // the seal: a ring and three bars, drawn on the desk in front of the monitor
            sealMaterial = kit.Own(new Material(kit.Mat("glyph")));
            sealMaterial.SetFloat("_GateClip", 0);
            seal = Kit.Node(root, "Seal", Vector3.zero, L);
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var s = kit.Box(seal, "Arc", new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.115f, new Vector3(0.115f * 2 * Mathf.PI / n * 1.05f, 0.002f, 0.006f), sealMaterial, L, Realm.RoomLight, false);
                s.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
            }
            for (int i = 0; i < 3; i++)
                kit.Box(seal, "Bar", Vector3.zero, new Vector3(0.006f, 0.002f, 0.2f), sealMaterial, L, Realm.RoomLight, false).localRotation = Quaternion.Euler(0, i * 60, 0);
        }

        static Transform Beam(Kit kit, Transform parent, int layer, out Material material)
        {
            material = kit.Own(new Material(kit.Shader("BlackGate/Glow")));
            material.SetFloat("_Shaft", 1); material.SetFloat("_Soft", 0.35f); material.SetFloat("_Noise", 0.8f);
            var t = Kit.Node(parent, "Torch beam", Vector3.zero, layer);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = Cells.Cone();
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>Where each subject's weight rests in the room, or null when it has none there.</summary>
        static bool Footing(GateWire w, int i, out Vector3 point, out float radius)
        {
            point = Vector3.zero; radius = 0.42f;
            var e = w.entities[i];
            bool crossing = (w.Is(Cue.Exit) || w.Is(Cue.Return)) && w.cueEntity == i;
            if ((Place)e.place != Place.Room || crossing) return false;
            switch (i)
            {
                case Subject.Gargoyle: point = GargoyleActor.RoomPosition(w, e.pose); radius = 0.75f; return !(w.Is(Cue.Invade) && w.cueTime < 1.4f);
                case Subject.Watcher:
                    point = w.lockTrial ? WatcherActor.CrawlRest(w) : new Vector3(w.watch.x, w.FloorY, w.watch.z);
                    if (w.lockTrial) { point.y = w.desk.y; radius = .28f; }
                    return true;
                case Subject.Crawler: point = new Vector3(w.landing.x, w.FloorY, w.landing.z); radius = 0.6f; return e.pose >= 4;
                case Subject.Imitator: point = w.Beside; return !(w.Is(Cue.Mirror) && w.cueTime < ImitatorActor.Arrive);
                default: point = w.Lurk; return !(w.Is(Cue.Blackout) && w.cueTime < UnlitActor.Arrive);
            }
        }

        public void Apply(GateWire w, Transform frame, Vector3 cameraWorld, float dt)
        {
            // ---- the room's light
            dark = Mathf.MoveTowards(dark, w.dark, dt * 3.5f);
            veil.gameObject.SetActive(headset && dark > 0.004f);     // in the room preview the lamps themselves are dimmed instead
            veil.position = cameraWorld;
            veilMaterial.SetFloat(Dark, dark * (0.9f + 0.1f * w.intensity));
            veilMaterial.SetVector(Hand, frame.TransformPoint(w.hand));
            Vector3 dir = frame.TransformDirection(w.handForward.sqrMagnitude > 0.01f ? w.handForward.normalized : Vector3.forward);
            veilMaterial.SetVector(HandDir, new Vector4(dir.x, dir.y, dir.z, w.torch && w.handValid ? 1 : 0));
            veilMaterial.SetVector(Monitor, frame.position);

            // ---- the torch
            bool lit = w.torch && w.handValid && !w.paused;
            float gutter = w.Is(Cue.Blackout) ? (w.cueTime < 1.2f ? (Mathf.PerlinNoise(w.cueTime * 23f, 1.3f) > 0.4f + w.cueTime * 0.4f ? 1f : 0.04f) : w.cueTime < UnlitActor.Arrive ? 0f : 1f) : 1f;
            Aim(roomTorch, roomBeam, roomBeamMaterial, w, lit, 13f * gutter, 5.5f);
            if (screenTorch) Aim(screenTorch, screenBeam, screenBeamMaterial, w, lit && w.view != (int)View.Site, 40f * gutter, 8f);

            // ---- shadows on the real floor
            for (int i = 0; i < Subject.Count; i++)
            {
                bool on = Footing(w, i, out Vector3 p, out float radius);
                shadows[i].gameObject.SetActive(on);
                if (!on) continue;
                shadows[i].localPosition = p + Vector3.up * 0.006f;
                shadows[i].localScale = new Vector3(radius * 2, radius * 2, 1);
                shadowMaterials[i].SetFloat(Strength, 0.62f * (1 - dark * 0.6f));
            }

            // ---- the seal
            float burn = 0;
            if (w.Is(Cue.Return)) burn = Mathf.Clamp01(w.cueTime / 1.2f);
            seal.gameObject.SetActive(burn > 0.01f);
            if (burn > 0.01f)
            {
                seal.localPosition = new Vector3(0, w.desk.y + 0.003f, -0.3f);
                seal.localRotation = Quaternion.Euler(0, w.cueTime * 25f, 0);
                seal.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, Mathf.SmoothStep(0, 1, burn));
                sealMaterial.SetColor(Emission, new Color(2.6f, 1.4f, 0.45f) * (0.6f + 0.4f * Mathf.Sin(w.cueTime * 9f)) * burn);
            }
        }

        static void Aim(Light light, Transform beam, Material beamMaterial, GateWire w, bool on, float intensity, float length)
        {
            light.enabled = on && intensity > 0.5f;
            beam.gameObject.SetActive(light.enabled);
            if (!light.enabled) return;
            Vector3 dir = w.handForward.sqrMagnitude > 0.01f ? w.handForward.normalized : Vector3.forward;
            light.transform.localPosition = w.hand;
            light.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            light.intensity = intensity;
            // the cone mesh points down its -Y axis, apex at the origin
            beam.localPosition = w.hand;
            beam.localRotation = Quaternion.FromToRotation(Vector3.down, dir);
            float radius = Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad) * length * 0.7f;
            beam.localScale = new Vector3(radius, length, radius);
            beamMaterial.SetColor(Tint, new Color(1f, 0.93f, 0.8f) * 0.05f * Mathf.Clamp01(intensity / 13f));
        }
    }
}
