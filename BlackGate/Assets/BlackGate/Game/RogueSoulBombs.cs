using System;
using UnityEngine;

namespace BlackGate
{
    public enum SoulBombPhase { Orbit, Held, Flying, Recharging }

    [Serializable]
    public sealed class SoulBombState
    {
        public SoulBombPhase phase;
        public Vector3 start, seam, end;
        public float at, duration, impactAt = -100;
        public int shotId;
        public bool roomFlight;
    }

    public sealed partial class RogueRun
    {
        public const int SoulBombCount = 3;
        public const float SoulBombRadius = .032f, SoulBombRecharge = 2f;
        public SoulBombState[] soulBombs = { new SoulBombState(), new SoulBombState(), new SoulBombState() };
        public int heldBombSlot = -1;
        public bool bombAimed, bombRoomAim;
        public Vector3 bombPalm, bombSeam, bombTarget;

        [NonSerialized] float bombSampleAt;
        public bool SoulBombsActive => spell == SpellKind.Echo && soulBombs != null &&
            soulBombs.Length == SoulBombCount && (phase == RoguePhase.Wave || phase == RoguePhase.Boss);
        public bool HoldingSoulBomb => soulBombs != null && (uint)heldBombSlot < (uint)soulBombs.Length &&
            soulBombs[heldBombSlot] != null && soulBombs[heldBombSlot].phase == SoulBombPhase.Held;
        public static float SoulBurstRadius(Vector2 size) => Mathf.Clamp(size.x * .50f, .22f, .45f);

        static bool ValidBombHand(Vector3 palm, Vector3 aim, HeadSample head) =>
            head != null && head.tracked && head.size.x > 0 && head.size.y > 0 &&
            palm.z < -.008f && (palm - head.eye).sqrMagnitude <= 1.35f * 1.35f &&
            aim.sqrMagnitude > .0001f && aim.sqrMagnitude < 100f;

        static Vector3 OrbitPoint(int slot, float t, Vector3 eye)
        {
            float angle = .80f * t + slot * (2 * Mathf.PI / SoulBombCount);
            var p = eye + new Vector3(.245f * Mathf.Cos(angle), -.14f + .075f * Mathf.Sin(angle),
                .285f + .085f * Mathf.Sin(angle));
            p.z = Mathf.Min(-SoulBombRadius - .024f, p.z);
            return p;
        }

        public static Vector3 SoulBombFlightPosition(Vector3 start, Vector3 seam, Vector3 end, float phase, bool roomFlight)
        {
            if (!roomFlight) return RogueEnemy.ReturnPosition(start, seam, end, phase);
            float u = Mathf.Clamp01(phase);
            return Vector3.Lerp(start, end, u) + Vector3.up * (.24f * u * (1 - u));
        }

        public Vector3 SoulBombPosition(int slot, float t, HeadSample head) => SoulBombPosition(slot, t, head.eye);
        public Vector3 SoulBombPosition(int slot, float t, Vector3 eye)
        {
            var bomb = soulBombs[slot];
            float f = bomb.duration > 0 ? Mathf.Clamp01((t - bomb.at) / bomb.duration) : 1;
            switch (bomb.phase)
            {
                case SoulBombPhase.Held: return Vector3.Lerp(bomb.start, bomb.end, f);
                case SoulBombPhase.Flying: return SoulBombFlightPosition(bomb.start, bomb.seam, bomb.end, f, bomb.roomFlight);
                case SoulBombPhase.Recharging: return bomb.end;
                default: return Vector3.Lerp(bomb.start, OrbitPoint(slot, t, eye), Mathf.SmoothStep(0, 1, f));
            }
        }

        static Vector3 BombAnchor(Vector3 palm, Vector3 direction)
        {
            Vector3 anchor = palm + direction * (SoulBombRadius + .052f);
            anchor.z = Mathf.Min(anchor.z, -SoulBombRadius - .012f);
            return anchor;
        }

