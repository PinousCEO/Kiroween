using System;
using System.Collections;
using UnityEngine;

namespace BlackGate
{
    // The clear court plate arrives first. The stage assembles the hanging
    // lantern and animated lettering as soon as scene construction finishes.
    // The headset shows passthrough until a surveyed surface is available.
    public sealed class RogueBootPlate : MonoBehaviour
    {
        Texture2D court;
        Texture2D sky;
        GUIStyle caption;
        readonly Vector3[] stars = StarField();
        static readonly (float ux, float uy, float spd, Color ink)[] Wisps =
        {
            (.22f, .55f, .31f, new Color(.35f, .82f, 1f, .55f)),
            (.50f, .48f, .19f, new Color(.70f, .55f, 1f, .45f)),
            (.78f, .60f, .25f, new Color(.40f, .90f, .80f, .50f)),
        };

        public static bool IsGameLaunch(string[] args)
        {
            bool hasGateFlag = false, wantsRun = false;
            foreach (string arg in args)
            {
                if (!arg.StartsWith("-gate-", StringComparison.Ordinal)) continue;
                if (arg.EndsWith("-test", StringComparison.Ordinal) || arg == "-gate-rehearsal" || arg == "-gate-motion") return false;
                hasGateFlag = true;
                if (arg == "-gate-rogue" || arg == "-gate-rogue-preview") wantsRun = true;
            }
            return !hasGateFlag || wantsRun;
        }

        public void Show(Action initialize) => StartCoroutine(PaintThenInitialize(initialize));

        IEnumerator PaintThenInitialize(Action initialize)
        {
            var request = Resources.LoadAsync<Texture2D>(RogueOpening.TitleCourt);
            yield return request;
            court = request.asset as Texture2D;
            // Allow the plate to reach a rendered frame before synchronous scene construction.
            // Normal frame yields also resume when the editor's Game view is hidden.
            yield return null;
            yield return null;
            try { initialize(); }
            finally { enabled = false; Destroy(this); }
        }

        // Kiro ghost theme: deep violet night, drifting wisps, two ghost eyes.
        // Drawn entirely with GUI primitives — no Texture2D assets required.
        static Vector3[] StarField()
        {
            var field = new Vector3[42];
            var rng = new System.Random(0x4B170);
            for (int i = 0; i < field.Length; i++)
                field[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble() * .72f + .18f, (float)rng.NextDouble());
            return field;
        }

        static Color NightSky(float u, float v)
        {
            // Vertical gradient: deep indigo at top, slightly warmer at base
            float sky = v;
            var top    = new Color(.018f, .016f, .055f);
            var bottom = new Color(.038f, .028f, .072f);
            var col = Color.Lerp(top, bottom, sky);
            // Subtle off-centre glow where the moon would sit
            float dx = u - .62f, dy = v - .78f;
            float moon = Mathf.Exp(-(dx * dx * 9f + dy * dy * 6f)) * .055f;
            return col + new Color(moon * .6f, moon * .5f, moon);
        }

        static Texture2D CreateSky()
        {
            const int width = 192, height = 108;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = NightSky(x / (float)width, y / (float)height);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void OnDestroy() { if (sky) Destroy(sky); }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;

            int w = Screen.width, h = Screen.height;
            var frame = new Rect(0, 0, w, h);
            GUI.depth = -1000;

            // ── background gradient ──────────────────────────────────────────
            if (!sky) sky = CreateSky();
            var previousColor = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(frame, sky, ScaleMode.StretchToFill);

            // ── star field ───────────────────────────────────────────────────
            var dot = Texture2D.whiteTexture;
            float t = Time.realtimeSinceStartup;
            foreach (var star in stars)
            {
                float sx = star.x, sy = star.y, seed = star.z;
                float twinkle = .45f + .55f * Mathf.Abs(Mathf.Sin(t * (.9f + seed) + seed * 31f));
                float sz = Mathf.Lerp(1f, 2.5f, seed) * (w / 1280f);
                float brightness = Mathf.Lerp(.28f, .82f, seed);
                // Warm or cool tint
                Color sc = seed > .6f
                    ? new Color(brightness, brightness * .9f, brightness * .55f)
                    : new Color(brightness * .7f, brightness * .85f, brightness);
                GUI.color = sc * twinkle;
                GUI.DrawTexture(new Rect(sx * w - sz * .5f, (1 - sy) * h - sz * .5f, sz, sz), dot);
            }

            // ── wisp trails (three drifting lights) ──────────────────────────
            foreach (var (ux, uy, spd, ink) in Wisps)
            {
                float px = ux + .048f * Mathf.Sin(t * spd + ux * 9f);
                float py = uy + .028f * Mathf.Cos(t * spd * 1.3f + uy * 7f);
                for (int ring = 3; ring >= 0; ring--)
                {
                    float r = (ring + 1) * w * .010f;
                    float a = ink.a * (.9f - ring * .18f) * (.6f + .4f * Mathf.Sin(t * 2.3f + ring));
                    GUI.color = new Color(ink.r, ink.g, ink.b, a);
                    GUI.DrawTexture(new Rect(px * w - r, (1 - py) * h - r, r * 2, r * 2), dot);
                }
            }

            // ── ghost silhouette (centre) ─────────────────────────────────────
            // We approximate the ghost with a soft radial glow + two eye dots.
            float gx = w * .50f, gy = h * .44f;
            float gr = w * .065f;
            float pulse = .88f + .12f * Mathf.Sin(t * 1.6f);
            for (int ring = 6; ring >= 0; ring--)
            {
                float rr = gr * (1f + ring * .34f) * pulse;
                float alpha = (.52f - ring * .065f) * (.7f + .3f * Mathf.Sin(t * 1.2f + ring));
                GUI.color = new Color(.82f, .96f, 1f, Mathf.Max(0, alpha));
                GUI.DrawTexture(new Rect(gx - rr, gy - rr * 1.1f, rr * 2f, rr * 2.2f), dot);
            }
            // Eyes
            float eyeR = gr * .18f;
            float blink = 1f - Mathf.SmoothStep(0f, .08f, Mathf.Abs(Mathf.Repeat(t / 4.2f, 1f) - .5f) * 2 - .84f);
            GUI.color = new Color(.012f, .018f, .040f, blink);
            GUI.DrawTexture(new Rect(gx - gr * .28f - eyeR, gy - eyeR * .5f,       eyeR * 2, eyeR * 2 * blink + .5f), dot);
            GUI.DrawTexture(new Rect(gx + gr * .28f - eyeR, gy - eyeR * .5f,       eyeR * 2, eyeR * 2 * blink + .5f), dot);

            // ── court texture overlay (fades in when loaded) ──────────────────
            if (court)
            {
                GUI.color = new Color(1f, 1f, 1f, .82f);
                GUI.DrawTexture(frame, court, ScaleMode.ScaleToFit);
            }

            // ── status bar ────────────────────────────────────────────────────
            float barH = Mathf.Clamp(h * .057f, 34f, 80f);
            GUI.color = new Color(.022f, .016f, .046f, .92f);
            GUI.DrawTexture(new Rect(0, h - barH, w, barH), dot);
            if (caption == null) caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            caption.fontSize = Mathf.RoundToInt(barH * .38f);
            caption.normal.textColor = new Color(.88f, .82f, 1f);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, h - barH, w, barH), "Preparing the courtyard", caption);

            GUI.color = previousColor;
        }
    }
}
