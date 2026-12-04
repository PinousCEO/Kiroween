using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// Drives all one-shot sound effects for the rogue-lite mode.
    /// Call Tick() once per frame, passing the previous and current GateWire snapshots.
    /// </summary>
    public sealed class RogueSound
    {
        readonly Sound sound;
        readonly Transform frame;

        // ── per-cast duplicate guard ──────────────────────────────────────────
        readonly HashSet<int> playedCasts = new HashSet<int>();

        // ── last-frame state mirrors ──────────────────────────────────────────
        int   lastCastId;
        int   lastKills;
        int   lastWave;
        RoguePhase lastPhase;
        HuntPhase  lastBossPhase;
        float lastMineSetAt   = -200f;
        float lastMineBurstAt = -200f;
        float lastAegisBlockAt = -200f;
        float lastRecallAt    = -200f;
        float lastHurtAt      = -200f;
        int   lastBossHp;
        bool  lastOver;

        // ── Soul Bomb orbit loop throttle ─────────────────────────────────────
        float nextOrbitPlay = 0f;

        public RogueSound(Sound sound, Transform frame)
        {
            this.sound = sound;
            this.frame = frame;
        }

        /// <summary>
        /// Process one frame of rogue sound events.
        /// </summary>
        /// <param name="prev">GateWire from the previous frame (may be null on the very first frame).</param>
        /// <param name="w">GateWire for the current frame.</param>
        /// <param name="run">Current RogueRun; may be null if the rogue cue is not active.</param>
        /// <param name="dt">Frame delta time in seconds.</param>
        public void Tick(GateWire prev, GateWire w, RogueRun run, float dt)
        {
            if (run == null || sound == null || w == null) return;

            float now = w.cueTime;

            // ── Title beat (external caller expected, but guard here) ──────────
            if (run.phase == RoguePhase.Title && lastPhase != RoguePhase.Title)
            {
                sound.Play(Sound.Clip.TitleBeat, Vector3.zero, false, 0.6f);
            }

            // ── Phase transitions ─────────────────────────────────────────────
            if (run.phase != lastPhase)
            {
                // Clear the cast guard on phase change so IDs from the new phase are fresh
                if (run.phase == RoguePhase.Wave || run.phase == RoguePhase.Boss || run.phase == RoguePhase.Draft)
                    playedCasts.Clear();

                switch (run.phase)
                {
                    case RoguePhase.Draft:
                        if (lastPhase == RoguePhase.Wave || lastPhase == RoguePhase.Boss)
                            sound.Play(Sound.Clip.WaveEnd, Vector3.zero, false, 0.9f);
                        else if (lastPhase == RoguePhase.Title || lastPhase == RoguePhase.Opening)
                            sound.Play(Sound.Clip.CardReveal, Vector3.zero, false, 0.8f);
                        break;
                    case RoguePhase.Wave:
                        sound.Play(Sound.Clip.WaveStart, Vector3.zero, false, 0.85f);
                        break;
                    case RoguePhase.Boss:
                        sound.Play(Sound.Clip.BossAppear, Vector3.zero, false, 1f);
                        break;
                    case RoguePhase.Won:
                        sound.Play(Sound.Clip.Victory, Vector3.zero, false, 1f);
                        break;
                    case RoguePhase.Lost:
                        sound.Play(Sound.Clip.Defeat, Vector3.zero, false, 1f);
                        break;
                }
            }

            // ── Card selection (Draft → Wave) ─────────────────────────────────
            if (lastPhase == RoguePhase.Draft && run.phase == RoguePhase.Wave)
            {
                sound.Play(Sound.Clip.CardSelect, Vector3.zero, false, 0.75f);
            }

            // ── New run / retry ───────────────────────────────────────────────
            if (lastOver && !run.Over && run.phase == RoguePhase.Title)
            {
                sound.Play(Sound.Clip.NewRun, Vector3.zero, false, 0.7f);
            }

            // ── Spells / casts ────────────────────────────────────────────────
            foreach (var cast in run.casts)
            {
                if (cast == null || cast.id == 0) continue;
                if (!IsNewCast(cast))             continue;
                if (playedCasts.Contains(cast.id)) continue;
                playedCasts.Add(cast.id);

                bool fromRoom = cast.from.z >= 0;
                bool toRoom   = cast.to.z   >= 0;

                // Launch sound at cast origin
                var launchClip = LaunchClipFor(cast.spell);
                sound.Play(launchClip, cast.from, fromRoom, 0.85f);

                // Seam crossing sound (if the shot crosses the glass boundary)
                if (cast.hasSeam)
                {
                    sound.Play(Sound.Clip.CastImpact, cast.seam, false, 0.5f);
                }

                // Impact sound at destination (only for hits)
                if (cast.hit)
                {
                    var impactClip = ImpactClipFor(cast.spell);
                    sound.Play(impactClip, cast.to, toRoom, 0.8f);
                }
            }

            // ── Mine events ───────────────────────────────────────────────────
            if (run.mineSetAt > lastMineSetAt + 0.01f)
            {
                sound.Play(Sound.Clip.CastMine, run.minePoint, false, 0.8f);
                // Arm pulse a bit after placement
                sound.Play(Sound.Clip.MineArmed, run.minePoint, false, 0.5f);
            }
            if (run.mineBurstAt > lastMineBurstAt + 0.01f)
            {
                sound.Play(Sound.Clip.MineDetonate, run.minePoint, false, 1f);
            }

            // ── Aegis block / reflect ─────────────────────────────────────────
            if (run.aegisBlockAt > lastAegisBlockAt + 0.01f)
            {
                sound.Play(Sound.Clip.AegisBlock, Vector3.zero, false, 0.9f);
                // Reflection shot happens shortly after block
                sound.Play(Sound.Clip.AegisReflect, Vector3.zero, false, 0.75f);
            }

            // ── Recall ────────────────────────────────────────────────────────
            if (run.recallAt > lastRecallAt + 0.01f)
            {
                sound.Play(Sound.Clip.RecallCharge, Vector3.zero, false, 0.8f);
                // Pull sound for each escaped enemy being recalled
                foreach (var e in run.enemies)
                {
                    if (e == null) continue;
                    if (e.state == RogueEnemyState.Returning)
                    {
                        // Returning enemies were on the room side, play from there
                        sound.Play(Sound.Clip.RecallPull, e.Position(now), true, 0.65f);
                    }
                }
            }

            // ── Mana dry / restore ────────────────────────────────────────────
            if (prev != null)
            {
                var prevRun = prev.rogue;
                if (prevRun != null && !ReferenceEquals(prevRun, run))
                {
                    if (run.dryAt > prevRun.dryAt + 0.01f)
                        sound.Play(Sound.Clip.ManaDry, Vector3.zero, false, 0.6f);

                    // Mana crossing upward threshold (restore) — rough heuristic: mana jumped
                    bool wasLow  = prevRun.mana < prevRun.maxMana * 0.25f;
                    bool nowFull = run.mana >= run.maxMana * 0.5f;
                    if (wasLow && nowFull)
                        sound.Play(Sound.Clip.ManaRestore, Vector3.zero, false, 0.55f);
                }
            }

            // ── Enemy sounds ──────────────────────────────────────────────────
            if (prev != null)
            {
                var prevRun = prev.rogue;
                for (int i = 0; i < run.enemies.Length; i++)
                {
                    var e = run.enemies[i];
                    if (e == null) continue;

                    bool inRoom = e.state == RogueEnemyState.Escaped;
                    var pos = e.Position(now);

                    // Enemy appeared (spawned — moved from Empty to Inside)
                    if (prevRun != null && !ReferenceEquals(prevRun, run) && i < prevRun.enemies.Length)
                    {
                        var pe = prevRun.enemies[i];
                        if (pe != null && pe.state == RogueEnemyState.Empty && e.state == RogueEnemyState.Inside)
                        {
                            var appearClip = EnemyAppearClipFor(e.kind);
                            sound.Play(appearClip, pos, false, 0.6f);
                        }

                        // Enemy hit (hp dropped)
                        if (pe != null && e.state != RogueEnemyState.Empty && e.state != RogueEnemyState.Dead
                            && pe.hp > e.hp && e.hp > 0)
                        {
                            sound.Play(Sound.Clip.EnemyHit, pos, inRoom, 0.75f);
                        }

                        // Enemy died
                        if (pe != null && pe.state != RogueEnemyState.Dead && e.state == RogueEnemyState.Dead)
                        {
                            sound.Play(Sound.Clip.EnemyDie, pos, inRoom, 0.8f);
                        }

                        // Pumpkin bounced (Escaped state transition that isn't its first escape)
                        if (pe != null && e.kind == RogueKind.Pumpkin
                            && pe.state == RogueEnemyState.Inside && e.state == RogueEnemyState.Escaped)
                        {
                            sound.Play(Sound.Clip.PumpkinBounce, pos, true, 0.7f);
                        }

                        // Wraith approaching
                        if (pe != null && e.kind == RogueKind.Wraith
                            && pe.state == RogueEnemyState.Inside && e.state == RogueEnemyState.Escaped)
                        {
                            sound.Play(Sound.Clip.WraithScythe, pos, true, 0.65f);
                        }
                    }
                }
            }

            // ── Soul Bomb orbit loop (throttled one-shot approximation) ───────
            if (run.SoulBombsActive)
            {
                bool anyOrbiting = false;
                for (int i = 0; i < RogueRun.SoulBombCount; i++)
                {
                    if (run.soulBombs != null && i < run.soulBombs.Length
                        && run.soulBombs[i] != null
                        && run.soulBombs[i].phase == SoulBombPhase.Orbit)
                    {
                        anyOrbiting = true;
                        break;
                    }
                }
                if (anyOrbiting && now >= nextOrbitPlay)
                {
                    sound.Play(Sound.Clip.BombOrbit, Vector3.zero, false, 0.35f);
                    nextOrbitPlay = now + 0.5f;
                }
            }

            // ── Soul Bomb grab / throw / burst ────────────────────────────────
            if (prev != null)
            {
                var prevRun = prev.rogue;
                if (prevRun != null && run.soulBombs != null && prevRun.soulBombs != null)
                {
                    for (int i = 0; i < RogueRun.SoulBombCount; i++)
                    {
                        if (i >= run.soulBombs.Length || i >= prevRun.soulBombs.Length) break;
                        var bomb = run.soulBombs[i];
                        var pbomb = prevRun.soulBombs[i];
                        if (bomb == null || pbomb == null) continue;

                        if (pbomb.phase == SoulBombPhase.Orbit && bomb.phase == SoulBombPhase.Held)
                            sound.Play(Sound.Clip.BombGrab, Vector3.zero, false, 0.75f);
                        else if (pbomb.phase == SoulBombPhase.Held && bomb.phase == SoulBombPhase.Flying)
                            sound.Play(Sound.Clip.BombThrow, Vector3.zero, false, 0.75f);
                        else if (pbomb.phase == SoulBombPhase.Flying && bomb.phase == SoulBombPhase.Recharging)
                            sound.Play(Sound.Clip.BombBurst, run.SoulBombPosition(i, now, w.eye), false, 1f);
                    }
                }
            }

            // ── Boss phase sounds ─────────────────────────────────────────────
            var boss = run.boss;
            if (boss != null)
            {
                Vector3 bossPos = boss.BossPosition(w.size, now);

                if (boss.phase != lastBossPhase)
                {
                    switch (boss.phase)
                    {
                        case HuntPhase.Windup:
                            sound.Play(Sound.Clip.BossWindup, bossPos, false, 0.9f);
                            break;
                        case HuntPhase.Charge:
                            sound.Play(Sound.Clip.BossSwipe, bossPos, false, 0.95f);
                            break;
                    }
                }

                // Glass break: detected when glassAt is first set during the Charge phase
                if (prev != null)
                {
                    var prevBoss = prev.hunt;
                    if (prevBoss != null && boss.glassAt >= 0
                        && (prevBoss.glassAt < 0 || boss.glassAt > prevBoss.glassAt + 0.01f))
                    {
                        sound.Play(Sound.Clip.BossGlassBreak, bossPos, false, 1f);
                    }
                }

                // Boss hurt
                if (boss.hurtAt > lastHurtAt + 0.01f)
                {
                    sound.Play(Sound.Clip.BossHit, bossPos, false, 0.9f);
                }

                // Player dodge (swipesDodged increased)
                if (prev != null && prev.rogue != null && run.swipesDodged > prev.rogue.swipesDodged)
                {
                    sound.Play(Sound.Clip.BossDodge, Vector3.zero, false, 0.7f);
                }

                lastBossPhase = boss.phase;
                lastHurtAt    = boss.hurtAt;
                lastBossHp    = boss.bossHp;
            }

            // ── Glaive return ─────────────────────────────────────────────────
            if (prev != null)
            {
                var prevRun = prev.rogue;
                if (prevRun != null)
                {
                    // Glaive return: mana jumped upward in a small window without a full restore
                    bool glaiveReturn = run.spell == SpellKind.Glaive
                        && run.mana > prevRun.mana + 1.5f && run.mana < prevRun.mana + 15f;
                    if (glaiveReturn)
                        sound.Play(Sound.Clip.GlaiveReturn, Vector3.zero, false, 0.65f);
                }
            }

            // ── State save ───────────────────────────────────────────────────
            lastCastId       = run.casts != null ? LatestCastId(run) : lastCastId;
            lastKills        = run.kills;
            lastWave         = run.wave;
            lastPhase        = run.phase;
            lastMineSetAt    = run.mineSetAt;
            lastMineBurstAt  = run.mineBurstAt;
            lastAegisBlockAt = run.aegisBlockAt;
            lastRecallAt     = run.recallAt;
            lastOver         = run.Over;
        }

        // ── helpers ───────────────────────────────────────────────────────────

        bool IsNewCast(RogueCast c) => c.id > lastCastId;

        int LatestCastId(RogueRun run)
        {
            int max = lastCastId;
            foreach (var c in run.casts)
                if (c != null && c.id > max) max = c.id;
            return max;
        }

        static Sound.Clip LaunchClipFor(SpellKind spell)
        {
            switch (spell)
            {
                case SpellKind.Ember:  return Sound.Clip.CastEmber;
                case SpellKind.Frost:  return Sound.Clip.CastFrost;
                case SpellKind.Chain:  return Sound.Clip.CastChain;
                case SpellKind.Recall: return Sound.Clip.RecallCharge;
                case SpellKind.Lance:  return Sound.Clip.CastLance;
                case SpellKind.Fan:    return Sound.Clip.CastFan;
                case SpellKind.Nova:   return Sound.Clip.CastNova;
                case SpellKind.Echo:   return Sound.Clip.BombThrow;
                case SpellKind.Mine:   return Sound.Clip.CastMine;
                case SpellKind.Leech:  return Sound.Clip.CastLeech;
                case SpellKind.Aegis:  return Sound.Clip.CastAegis;
                case SpellKind.Glaive: return Sound.Clip.CastGlaive;
                default:               return Sound.Clip.CastBolt;
            }
        }

        static Sound.Clip ImpactClipFor(SpellKind spell)
        {
            switch (spell)
            {
                case SpellKind.Ember:  return Sound.Clip.CastImpact;
                case SpellKind.Frost:  return Sound.Clip.CastImpact;
                case SpellKind.Chain:  return Sound.Clip.CastImpact;
                case SpellKind.Nova:   return Sound.Clip.BombBurst;
                case SpellKind.Aegis:  return Sound.Clip.AegisBlock;
                default:               return Sound.Clip.CastImpact;
            }
        }

        static Sound.Clip EnemyAppearClipFor(RogueKind kind)
        {
            switch (kind)
            {
                case RogueKind.Ghost:   return Sound.Clip.GhostWail;
                case RogueKind.Pumpkin: return Sound.Clip.PumpkinBounce;
                case RogueKind.Wraith:  return Sound.Clip.WraithScythe;
                default:                return Sound.Clip.GhostWail;
            }
        }
    }
}