        // A hand already touching a bomb wins over a more distant ray pick.
        // An enemy never participates in this selection.
        public bool TryGrabSoulBomb(Vector3 palm, Vector3 aim, float t, HeadSample head)
        {
            if (!SoulBombsActive || HoldingSoulBomb || !ValidBombHand(palm, aim, head)) return false;
            Vector3 direction = aim.normalized;
            int slot = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < soulBombs.Length; i++)
            {
                if (soulBombs[i].phase != SoulBombPhase.Orbit) continue;
                Vector3 offset = SoulBombPosition(i, t, head) - palm;
                float distance = offset.magnitude;
                float d = Vector3.Dot(offset, direction);
                bool touching = distance <= .095f;
                if (!touching && (d < 0 || distance > .75f || (offset - direction * d).sqrMagnitude > .065f * .065f)) continue;
                float score = touching ? distance - 1 : d;
                if (score < best) { slot = i; best = score; }
            }
            if (slot < 0) return false;
            var bomb = soulBombs[slot];
            Vector3 start = SoulBombPosition(slot, t, head);
            bomb.phase = SoulBombPhase.Held;
            bomb.at = bombSampleAt = t;
            bomb.duration = .10f;
            bomb.start = start;
            bomb.end = BombAnchor(palm, direction);
            heldBombSlot = slot;
            bombPalm = palm;
            ReadBombAim(palm, direction, t, head.size);
            return true;
        }

        public void MoveHeldSoulBomb(Vector3 palm, Vector3 aim, float t, HeadSample head)
        {
            if (!HoldingSoulBomb) return;
            if (!SoulBombsActive || !ValidBombHand(palm, aim, head)) { DropSoulBomb(t); return; }
            var bomb = soulBombs[heldBombSlot];
            var direction = aim.normalized;
            var anchor = BombAnchor(palm, direction);
            if ((anchor - bomb.end).sqrMagnitude > .000001f)
            {
                bomb.start = SoulBombPosition(heldBombSlot, t, head);
                bomb.end = anchor;
                bomb.at = t;
                bomb.duration = .055f;
            }
            bombSampleAt = t;
            bombPalm = palm;
            ReadBombAim(palm, direction, t, head.size);
        }

        static float BombFlight(Vector3 start, Vector3 seam, Vector3 landing, bool room)
        {
            float distance = room ? Vector3.Distance(start, landing)
                : Vector3.Distance(start, seam) + Vector3.Distance(seam, landing);
            return Mathf.Clamp(distance / 1.75f, .30f, .70f);
        }

        void ReadBombAim(Vector3 palm, Vector3 direction, float t, Vector2 size)
        {
            bombAimed = GlassRay(palm, direction, size, out bombSeam);
            bombRoomAim = false;
            bombTarget = bombAimed ? bombSeam + direction * Mathf.Min(.30f / direction.z, .70f) : default;
            int slot = Aim(palm, direction, t, size, out Vector3 strike);
            if (slot == -1) return;
            bool room = strike.z < -.012f;
            if (room && bombAimed && Vector3.Dot(strike - palm, direction) >= Vector3.Distance(palm, bombSeam)) return;
            if (!room && (!bombAimed || strike.z < .008f)) return;
            if (slot >= 0 && enemies[slot].state != (room ? RogueEnemyState.Escaped : RogueEnemyState.Inside)) return;
            if (slot == -2 && room && boss.phase != HuntPhase.Charge) return;
            bombAimed = true;
            bombRoomAim = room;
            if (room) bombSeam = default;
            bombTarget = strike;
            if (slot < 0) return;
            float flight = BombFlight(palm, bombSeam, strike, room);
            Vector3 lead = enemies[slot].Position(t + flight);
            if ((room && lead.z < -.012f) || (!room && lead.z > .008f)) bombTarget = lead;
        }

