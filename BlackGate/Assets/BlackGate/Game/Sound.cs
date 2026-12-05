using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// Places voices in monitor space. The linked headset owns the whole combat mix.
    /// </summary>
    public sealed class Sound
    {
        public enum Clip
        {
            Tick, Deny, Record, Message, Static, Unfold, Crack, Slam, Glass, Scrape, Skitter, Shriek, Land,
            // ── Rogue: title / draft ──────────────────────
            TitleBeat,       // 타이틀 초롱 맥동
            CardReveal,      // 카드 세 장 등장
            CardSelect,      // 카드 한 장 선택 확정
            // ── Rogue: cast (손 → 경계 → 착탄) ──────────
            CastBolt,        // Palm Bolt 발사
            CastImpact,      // Palm Bolt 착탄
            CastEmber,       // Cinder Bloom 발사
            CastFrost,       // Rime Needle
            CastChain,       // Chain Lightning
            CastLance,       // Wraith Lance
            CastFan,         // Witchfire Fan
            CastNova,        // Hollow Nova
            CastGlaive,      // Moon Glaive 던지기
            GlaiveReturn,    // Moon Glaive 귀환
            CastMine,        // Lantern Mine 설치
            MineArmed,       // 지뢰 대기
            MineDetonate,    // 지뢰 폭발
            CastLeech,       // Soul Siphon
            CastAegis,       // Mirror Aegis 전개
            AegisBlock,      // 방패 충격 흡수
            AegisReflect,    // 반사탄 발사
            // ── Rogue: Soul Bombs (Echo) ──────────────────
            BombOrbit,       // 궤도 돌 때 (루프)
            BombGrab,        // 손으로 집을 때
            BombThrow,       // 던질 때
            BombBurst,       // 폭발 충격파
            // ── Rogue: Gravity Well (Recall) ─────────────
            RecallCharge,    // 당기기 시작
            RecallPull,      // 적이 포탈로 빨려드는 소리
            // ── Rogue: enemies ───────────────────────────
            GhostWail,       // 유령 등장/이동
            PumpkinBounce,   // 호박 착지
            WraithScythe,    // 레이스 접근
            EnemyHit,        // 적 피격
            EnemyDie,        // 적 처치
            // ── Rogue: wave / mana ───────────────────────
            WaveStart,       // 웨이브 시작 종소리
            WaveEnd,         // 웨이브 클리어
            ManaDry,         // 마나 부족
            ManaRestore,     // 마나 회복
            // ── Rogue: boss ──────────────────────────────
            BossAppear,      // 해골 왕 등장 저음
            BossWindup,      // 예고 모션 긴장감
            BossGlassBreak,  // 유리 파손 (더 크고 긴 버전)
            BossSwipe,       // 손 휘두름
            BossHit,         // 보스 피격
            BossDodge,       // 플레이어 회피 성공
            // ── Rogue: outcome ───────────────────────────
            Victory,         // 승리 팡파레
            Defeat,          // 패배
            PlayerHurt, CastSeam, CrownThunder,
            NewRun,          // 재시작
        }

        const int Rate = 44100;
        readonly Transform frame;
        readonly bool headset;
        readonly Dictionary<Clip, AudioClip> clips = new Dictionary<Clip, AudioClip>();
        readonly Dictionary<Clip, AudioClip[]> takes = new Dictionary<Clip, AudioClip[]>();
        readonly Dictionary<Clip, int> nextTake = new Dictionary<Clip, int>();
        readonly List<AudioClip> generatedClips = new List<AudioClip>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        readonly AudioSource drone, buzz, heart, chitter;
        readonly GameObject host;
        readonly System.Random rng = new System.Random(7);
        bool roomAudible = true, combatAudio;
        float master = 0.8f;
        int lastStatuePose = -1, lastCrawlerPose = -1, lastCue;
        float lastCueTime;
        int next;
        internal Action<AudioClip,float,float> CaptureOneShot;

        public Sound(Transform frame, bool headset)
        {
            this.frame = frame; this.headset = headset;
            host = new GameObject("Sound");
            host.transform.SetParent(frame, false);
            var recordings = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            foreach (var recording in Resources.LoadAll<AudioClip>("RogueFoley"))
                recordings.Add(recording.name, recording);
            foreach (Clip cue in Enum.GetValues(typeof(Clip)))
            {
                string name = cue.ToString();
                if (recordings.TryGetValue(name, out var original))
                {
                    clips[cue] = original;
                    if (recordings.TryGetValue(name + "_2", out var second) &&
                        recordings.TryGetValue(name + "_3", out var third))
                    {
                        takes.Add(cue, new[] { original, second, third });
                        nextTake.Add(cue, 0);
                    }
                }
                else
                {
                    clips[cue] = Build(cue);
                    generatedClips.Add(clips[cue]);
                    if (cue >= Clip.TitleBeat) Debug.LogWarning("Missing combat recording: " + name);
                }
            }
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
            if(combatAudio)
            {
                // One listener hears the whole crossing. In linked play Quest owns that mix.
                if(!headset && !roomAudible)return;
            }
            else if ((room && !roomAudible) || (headset && !room))return;
            var v = voices[next++ % voices.Count];
            v.transform.position = frame.TransformPoint(local);
            if (takes.TryGetValue(clip, out var variants))
            {
                int index = nextTake[clip];
                v.clip = variants[index];
                nextTake[clip] = (index + 1) % variants.Length;
            }
            else v.clip = clips[clip];
            v.spatialBlend = clip <= Clip.Unfold ? 0f : (headset ? 1f : 0.75f);
            v.pitch = 1f + (float)(rng.NextDouble() - 0.5) * 0.08f;
            v.volume = volume * master;
            CaptureOneShot?.Invoke(v.clip,v.volume,v.pitch);
            v.Play();
        }

        /// <summary>Continuous layers, and on the headset the one-shots that the snapshot implies.</summary>
        public void Tick(GateWire w, Session s, float dt, float volume, bool roomSide)
        {
            master = volume; roomAudible = roomSide; combatAudio=w.Is(Cue.RogueRun);
            if(combatAudio)
            {
                if(drone.isPlaying)drone.Stop();
                if(buzz.isPlaying)buzz.Stop();
                if(heart.isPlaying)heart.Stop();
                if(chitter.isPlaying)chitter.Stop();
                return;
            }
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
            foreach (var c in generatedClips) UnityEngine.Object.Destroy(c);
            UnityEngine.Object.Destroy(drone.clip);
            UnityEngine.Object.Destroy(buzz.clip);
            UnityEngine.Object.Destroy(heart.clip);
            UnityEngine.Object.Destroy(chitter.clip);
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
                        for (int i = 0; i < Mathf.Min(d.Length, breath.Length); i++)
                        {
                            float t = i / (float)d.Length;
                            float f = Mathf.Lerp(520, 1650, t * t) * (1 + 0.06f * Mathf.Sin(t * 190f));
                            p1 += f * 6.2831853f / Rate; p2 += f * 1.493f * 6.2831853f / Rate;
                            float env = Mathf.Min(1, t * 14f) * Mathf.Pow(1 - t, 0.6f);
                            d[i] = (Mathf.Sin(p1 + 2.2f * Mathf.Sin(p2)) * 0.6f + breath[i] * 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 260f))) * env;
                        }
                    }
                    break;
                case Clip.Land:
                    d = new float[(int)(Rate * 1.1f)];
                    Thump(d, 0, 130, 34, 0.3f, 1f); Burst(d, 0, 0.12f, 0, 420, 1.2f); Burst(d, 0.01f, 0.05f, 700, 4200, 0.45f);
                    for (int k = 0; k < 6; k++) Ping(d, 0.03f + Rand() * 0.12f, 1700 + Rand() * 2500, 0.008f, 0.3f);
                    break;

                // ── Rogue: title / draft ──────────────────────────────────────
                case Clip.TitleBeat:
                    d = new float[(int)(Rate * 0.5f)];
                    Thump(d, 0, 65, 48, 0.08f, 0.9f);
                    Ping(d, 0.02f, 220, 0.18f, 0.35f);
                    break;
                case Clip.CardReveal:
                    d = new float[(int)(Rate * 0.55f)];
                    Ping(d, 0,      440, 0.06f, 0.5f);
                    Ping(d, 0.05f,  660, 0.06f, 0.45f);
                    Ping(d, 0.10f,  880, 0.08f, 0.4f);
                    Burst(d, 0.10f, 0.04f, 2000, 10000, 0.4f);
                    break;
                case Clip.CardSelect:
                    d = new float[(int)(Rate * 0.35f)];
                    Ping(d, 0, 880, 0.12f, 0.6f); Ping(d, 0.03f, 1320, 0.07f, 0.3f);
                    Thump(d, 0, 140, 80, 0.03f, 0.3f);
                    break;

                // ── Rogue: cast ───────────────────────────────────────────────
                case Clip.CastBolt:
                    d = new float[(int)(Rate * 0.25f)];
                    Burst(d, 0, 0.06f, 2000, 8000, 0.9f); Ping(d, 0.02f, 1200, 0.05f, 0.5f);
                    break;
                case Clip.CastImpact:
                    d = new float[(int)(Rate * 0.45f)];
                    Thump(d, 0, 85, 42, 0.12f, 0.9f); Burst(d, 0, 0.12f, 600, 3000, 0.8f);
                    break;
                case Clip.CastEmber:
                    d = new float[(int)(Rate * 0.5f)];
                    Burst(d, 0, 0.14f, 500, 3000, 0.8f); Thump(d, 0, 95, 50, 0.1f, 0.6f);
                    Ping(d, 0.05f, 700, 0.09f, 0.3f);
                    break;
                case Clip.CastFrost:
                    d = new float[(int)(Rate * 0.2f)];
                    Ping(d, 0, 2800, 0.025f, 0.6f); Burst(d, 0, 0.04f, 4000, 12000, 0.7f);
                    break;
                case Clip.CastChain:
                    d = new float[(int)(Rate * 0.3f)];
                    Ping(d, 0,      1200, 0.018f, 0.6f);
                    Ping(d, 0.01f,  1800, 0.018f, 0.55f);
                    Ping(d, 0.02f,  2400, 0.018f, 0.5f);
                    Burst(d, 0, 0.05f, 1500, 8000, 0.4f);
                    break;
                case Clip.CastLance:
                    d = new float[(int)(Rate * 0.35f)];
                    {
                        var sweep = Noise(0.15f, 500, 3000);
                        int sweepN = sweep.Length;
                        for (int i = 0; i < sweepN && i < d.Length; i++)
                        { float t2 = i / (float)sweepN; d[i] += sweep[i] * t2 * (1 - t2) * 4f * 0.8f; }
                    }
                    Thump(d, 0.08f, 100, 55, 0.07f, 0.5f);
                    break;
                case Clip.CastFan:
                    d = new float[(int)(Rate * 0.5f)];
                    Burst(d, 0,      0.06f, 800, 5000, 0.7f);
                    Burst(d, 0.03f,  0.06f, 800, 5000, 0.65f);
                    Burst(d, 0.06f,  0.06f, 800, 5000, 0.6f);
                    break;
                case Clip.CastNova:
                    d = new float[(int)(Rate * 0.5f)];
                    Thump(d, 0, 52, 34, 0.18f, 1.0f);
                    {
                        var rev = Noise(0.35f, 80, 2000);
                        for (int i = 0; i < rev.Length && i < d.Length; i++)
                        { float t2 = 1f - i / (float)rev.Length; d[i] += rev[i] * t2 * t2 * 0.6f; }
                    }
                    break;
                case Clip.CastGlaive:
                    d = new float[(int)(Rate * 0.35f)];
                    Ping(d, 0, 1600, 0.09f, 0.7f); Burst(d, 0.02f, 0.08f, 1200, 6000, 0.5f);
                    break;
                case Clip.GlaiveReturn:
                    d = new float[(int)(Rate * 0.4f)];
                    Ping(d, 0,     1800, 0.12f, 0.5f);
                    Ping(d, 0.05f, 2200, 0.1f,  0.4f);
                    break;
                case Clip.CastMine:
                    d = new float[(int)(Rate * 0.2f)];
                    Ping(d, 0, 3200, 0.025f, 0.7f); Burst(d, 0, 0.03f, 2000, 10000, 0.5f);
                    break;
                case Clip.MineArmed:
                    d = new float[(int)(Rate * 1.0f)];
                    Ping(d, 0,    800, 0.08f, 0.5f);
                    Ping(d, 0.4f, 800, 0.08f, 0.45f);
                    break;
                case Clip.MineDetonate:
                    d = new float[(int)(Rate * 1.0f)];
                    Thump(d, 0, 150, 38, 0.33f, 1f); Burst(d, 0, 0.09f, 0, 520, 1.3f); Burst(d, 0.004f, 0.03f, 600, 3200, 0.5f);
                    Burst(d, 0.06f, 0.16f, 2200, 13000, 0.9f);
                    for (int k = 0; k < 30; k++) Ping(d, Rand() * 0.6f, 1900 + Rand() * 7000, 0.02f + Rand() * 0.08f, (0.1f + Rand() * 0.25f));
                    break;
                case Clip.CastLeech:
                    d = new float[(int)(Rate * 0.5f)];
                    {
                        float[] buf = new float[(int)(Rate * 0.5f)];
                        Ping(buf, 0, 1200, 0.22f, 0.7f);
                        // frequency glide: add lower frequency over time to simulate downward slide
                        Ping(buf, 0.08f, 900, 0.18f, 0.5f);
                        Ping(buf, 0.16f, 700, 0.14f, 0.35f);
                        for (int i = 0; i < d.Length; i++) d[i] = buf[i];
                    }
                    break;
                case Clip.CastAegis:
                    d = new float[(int)(Rate * 0.45f)];
                    Ping(d, 0,      1760, 0.07f, 0.6f);
                    Ping(d, 0.02f,  2200, 0.08f, 0.55f);
                    Ping(d, 0.04f,  2640, 0.09f, 0.5f);
                    break;
                case Clip.AegisBlock:
                    d = new float[(int)(Rate * 0.4f)];
                    Thump(d, 0, 120, 55, 0.1f, 0.9f); Burst(d, 0, 0.05f, 2500, 10000, 0.5f);
                    break;
                case Clip.AegisReflect:
                    d = new float[(int)(Rate * 0.25f)];
                    Burst(d, 0, 0.05f, 2500, 10000, 0.9f); Ping(d, 0.02f, 2400, 0.04f, 0.6f);
                    break;

                // ── Rogue: Soul Bombs ─────────────────────────────────────────
                case Clip.BombOrbit:
                    return Loop("BombOrbit", 2f, buf =>
                    {
                        float[] tone = new float[buf.Length];
                        for (int i = 0; i < buf.Length; i++)
                        {
                            float t2 = i / (float)Rate;
                            tone[i] = Mathf.Sin(t2 * 80f * 6.2831853f) * 0.5f;
                        }
                        float[] nz = Noise(buf.Length / (float)Rate, 1200, 5000);
                        for (int i = 0; i < buf.Length; i++) buf[i] = tone[i] * 0.6f + nz[i] * 0.08f;
                    });
                case Clip.BombGrab:
                    d = new float[(int)(Rate * 0.25f)];
                    Thump(d, 0, 135, 70, 0.06f, 0.8f); Ping(d, 0.02f, 900, 0.07f, 0.5f);
                    break;
                case Clip.BombThrow:
                    d = new float[(int)(Rate * 0.3f)];
                    {
                        var sw = Noise(0.2f, 200, 1200);
                        for (int i = 0; i < sw.Length && i < d.Length; i++)
                        { float t2 = i / (float)sw.Length; d[i] += sw[i] * t2 * (1 - t2) * 4f * 0.8f; }
                    }
                    break;
                case Clip.BombBurst:
                    d = new float[(int)(Rate * 1.2f)];
                    Thump(d, 0, 150, 38, 0.33f, 1f); Burst(d, 0, 0.09f, 0, 800, 1.2f);
                    for (int k = 0; k < 12; k++) Ping(d, 0.05f + Rand() * 0.5f, 1200 + Rand() * 5000, 0.015f + Rand() * 0.06f, 0.25f);
                    break;

                // ── Rogue: Recall ─────────────────────────────────────────────
                case Clip.RecallCharge:
                    d = new float[(int)(Rate * 0.7f)];
                    {
                        float phase2 = 0;
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t2 = i / (float)d.Length;
                            float freq = Mathf.Lerp(50, 120, t2);
                            phase2 += freq * 6.2831853f / Rate;
                            float env = t2 * (1 - t2 * 0.6f);
                            d[i] = Mathf.Sin(phase2) * env * 0.8f;
                        }
                    }
                    break;
                case Clip.RecallPull:
                    d = new float[(int)(Rate * 0.9f)];
                    {
                        float phase2 = 0;
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t2 = i / (float)d.Length;
                            float freq = Mathf.Lerp(50, 120, t2);
                            phase2 += freq * 6.2831853f / Rate;
                            float env = t2 < 0.7f ? t2 / 0.7f * (1 - t2 * 0.5f) : (1 - t2) / 0.3f;
                            d[i] = Mathf.Sin(phase2) * env * 0.7f;
                        }
                    }
                    Ping(d, 0.5f, 1200, 0.07f, 0.6f);
                    break;

                // ── Rogue: enemies ────────────────────────────────────────────
                case Clip.GhostWail:
                    d = new float[(int)(Rate * 0.8f)];
                    {
                        float p1 = 0;
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t2 = i / (float)d.Length;
                            float freq = Mathf.Lerp(400, 650, t2 * (1 - t2) * 4f);
                            p1 += freq * 6.2831853f / Rate;
                            float env = Mathf.Min(1, t2 * 8f) * Mathf.Pow(1 - t2, 0.8f);
                            d[i] = Mathf.Sin(p1) * env * 0.5f;
                        }
                        var breath = Noise(0.8f, 300, 1800);
                        for (int i = 0; i < Mathf.Min(d.Length, breath.Length); i++)
                        { float t2 = i / (float)d.Length; d[i] += breath[i] * 0.2f * (1 - t2); }
                    }
                    break;
                case Clip.PumpkinBounce:
                    d = new float[(int)(Rate * 0.4f)];
                    Thump(d, 0, 105, 50, 0.08f, 0.9f); Burst(d, 0.01f, 0.08f, 600, 2000, 0.5f);
                    break;
                case Clip.WraithScythe:
                    d = new float[(int)(Rate * 0.4f)];
                    {
                        var sw = Noise(0.3f, 2000, 8000);
                        for (int i = 0; i < sw.Length && i < d.Length; i++)
                        { float t2 = i / (float)sw.Length; d[i] += sw[i] * t2 * (1 - t2) * 4f * 0.9f; }
                    }
                    break;
                case Clip.EnemyHit:
                    d = new float[(int)(Rate * 0.3f)];
                    Thump(d, 0, 110, 55, 0.07f, 0.8f); Burst(d, 0, 0.06f, 800, 5000, 0.6f);
                    break;
                case Clip.EnemyDie:
                    d = new float[(int)(Rate * 0.5f)];
                    Ping(d, 0, 900, 0.1f, 0.6f); Ping(d, 0.05f, 550, 0.14f, 0.4f);
                    {
                        var nz = Noise(0.4f, 100, 2000);
                        for (int i = 0; i < nz.Length && i < d.Length; i++)
                        { float t2 = i / (float)nz.Length; d[i] += nz[i] * (1 - t2) * 0.3f; }
                    }
                    break;

                // ── Rogue: wave / mana ────────────────────────────────────────
                case Clip.WaveStart:
                    d = new float[(int)(Rate * 0.8f)];
                    Ping(d, 0,     523, 0.3f, 0.7f);
                    Ping(d, 0,    1047, 0.2f, 0.3f);
                    Ping(d, 0,    1569, 0.15f, 0.15f);
                    break;
                case Clip.WaveEnd:
                    d = new float[(int)(Rate * 1.0f)];
                    Ping(d, 0,     659, 0.35f, 0.65f);
                    Ping(d, 0.07f, 988, 0.3f, 0.55f);
                    Ping(d, 0,    1976, 0.15f, 0.2f);
                    break;
                case Clip.ManaDry:
                    d = new float[Rate / 3];
                    Ping(d, 0, 196, 0.07f, 0.7f); Ping(d, 0.1f, 165, 0.09f, 0.6f);
                    break;
                case Clip.ManaRestore:
                    d = new float[(int)(Rate * 0.4f)];
                    Ping(d, 0,     660, 0.09f, 0.5f);
                    Ping(d, 0.07f, 880, 0.1f, 0.45f);
                    break;

                // ── Rogue: boss ───────────────────────────────────────────────
                case Clip.BossAppear:
                    d = new float[(int)(Rate * 1.5f)];
                    Thump(d, 0, 42, 24, 0.55f, 1f);
                    Ping(d, 0.1f, 220, 0.5f, 0.4f);
                    Ping(d, 0.1f, 110, 0.6f, 0.25f);
                    break;
                case Clip.BossWindup:
                    d = new float[(int)(Rate * 0.9f)];
                    {
                        float phase2 = 0;
                        for (int i = 0; i < d.Length; i++)
                        {
                            float t2 = i / (float)d.Length;
                            float freq = Mathf.Lerp(60, 320, t2 * t2);
                            phase2 += freq * 6.2831853f / Rate;
                            float env = t2 * Mathf.Pow(1 - t2 * 0.5f, 2f);
                            d[i] = Mathf.Sin(phase2) * env * 0.6f;
                        }
                        var nz = Noise(0.9f, 200, 4000);
                        for (int i = 0; i < Mathf.Min(d.Length, nz.Length); i++)
                        { float t2 = i / (float)d.Length; d[i] += nz[i] * t2 * 0.4f; }
                    }
                    break;
                case Clip.BossGlassBreak:
                    d = new float[(int)(Rate * 2.5f)];
                    Burst(d, 0, 0.22f, 2200, 13000, 1.3f);
                    for (int k = 0; k < 100; k++)
                    {
                        float at = Rand() * Rand() * 2.0f;
                        Ping(d, at, 1900 + Rand() * 8200, 0.02f + Rand() * 0.14f, (0.12f + Rand() * 0.35f) * (1 - at / 2.1f));
                    }
                    Thump(d, 0, 100, 44, 0.25f, 0.9f);
                    break;
                case Clip.BossSwipe:
                    d = new float[(int)(Rate * 1.4f)];
                    {
                        var grit = Noise(0.6f, 300, 4000);
                        for (int i = 0; i < grit.Length && i < d.Length; i++)
                        { float t2 = i / (float)grit.Length; d[i] += grit[i] * t2 * (1 - t2) * 4f * 0.7f; }
                    }
                    Thump(d, 0.55f, 150, 38, 0.33f, 1f); Burst(d, 0.55f, 0.09f, 0, 520, 1.1f);
                    break;
                case Clip.BossHit:
                    d = new float[(int)(Rate * 0.5f)];
                    Ping(d, 0, 2200, 0.04f, 0.6f); Thump(d, 0, 110, 55, 0.1f, 0.9f);
                    break;
                case Clip.BossDodge:
                    d = new float[(int)(Rate * 0.3f)];
                    Burst(d, 0, 0.05f, 2000, 9000, 0.7f); Ping(d, 0.02f, 1800, 0.05f, 0.4f);
                    break;

                // ── Rogue: outcome ────────────────────────────────────────────
                case Clip.CrownThunder:
                    d = new float[(int)(Rate*.78f)];
                    Burst(d,0,.045f,1400,7400,.69f);
                    Thump(d,.012f,160,45,.31f,.93f);
                    Burst(d,.045f,.27f,140,1700,.57f);
                    Thump(d,.16f,75,36,.39f,.37f);
                    break;
                case Clip.PlayerHurt:
                    d=new float[Rate/2]; Thump(d,0,168,44,.13f,.92f);
                    Burst(d,.015f,.09f,260,2600,.66f); Ping(d,.052f,318,.095f,.33f); break;
                case Clip.CastSeam:
                    d=new float[Rate/5]; Ping(d,0,1520,.036f,.61f);
                    Ping(d,.022f,2210,.043f,.37f); break;
                case Clip.Victory:
                    d = new float[(int)(Rate * 2.0f)];
                    Ping(d, 0,     261.6f, 0.5f,  0.6f);  // C4
                    Ping(d, 0.18f, 329.6f, 0.5f,  0.6f);  // E4
                    Ping(d, 0.36f, 392f,   0.5f,  0.6f);  // G4
                    Ping(d, 0.54f, 523.3f, 0.55f, 0.65f); // C5
                    Ping(d, 0.72f, 659.3f, 0.6f,  0.7f);  // E5
                    Ping(d, 0.72f, 1318f,  0.4f,  0.25f);
                    break;
                case Clip.Defeat:
                    d = new float[(int)(Rate * 1.2f)];
                    Ping(d, 0,     220, 0.3f, 0.7f);
                    Ping(d, 0.25f, 147, 0.4f, 0.65f);
                    {
                        var nz = Noise(0.9f, 50, 1500);
                        for (int i = 0; i < nz.Length && i < d.Length; i++)
                        { float t2 = i / (float)nz.Length; d[i] += nz[i] * (1 - t2) * 0.3f; }
                    }
                    break;
                case Clip.NewRun:
                    d = new float[(int)(Rate * 0.3f)];
                    Ping(d, 0, 1047, 0.08f, 0.6f); Ping(d, 0.05f, 1568, 0.08f, 0.45f);
                    Thump(d, 0, 140, 80, 0.03f, 0.3f);
                    break;

                default:
                    d = new float[Rate / 12];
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
