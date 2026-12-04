using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// All sound is synthesised at start-up (no recordings ship with the prototype) and placed in the monitor's
    /// frame, so a scrape that starts inside the picture and ends behind the chair is one source moving through one
    /// space. The PC plays what belongs to the screen; the headset plays what belongs to the room. Without a
    /// headset the PC plays both.
    /// </summary>
    public sealed class Sound
    {
        public enum Clip { Tick, Deny, Record, Message, Static, Unfold, Crack, Slam, Glass, Scrape, Skitter, Shriek, Land }

        const int Rate = 44100;
        readonly Transform frame;
        readonly bool headset;
        readonly Dictionary<Clip, AudioClip> clips = new Dictionary<Clip, AudioClip>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        readonly AudioSource drone, buzz, heart, chitter;
        readonly GameObject host;
        readonly System.Random rng = new System.Random(7);
        bool roomAudible = true;
        float master = 0.8f;
        int lastStatuePose = -1, lastCrawlerPose = -1, lastCue;
        float lastCueTime;
        int next;

        public Sound(Transform frame, bool headset)
        {
            this.frame = frame; this.headset = headset;
            host = new GameObject("Sound");
            host.transform.SetParent(frame, false);
            foreach (Clip c in Enum.GetValues(typeof(Clip))) clips[c] = Build(c);
            for (int i = 0; i < 10; i++) voices.Add(Voice("Voice " + i, false));
            drone = Voice("Room tone", true); drone.clip = Loop("Drone", 8f, Drone); drone.spatialBlend = 0;
            buzz = Voice("Tube", true); buzz.clip = Loop("Buzz", 3f, Buzz);
            heart = Voice("Pulse", true); heart.clip = Loop("Pulse", 1.15f, Pulse); heart.spatialBlend = 0;
            chitter = Voice("Chitter", true); chitter.clip = Loop("Chitter", 3.1f, Chitter);
            if (!headset) { drone.Play(); }
        }

        AudioSource Voice(string name, bool loop)
        {
            var go = new GameObject(name); go.transform.SetParent(host.transform, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = loop; a.spatialBlend = 1; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 0.6f; a.maxDistance = 14; a.dopplerLevel = 0; a.volume = 0;
            return a;
        }

        public float InterviewQuestion(string resource)
        {
            var line = string.IsNullOrEmpty(resource) ? null : Resources.Load<AudioClip>(resource);
            if (!line) return 0.5f;
            var voice = voices[next++ % voices.Count];
            voice.transform.position = frame.TransformPoint(Layout.Chair);
            voice.spatialBlend = 0.15f; voice.volume = master; voice.pitch = 1;
            voice.clip = line; voice.Play();
            return line.length;
        }

        /// <param name="local">Position in the monitor's frame.</param>
        /// <param name="room">true if the source is on the room side of the glass.</param>
        public void Play(Clip clip, Vector3 local, bool room, float volume)
        {
            if (room && !roomAudible) return;
            if (headset && !room) return;
            var v = voices[next++ % voices.Count];
            v.transform.position = frame.TransformPoint(local);
            v.clip = clips[clip];
            v.spatialBlend = clip <= Clip.Unfold ? 0f : (headset ? 1f : 0.75f);
            v.pitch = 1f + (float)(rng.NextDouble() - 0.5) * 0.08f;
            v.volume = volume * master;
            v.Play();
        }

        /// <summary>Continuous layers, and on the headset the one-shots that the snapshot implies.</summary>
        public void Tick(GateWire w, Session s, float dt, float volume, bool roomSide)
        {
            master = volume; roomAudible = roomSide;
            bool quiet = w.paused;
            if (!headset)
            {
                float site = w.view == (int)View.Site ? 0.32f : 0.5f;
                Fade(drone, quiet ? 0 : site * volume, dt, true);
                bool ward = w.cell == 1 && w.view != (int)View.Site;
                buzz.transform.position = frame.TransformPoint(new Vector3(0, Realm.CeilingY - 0.7f, 1.75f));
                Fade(buzz, ward && !quiet ? 0.2f * volume : 0, dt, ward);
            }
            bool threat = false;
            for (int i = 0; i < Subject.Count; i++) if (w.entities[i].threat == (int)Threat.Active || w.entities[i].place == (int)Place.Crossing) threat = true;
            if (headset || roomSide) Fade(heart, threat && !quiet ? 0.35f * volume : 0, dt, threat);
            var crawler = w.entities[2];
            bool lurking = crawler.place == (int)Place.Room && crawler.pose >= 1 && crawler.pose <= 3 && !w.Is(Cue.Drop);
            if (headset || roomSide)
            {
                chitter.transform.position = frame.TransformPoint(CrawlerActor.Focus(w));
                Fade(chitter, lurking && !quiet ? 0.6f * volume : 0, dt, lurking);
            }
            if (headset && !quiet)
            {
                // the PC decides; the headset infers what just happened from the difference between snapshots
                if (w.entities[0].place == (int)Place.Room && w.entities[0].pose != lastStatuePose && lastStatuePose >= 0) Play(Clip.Scrape, GargoyleActor.Focus(w), true, 1f);
                if (crawler.pose != lastCrawlerPose && lastCrawlerPose >= 0 && crawler.pose >= 1 && crawler.pose <= 3) Play(Clip.Skitter, CrawlerActor.Focus(w), true, 1f);
                bool sameCue = w.cue == lastCue;
                if (w.Is(Cue.Invade) && !sameCue) Play(Clip.Scrape, new Vector3(w.behind.x, w.FloorY, w.behind.z), true, 1f);
                if (!w.lockTrial && w.Is(Cue.Exit) && sameCue && lastCueTime < WatcherActor.Slam && w.cueTime >= WatcherActor.Slam) Play(Clip.Glass, new Vector3(Impact.Slam.x, Impact.Slam.y, -0.02f), true, 1f);
                if (w.Is(Cue.Drop) && !sameCue) Play(Clip.Shriek, w.ceiling, true, 1f);
                if (w.Is(Cue.Drop) && sameCue && lastCueTime < CrawlerActor.ImpactAt && w.cueTime >= CrawlerActor.ImpactAt) Play(Clip.Land, new Vector3(w.landing.x, w.FloorY, w.landing.z), true, 1f);
                if (w.Is(Cue.Return) && !sameCue) Play(w.cueEntity == 0 ? Clip.Scrape : w.cueEntity == 1 ? Clip.Glass : Clip.Skitter, Vector3.zero, true, 1f);
            }
            lastStatuePose = w.entities[0].place == (int)Place.Room ? w.entities[0].pose : -1;
            lastCrawlerPose = crawler.pose; lastCue = w.cue; lastCueTime = w.cueTime;
        }

        static void Fade(AudioSource a, float target, float dt, bool wanted)
        {
            a.volume = Mathf.MoveTowards(a.volume, target, dt * 1.2f);
            if (a.volume > 0.001f && !a.isPlaying) a.Play();
            else if (a.volume <= 0.001f && a.isPlaying && !wanted) a.Stop();
        }

        public void Dispose()
        {
            foreach (var c in clips.Values) UnityEngine.Object.Destroy(c);
            if (host) UnityEngine.Object.Destroy(host);
        }

        // ------------------------------------------------------------------ synthesis
        float Rand() => (float)rng.NextDouble();
        float White() => (float)(rng.NextDouble() * 2 - 1);

        static AudioClip Make(string name, float[] data)
        {
            float peak = 0.001f;
            foreach (float v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            float gain = Mathf.Min(1f, 0.92f / peak);
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        AudioClip Loop(string name, float seconds, Action<float[]> fill)
        {
            int n = (int)(seconds * Rate), fade = Rate / 4;
            var raw = new float[n + fade];
            fill(raw);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = raw[i];
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] = data[i] * k + raw[n + i] * (1 - k); }   // tail folded over the head: seamless
            return Make(name, data);
        }

        /// <summary>One-pole low-pass in place.</summary>
        static void LowPass(float[] d, float hz)
        {
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * hz / Rate), y = 0;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; }
        }

        static void HighPass(float[] d, float hz)
        {
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * hz / Rate), y = 0;
            for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; }
        }

        float[] Noise(float seconds, float low, float high)
        {
            var d = new float[(int)(seconds * Rate)];
            for (int i = 0; i < d.Length; i++) d[i] = White();
            if (high > 0) LowPass(d, high);
            if (low > 0) HighPass(d, low);
            return d;
        }

        void Ping(float[] d, float at, float hz, float decay, float gain)
        {
            int start = (int)(at * Rate);
            float phase = Rand() * 6.28f;
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate, e = Mathf.Exp(-t / decay);
                if (e < 0.001f) break;
                d[i] += Mathf.Sin(phase + t * hz * 6.2831853f) * e * gain;
            }
        }

        void Thump(float[] d, float at, float from, float to, float decay, float gain)
        {
            int start = (int)(at * Rate); float phase = 0;
            for (int i = start; i < d.Length; i++)
            {
                float t = (i - start) / (float)Rate, e = Mathf.Exp(-t / decay);
                if (e < 0.001f) break;
                phase += Mathf.Lerp(to, from, Mathf.Exp(-t * 18f)) * 6.2831853f / Rate;
                d[i] += Mathf.Sin(phase) * e * gain;
            }
        }

        void Burst(float[] d, float at, float seconds, float low, float high, float gain)
        {
            var n = Noise(seconds, low, high);
            int start = (int)(at * Rate);
            for (int i = 0; i < n.Length && start + i < d.Length; i++)
            {
                float t = i / (float)n.Length;
                d[start + i] += n[i] * gain * Mathf.Min(1, t * 60f) * (1 - t) * (1 - t);
            }
        }

        AudioClip Build(Clip c)
        {
            float[] d;
            switch (c)
            {
                case Clip.Tick: d = new float[Rate / 12]; Burst(d, 0, 0.012f, 1800, 9000, 0.8f); Ping(d, 0, 2100, 0.012f, 0.35f); break;
                case Clip.Deny: d = new float[Rate / 3]; Ping(d, 0, 196, 0.07f, 0.7f); Ping(d, 0.11f, 147, 0.1f, 0.7f); Ping(d, 0, 392, 0.03f, 0.2f); break;
                case Clip.Record: d = new float[Rate / 2]; Ping(d, 0, 587, 0.16f, 0.5f); Ping(d, 0.05f, 880, 0.2f, 0.4f); Ping(d, 0.05f, 1760, 0.08f, 0.12f); Thump(d, 0, 140, 70, 0.04f, 0.4f); break;
                case Clip.Message: d = new float[Rate / 5]; Ping(d, 0, 932, 0.035f, 0.5f); Ping(d, 0.055f, 1244, 0.05f, 0.45f); break;
                case Clip.Static:
                    d = Noise(0.55f, 900, 6500);
                    for (int i = 0; i < d.Length; i++) { float t = i / (float)d.Length; d[i] *= (Mathf.PerlinNoise(t * 38f, 2f) > 0.42f ? 1f : 0.08f) * (1 - t); }
                    Ping(d, 0.02f, 61, 0.2f, 0.4f); break;
                case Clip.Unfold:
                    d = Noise(1.25f, 200, 5200);
                    for (int i = 0; i < d.Length; i++) { float t = i / (float)d.Length; d[i] *= t * t * (1 - t) * 6f; }
                    Thump(d, 0, 60, 34, 0.5f, 0.6f);
                    for (int k = 0; k < 14; k++) Ping(d, 0.1f + k * 0.07f, 400 + k * 130 + Rand() * 60, 0.03f, 0.1f);
                    break;
                case Clip.Crack:
                    d = new float[(int)(Rate * 2.6f)];
                    for (int k = 0; k < 34; k++)
                    {
                        float at = Mathf.Pow(Rand(), 0.55f) * 1.9f;                      // sparse first, then a rush
                        Ping(d, at, 2600 + Rand() * 6500, 0.004f + Rand() * 0.012f, 0.25f + Rand() * 0.5f);
                        Burst(d, at, 0.006f, 3000, 12000, 0.4f);
                    }
                    Thump(d, 1.9f, 120, 45, 0.18f, 0.9f); Burst(d, 1.9f, 0.3f, 1500, 9000, 0.6f);
                    break;
                case Clip.Slam:
                    d = new float[(int)(Rate * 1.3f)];
                    Thump(d, 0, 150, 38, 0.33f, 1f); Burst(d, 0, 0.09f, 0, 520, 1.3f); Burst(d, 0.004f, 0.03f, 600, 3200, 0.5f);
                    Thump(d, 0.02f, 90, 30, 0.6f, 0.5f);
                    break;
                case Clip.Glass:
                    d = new float[(int)(Rate * 2.4f)];
                    Burst(d, 0, 0.16f, 2200, 13000, 1.1f);
                    for (int k = 0; k < 70; k++)
                    {
                        float at = Rand() * Rand() * 1.5f;
                        Ping(d, at, 1900 + Rand() * 8200, 0.02f + Rand() * 0.11f, (0.1f + Rand() * 0.3f) * (1 - at / 1.6f));
                    }
                    Thump(d, 0, 100, 44, 0.2f, 0.7f);
                    break;
                case Clip.Scrape:
                    d = Noise(2.2f, 55, 620);
                    {
                        var grit = Noise(2.2f, 900, 3800);
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t = i / (float)d.Length;
                            float drag = Mathf.SmoothStep(0, 1, Mathf.Min(t * 6f, (1 - t) * 2.5f)) * (0.45f + 0.55f * Mathf.PerlinNoise(t * 23f, 9f));
                            float stick = Mathf.PerlinNoise(t * 70f, 3f) > 0.5f ? 1f : 0.35f;                 // stone catches and releases
                            d[i] = (d[i] * 2.6f + grit[i] * 0.35f * stick) * drag;
                        }
                    }
                    Thump(d, 1.85f, 70, 36, 0.14f, 0.7f);
                    break;
                case Clip.Skitter:
                    d = new float[(int)(Rate * 1.2f)];
                    {
                        float at = 0.02f;
                        for (int k = 0; k < 19; k++)
                        {
                            Ping(d, at, 1500 + Rand() * 1900, 0.006f + Rand() * 0.006f, 0.5f); Burst(d, at, 0.008f, 1200, 7000, 0.5f); Thump(d, at, 180, 90, 0.012f, 0.25f);
                            at += 0.028f + Rand() * 0.06f + (k % 5 == 4 ? 0.09f : 0);
                        }
                    }
                    break;
                case Clip.Shriek:
                    d = new float[(int)(Rate * 1.1f)];
                    {
                        float p1 = 0, p2 = 0;
                        var breath = Noise(1.1f, 1400, 7000);
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t = i / (float)d.Length;
                            float f = Mathf.Lerp(520, 1650, t * t) * (1 + 0.06f * Mathf.Sin(t * 190f));
                            p1 += f * 6.2831853f / Rate; p2 += f * 1.493f * 6.2831853f / Rate;
                            float env = Mathf.Min(1, t * 14f) * Mathf.Pow(1 - t, 0.6f);
                            d[i] = (Mathf.Sin(p1 + 2.2f * Mathf.Sin(p2)) * 0.6f + breath[i] * 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 260f))) * env;
                        }
                    }
                    break;
                default: // Land
                    d = new float[(int)(Rate * 1.1f)];
                    Thump(d, 0, 130, 34, 0.3f, 1f); Burst(d, 0, 0.12f, 0, 420, 1.2f); Burst(d, 0.01f, 0.05f, 700, 4200, 0.45f);
                    for (int k = 0; k < 6; k++) Ping(d, 0.03f + Rand() * 0.12f, 1700 + Rand() * 2500, 0.008f, 0.3f);
                    break;
            }
            return Make(c.ToString(), d);
        }

        void Drone(float[] d)
        {
            var rumble = Noise(d.Length / (float)Rate, 24, 130);
            var air = Noise(d.Length / (float)Rate, 2200, 5200);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float tone = Mathf.Sin(t * 41.2f * 6.2831853f) * 0.3f + Mathf.Sin(t * 55.3f * 6.2831853f) * 0.2f * (0.6f + 0.4f * Mathf.Sin(t * 0.7f)) + Mathf.Sin(t * 61.9f * 6.2831853f) * 0.14f;
                d[i] = tone * 0.5f + rumble[i] * 2.2f + air[i] * 0.05f * (0.5f + 0.5f * Mathf.PerlinNoise(t * 0.8f, 1f));
            }
        }

        void Buzz(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Rate, v = 0;
                for (int h = 1; h <= 9; h += 2) v += Mathf.Sin(t * 100f * h * 6.2831853f) / h;
                float flutter = Mathf.PerlinNoise(t * 31f, 5f) > 0.3f ? 1f : 0.25f;
                d[i] = v * 0.35f * flutter + Mathf.Sin(t * 50f * 6.2831853f) * 0.2f + White() * 0.03f * flutter;
            }
        }

        void Pulse(float[] d)
        {
            Thump(d, 0.02f, 82, 42, 0.07f, 1f); Thump(d, 0.3f, 70, 38, 0.09f, 0.7f);
        }

        void Chitter(float[] d)
        {
            float at = 0.1f;
            while (at < d.Length / (float)Rate - 0.4f)
            {
                int taps = 2 + rng.Next(5);
                for (int k = 0; k < taps; k++) { Ping(d, at, 1700 + Rand() * 1800, 0.005f + Rand() * 0.005f, 0.4f); Burst(d, at, 0.006f, 1500, 8000, 0.35f); at += 0.03f + Rand() * 0.05f; }
                at += 0.25f + Rand() * 0.7f;
            }
        }
    }
}