        public bool ReleaseSoulBomb(Vector3 palm, Vector3 aim, float t, HeadSample head)
        {
            MoveHeldSoulBomb(palm, aim, t, head);
            if (!HoldingSoulBomb) return false;
            int cost = Cost(SpellKind.Echo);
            if (!bombAimed || mana < cost)
            {
                if (bombAimed && mana < cost) dryAt = t;
                DropSoulBomb(t);
                return false;
            }
            var bomb = soulBombs[heldBombSlot];
            bomb.start = SoulBombPosition(heldBombSlot, t, head);
            bomb.end = bombTarget;
            bomb.seam = bombSeam;
            bomb.roomFlight = bombRoomAim;
            bomb.phase = SoulBombPhase.Flying;
            bomb.at = t;
            bomb.duration = BombFlight(bomb.start, bomb.seam, bomb.end, bomb.roomFlight);
            bomb.shotId++;
            mana -= cost;
            ClearBombAim();
            return true;
        }

        public void DropSoulBomb(float t)
        {
            if (HoldingSoulBomb)
            {
                var bomb = soulBombs[heldBombSlot];
                // Held position is independent of eye coordinates.
                bomb.start = SoulBombPosition(heldBombSlot, t, Vector3.zero);
                bomb.at = t;
                bomb.duration = .18f;
                bomb.phase = SoulBombPhase.Orbit;
            }
            ClearBombAim();
        }

        void ClearBombAim()
        {
            heldBombSlot = -1;
            bombAimed = bombRoomAim = false;
        }

        void ResetSoulBombs(float t)
        {
            ClearBombAim();
            foreach (var bomb in soulBombs)
            {
                // Keep the last kill's burst visible through the draft. Only
                // discard unfinished flights so they cannot hit the next wave.
                if (bomb.phase == SoulBombPhase.Recharging && t < bomb.impactAt + SoulBombRecharge) continue;
                bomb.phase = SoulBombPhase.Orbit;
                bomb.at = t; bomb.duration = 0; bomb.impactAt = -100;
            }
        }

        void AdvanceSoulBombs(float t, Vector2 size)
        {
            foreach (var bomb in soulBombs)
            {
                if (bomb.phase == SoulBombPhase.Flying && t >= bomb.at + bomb.duration)
                {
                    // Commit the impact before damage. A repeated host tick or a
                    // rejoining headset cannot detonate this projectile twice.
                    bomb.impactAt = bomb.at + bomb.duration;
                    bomb.phase = SoulBombPhase.Recharging;
                    DetonateSoulBomb(bomb, t, size);
                    if (Over) return;
                }
                if (bomb.phase == SoulBombPhase.Recharging && t >= bomb.impactAt + SoulBombRecharge)
                {
                    bomb.phase = SoulBombPhase.Orbit;
                    bomb.at = t; bomb.duration = 0;
                }
            }
        }

        void DetonateSoulBomb(SoulBombState bomb, float t, Vector2 size)
        {
            float radius = SoulBurstRadius(size);
            int damage = Damage(SpellKind.Echo) + 1;
            if (phase == RoguePhase.Boss)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector3 centre = boss.RoyalAimCenter(size, bomb.impactAt, i == 0);
                    float hurtRadius = HuntRound.RoyalScale(size) * (i == 0 ? .32f : .36f);
                    bool exposed = bomb.roomFlight ? centre.z - hurtRadius < 0 : centre.z + hurtRadius > 0;
                    if (!exposed || !Touches(bomb.end, centre, radius + hurtRadius, size)) continue;
                    DamageBoss(damage, t, size, true);
                    break;
                }
                return;
            }
            var side = bomb.roomFlight ? RogueEnemyState.Escaped : RogueEnemyState.Inside;
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                if (enemy.state == side && Touches(bomb.end, enemy.Position(bomb.impactAt), radius + enemy.radius, size))
                    Hit(i, enemy.seed, damage, false, t);
            }
        }
    }
}
