using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static bool GrabBomb(RogueRun run, HeadSample head, float time)
        {
            for (int i = 0; i < RogueRun.SoulBombCount; i++)
            {
                if (run.soulBombs[i].phase != SoulBombPhase.Orbit) continue;
                Vector3 orb = run.SoulBombPosition(i, time, head.eye);
                Vector3 palm = orb - Vector3.forward * .05f;
                if (run.TryGrabSoulBomb(palm, Vector3.forward, time, head)) return true;
            }
            return false;
        }

        // The seeded full-run pilot uses the same two distinct input edges as a player.
        static void ExerciseEquippedSpell(RogueRun run, HeadSample head, Vector3 target, float time)
        {
            if (run.spell != SpellKind.Echo)
            {
                run.Cast(head.eye, (target - head.eye).normalized, time, head);
                return;
            }
            if (!run.HoldingSoulBomb)
            {
                GrabBomb(run, head, time);
                return;
            }
            Vector3 palm = head.eye + new Vector3(.015f, -.055f, .08f);
            run.ReleaseSoulBomb(palm, (target - palm).normalized, time, head);
        }

        static void PositionSoulTargets(RogueRun run, Vector3 centre, float radius, RogueEnemyState state)
        {
            ArrangeTargets(run);
            // Two near bodies, one beyond the blast, one on the other side of the pane.
            Vector3[] points = {
                centre, centre + Vector3.up * (radius * .55f),
                centre + Vector3.left * (radius + .12f),
                new Vector3(centre.x - Mathf.Min(.085f, radius * .5f), centre.y, -Mathf.Sign(centre.z) * .018f)
            };
            for (int i = 0; i < points.Length; i++)
            {
                var enemy = run.enemies[i];
                enemy.state = i < 3 ? state : state == RogueEnemyState.Inside ? RogueEnemyState.Escaped : RogueEnemyState.Inside;
                enemy.start = enemy.end = points[i];
                enemy.at = 0; enemy.duration = 60; enemy.hp = enemy.maxHp = 12;
            }
        }

        static void VerifySoulBombs()
        {
            var head = HeadSample.Simulated();
            var run = StartWith(RogueAugment.Echo);
            ArrangeTargets(run); // All enemies remain in the archive while resources appear in the room.
            Require(run.SoulBombsActive && run.soulBombs.Length == 3, "the draft grants three independent MR soul bombs");
            float before = run.mana;
            Require(!run.Cast(head.eye, Vector3.forward, 1, head) && run.mana == before,
                "a palm thrust cannot replace the separate grab and release");
            for (int i = 0; i < RogueRun.SoulBombCount; i++)
            {
                Vector3 orb = run.SoulBombPosition(i, 1, head.eye);
                Require(run.soulBombs[i].phase == SoulBombPhase.Orbit && orb.z < 0 &&
                    Vector3.Distance(orb, run.SoulBombPosition(i, 1.5f, head.eye)) > .01f,
                    "a ready bomb moves in the room before any opponent escapes");
                Require(Vector3.Distance(orb, run.SoulBombPosition((i + 1) % 3, 1, head.eye)) > .05f,
                    "orbiting supplies occupy distinct positions");
                Vector3 lean = Vector3.right * .085f;
                Require(Vector3.Distance(orb + lean, run.SoulBombPosition(i, 1, head.eye + lean)) < .001f,
                    "the MR orbit follows the player's measured position");
            }
            Require(GrabBomb(run, head, 1) && run.HoldingSoulBomb && run.mana == before,
                "grabbing a supply does not require an escaped enemy or spend mana");
            int slot = run.heldBombSlot;
            Require(!GrabBomb(run, head, 1.01f) && run.heldBombSlot == slot, "one hand cannot claim two orbiting supplies");

            Vector3 palm = new Vector3(.06f, 0, -.40f);
            Vector3 centre = new Vector3(.105f, .018f, .075f);
            PositionSoulTargets(run, centre, RogueRun.SoulBurstRadius(head.size), RogueEnemyState.Inside);
            Require(Vector3.Distance(run.enemies[3].start, centre) < RogueRun.SoulBurstRadius(head.size),
                "fixture places a room enemy in geometric range on the opposite side of the glass");
            Vector3 aim = (centre - palm).normalized;
            const float launch = 1.6f;
            for (int frame = 0; frame < 30; frame++)
                run.MoveHeldSoulBomb(palm, aim, 1f + .02f * (frame + 1), head);
            Vector3 handOrb = run.SoulBombPosition(slot, launch, head.eye);
            Require(run.bombAimed && !run.bombRoomAim && Mathf.Abs(run.bombSeam.x) > .025f &&
                Vector3.Distance(handOrb, palm) < .15f && handOrb.z < 0, "held bomb follows the hand and previews a point on the monitor");
            var heldWire = JsonUtility.FromJson<RogueRun>(JsonUtility.ToJson(run));
            Require(heldWire.HoldingSoulBomb && heldWire.heldBombSlot == slot &&
                Vector3.Distance(heldWire.SoulBombPosition(slot, launch, head.eye), handOrb) < .001f,
                "a headset joining mid-grip sees the same bomb at the same hand");
            Require(run.ReleaseSoulBomb(palm, aim, launch, head) && !run.HoldingSoulBomb &&
                run.mana == before - RogueRun.Cost(SpellKind.Echo), "only a committed throw spends mana");
            var flight = run.soulBombs[slot];
            int shot = flight.shotId;
            Require(flight.phase == SoulBombPhase.Flying && !flight.roomFlight && shot > 0 &&
                !run.ReleaseSoulBomb(palm, aim, launch, head) && flight.shotId == shot, "duplicate release cannot launch twice");
            float half = flight.at + flight.duration * .5f, impact = flight.at + flight.duration;
            Vector3 seam = run.SoulBombPosition(slot, half, head.eye);
            Require(Mathf.Abs(seam.z) < .002f && Mathf.Abs(seam.x) > .025f && Mathf.Abs(seam.x) < head.size.x * .5f &&
                Mathf.Abs(seam.y) < head.size.y * .5f && run.SoulBombPosition(slot, half - .01f, head.eye).z < 0 &&
                run.SoulBombPosition(slot, half + .01f, head.eye).z > 0, "the actual bomb crosses the chosen aperture");
            var shallowTarget=seam + Vector3.forward*.009f;
            for (int step=1; step<=40; step++)
            {
                float u=step/40f;
                float z=RogueRun.SoulBombFlightPosition(flight.start,seam,shallowTarget,u,false).z;
                Require(u<.5f ? z<0 : u>.5f ? z>0 : Mathf.Abs(z)<.0001f,
                    "a target just inside the monitor must not pull the bomb back through the glass");
            }
            var airWire = JsonUtility.FromJson<RogueRun>(JsonUtility.ToJson(run));
            Require(airWire.soulBombs[slot].shotId == shot && Vector3.Distance(airWire.SoulBombPosition(slot, half, head.eye), seam) < .001f,
                "a headset joining mid-flight reconstructs the exact crossing");
            run.Step(impact - .01f, 0, head);
            Require(run.enemies[0].hp == 12 && run.enemies[1].hp == 12 && flight.phase == SoulBombPhase.Flying,
                "the blast cannot deal damage before arrival");
            run.Step(impact + .01f, 0, head);
            int hp = run.enemies[0].hp;
            Require(hp < 12 && run.enemies[1].hp < 12 && run.enemies[2].hp == 12 && run.enemies[3].hp == 12 &&
                flight.phase == SoulBombPhase.Recharging && flight.impactAt >= impact - .01f,
                "circular archive explosion hits nearby enemies only and consumes one orb");
            run.Step(impact + .01f, 0, head);
            Require(run.enemies[0].hp == hp && run.mana == before - RogueRun.Cost(SpellKind.Echo), "a repeated impact tick is inert");
            run.Step(impact + RogueRun.SoulBombRecharge + .10f, 0, head);
            Require(flight.phase == SoulBombPhase.Orbit, "a spent supply returns after its recharge interval");
            float second = impact + RogueRun.SoulBombRecharge + .20f;
            Vector3 former = run.SoulBombPosition(slot, second, head);
            Require(run.TryGrabSoulBomb(former, Vector3.forward, second, head) && run.heldBombSlot == slot &&
                run.ReleaseSoulBomb(palm, aim, second + .1f, head) && flight.shotId > shot,
                "reusing the same orb produces a new shot identity for the headset");

            VerifySoulBombCancellation();
            VerifyRoomBomb();
            VerifyBossBomb();
        }

        static void VerifySoulBombCancellation()
        {
            var head = HeadSample.Simulated();
            head.size = new Vector2(.30f, .18f);
            var run = StartWith(RogueAugment.Echo);
            ArrangeTargets(run);
            Vector3 hand = new Vector3(0, 0, -.36f);
            Vector3 miss = (new Vector3(.23f, .01f, 0) - hand).normalized;
            float before = run.mana;
            Require(GrabBomb(run, head, 1), "setup off-bezel abort");
            int slot = run.heldBombSlot;
            Require(!run.ReleaseSoulBomb(hand, miss, 1.4f, head) && !run.HoldingSoulBomb &&
                run.soulBombs[slot].phase == SoulBombPhase.Orbit && run.mana == before,
                "missing both the calibrated monitor and room enemies returns the supply without charge");
            Require(GrabBomb(run, head, 2), "setup interrupted pinch");
            slot = run.heldBombSlot;
            head.tracked = false;
            run.MoveHeldSoulBomb(hand, Vector3.forward, 2.1f, head);
            head.tracked = true;
            run.DropSoulBomb(2.1f);
            Require(!run.ReleaseSoulBomb(hand, Vector3.forward, 2.2f, head) && !run.HoldingSoulBomb &&
                run.soulBombs[slot].phase == SoulBombPhase.Orbit && run.mana == before,
                "a stale open-hand packet cannot throw a supply after tracking loss");
            Require(GrabBomb(run, head, 3), "setup dry throw");
            run.mana = 0;
            Require(!run.ReleaseSoulBomb(hand, Vector3.forward, 3.1f, head) && run.mana == 0,
                "insufficient mana cannot launch a damaging projectile");

            var switching = StartWith(RogueAugment.Fan);
            switching.phase = RoguePhase.Draft;
            switching.choices[0] = (int)RogueAugment.Echo;
            Require(switching.Choose(0, 1) && GrabBomb(switching, head, 1.5f), "setup switch during a grip");
            slot = switching.heldBombSlot;
            Require(switching.CycleSpell() && !switching.HoldingSoulBomb &&
                switching.soulBombs[slot].phase == SoulBombPhase.Orbit && !switching.SoulBombsActive,
                "cycling to the learned fan releases the supply and hides the orbit");
        }

        static void VerifyRoomBomb()
        {
            var head = HeadSample.Simulated();
            var run = StartWith(RogueAugment.Echo);
            Vector3 palm = new Vector3(.06f, 0, -.32f);
            Vector3 centre = new Vector3(.24f, .02f, -.38f);
            PositionSoulTargets(run, centre, RogueRun.SoulBurstRadius(head.size), RogueEnemyState.Escaped);
            Require(GrabBomb(run, head, 1), "setup room-side throw");
            int slot = run.heldBombSlot;
            Require(run.ReleaseSoulBomb(palm, (centre - palm).normalized, 1.5f, head), "a player can attack a surviving room enemy");
            var flight = run.soulBombs[slot];
            Require(flight.roomFlight && flight.end.z < 0 &&
                run.SoulBombPosition(slot, flight.at + flight.duration * .5f, head.eye).z < 0,
                "an intentional room throw stays in MR");
            run.Step(flight.at + flight.duration + .01f, 0, head);
            Require(run.enemies[0].hp < 12 && run.enemies[1].hp < 12 && run.enemies[2].hp == 12 &&
                run.enemies[3].hp == 12 && run.enemies[0].state == RogueEnemyState.Escaped,
                "room-side explosion hits escaped enemies without picking them up or damaging the archive");
        }

        static void VerifyBossBomb()
        {
            var head = HeadSample.Simulated();
            var run = StartWith(RogueAugment.Echo);
            run.phase = RoguePhase.Boss;
            run.boss.target = head.eye;
            run.boss.Change(HuntPhase.Recover, 1);
            int before = run.boss.bossHp;
            const float fire = 2.1f;
            Vector3 palm = head.eye + new Vector3(0, -.04f, .09f);
            Vector3 skull = run.boss.RoyalAimCenter(head.size, fire, true);
            Require(GrabBomb(run, head, 1.8f), "the boss fight supplies bombs with no normal enemies");
            int slot = run.heldBombSlot;
            Require(run.ReleaseSoulBomb(palm, (skull - palm).normalized, fire, head), "throw at exposed skull");
            var flight = run.soulBombs[slot];
            run.Step(flight.at + flight.duration + .01f, 0, head);
            Require(run.boss.bossHp < before, "the actual blast can damage the exposed skeleton");
        }
    }
}
