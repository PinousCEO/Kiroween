using UnityEngine;

namespace BlackGate
{
    sealed partial class SpellRibbons
    {
        void DrawSoulBombs(GateWire w, bool combat)
        {
            var run = w.rogue;
            if (run.soulBombs == null) return;
            float now = w.cueTime;
            Color ink = Ink(SpellKind.Echo);
            for (int i = 0; i < run.soulBombs.Length; i++)
            {
                var bomb = run.soulBombs[i];
                if (bomb == null) continue;
                if (combat && run.SoulBombsActive &&
                    (bomb.phase == SoulBombPhase.Orbit || bomb.phase == SoulBombPhase.Held))
                {
                    var p = run.SoulBombPosition(i, now, w.eye);
                    Chorus(p,w.eye-p,.039f,now*2+i,.8f);
                    bool held = bomb.phase == SoulBombPhase.Held;
                    float forming = SoulBombs.Conjured(bomb, now);
                    var fuse = p + SoulBombs.Pose(i, now, 0) * new Vector3(.14f, 1.065f, 0) * (RogueRun.SoulBombRadius * forming);
                    Glow(fuse, (.009f + .0016f * Mathf.Sin(now * 14f + i)) * forming, Alpha(Gold, .86f));
                    if (held)
                    {
                        GripBands(run.bombPalm, p, now, ink);
                        if (run.bombAimed)
                        {
                            if (!run.bombRoomAim) BombGate(run.bombSeam, .78f, .86f, now * .40f, ink);
                            BombSight(p, run.bombSeam, run.bombTarget, run.bombRoomAim, now);
                        }
                    }
                }
                if (bomb.shotId <= 0 || bomb.duration <= 0) continue;
                float age = now - bomb.at;
                if (bomb.phase == SoulBombPhase.Flying && combat && age >= 0)
                {
                    float phase = Mathf.Clamp01(age / bomb.duration);
                    var point=RogueRun.SoulBombFlightPosition(bomb.start,bomb.seam,bomb.end,phase,bomb.roomFlight);
                    Chorus(point,w.eye-point,.032f,phase*8,.84f);
                    BombSlipstream(bomb.start, bomb.seam, bomb.end, phase, bomb.duration, bomb.roomFlight, ink);
                    if(!bomb.roomFlight)LanternBloom(w,bomb.seam,age-bomb.duration*.5f,bomb.shotId,ink);
                    if (!bomb.roomFlight && phase <= .81f)
                    {
                        float punch = Mathf.Exp(-Mathf.Pow((phase - .5f) * 11f, 2));
                        BombGate(bomb.seam, .64f + punch * .36f, 1f - Ease.InOut(.57f, .81f, phase), .3f + phase, ink);
                    }
                }
                float impactAge = now - bomb.impactAt;
                if (impactAge >= 0 && impactAge < .64f)
                    SoulBlast(bomb.end, bomb.start, bomb.roomFlight, impactAge, RogueRun.SoulBurstRadius(w.size), ink);
            }
        }

        void GripBands(Vector3 palm, Vector3 bomb, float time, Color ink)
        {
            Vector3 delta = bomb - palm;
            if (delta.sqrMagnitude < .0001f) return;
            Vector3 forward = delta.normalized;
            Basis(forward, out var right, out var up);
            for (int band = 0; band < 2; band++)
            {
                for (int i = 0; i < helixPath.Length; i++)
                {
                    float u = i / (float)(helixPath.Length - 1);
                    float a = band * Mathf.PI + time * .65f + 2.1f * u;
                    var radial = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                    float spread = Mathf.Lerp(.008f, RogueRun.SoulBombRadius, Mathf.SmoothStep(0, 1, u));
                    helixPath[i] = Vector3.Lerp(palm + forward * .011f, bomb, u) + spread * radial;
                }
                Strip(helixPath, .0024f, ink, .76f);
            }
        }

        void BombGate(Vector3 seam, float opening, float opacity, float rotation, Color ink)
        {
            float margin = Mathf.Min(screen.x * .5f - Mathf.Abs(seam.x), screen.y * .5f - Mathf.Abs(seam.y));
            float radius = Mathf.Min(.055f, margin * .93f) * opening;
            if (radius < .002f || opacity < .01f) return;
            Vector3 outer = seam + Vector3.back * .008f;
            Vector3 inner = seam + Vector3.forward * .014f;
            // Each curved brass staple passes through the calibrated plane.
            for (int lug = 0; lug < 3; lug++)
            {
                float angle = lug * Tau / 3 + rotation;
                Vector3 radial = XY(angle), tangent = XY(angle + Mathf.PI * .5f);
                Arc(outer, Vector3.right, Vector3.up, radius, angle - .85f, .85f, 10,
                    radius * .057f, Alpha(ink, opacity));
                Arc(inner, Vector3.right, Vector3.up, radius * .72f, angle, .70f, 8,
                    radius * .046f, Alpha(Gold, opacity));
                Line(outer + radial * radius, inner + radial * (radius * .72f), radius * .04f, Alpha(Pearl, opacity));
                Crystal(outer + radial * radius, outer + radial * (radius * .78f),
                    tangent * radius * .07f, Vector3.back * radius * .06f, Gold, opacity);
            }
        }

        void BombSight(Vector3 start, Vector3 seam, Vector3 landing, bool room, float time)
        {
            for (int i = 1; i <= 7; i++)
            {
                float u = i / 8f;
                if (!room && i == 4) continue;
                var a = RogueRun.SoulBombFlightPosition(start, seam, landing, u - .017f, room);
                var b = RogueRun.SoulBombFlightPosition(start, seam, landing, u + .017f, room);
                Line(a, b, .0017f, Alpha(Pearl, .48f + .29f * Mathf.Cos(u * Tau - time * 3.3f)));
            }
            var x = Vector3.right;
            var y = Vector3.up;
            if (room && (start - landing).sqrMagnitude > .0001f)
            {
                Basis((start - landing).normalized, out x, out y);
                float clearance = Mathf.Clamp01((Mathf.Abs(landing.z) - .002f) / .028f);
                x.z *= clearance; y.z *= clearance;
            }
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * .25f + i * Mathf.PI * .5f;
                Vector3 radial = x * Mathf.Cos(a) + y * Mathf.Sin(a), tangent = -x * Mathf.Sin(a) + y * Mathf.Cos(a);
                Vector3 corner = landing + radial * .028f, end = landing + radial * .021f;
                Line(end - tangent * .007f, corner, .002f, Gold);
                Line(corner, end + tangent * .007f, .002f, Gold);
            }
        }

        void BombSlipstream(Vector3 start, Vector3 seam, Vector3 end, float head, float travel, bool room, Color ink)
        {
            float tail = Mathf.Max(0, head - .17f / travel);
            if (head - tail < .002f) return;
            int bands = colourCount > 1 ? colourCount : 2;
            for (int band = 0; band < bands; band++)
            {
                Color tint = colourCount > 1 ? learnedInks[band] : (band == 0 ? ink : Pearl);
                for (int i = 0; i < corePath.Length; i++)
                {
                    float u = i / (float)(corePath.Length - 1);
                    float phase = Mathf.Lerp(tail, head, u);
                    var p = RogueRun.SoulBombFlightPosition(start, seam, end, phase, room);
                    float spread = .018f * (1f - u) * Mathf.Clamp01(Mathf.Abs(p.z) / .045f);
                    corePath[i] = p + XY(phase * 7f + band * Tau / bands) * spread;
                }
                Strip(corePath, colourCount > 1 ? .004f : (band == 0 ? .006f : .0031f), tint, .92f);
            }
        }

        void SoulBlast(Vector3 centre, Vector3 start, bool room, float age, float radius, Color ink)
        {
            float u = Mathf.Clamp01(age / .64f), fade = 1f - u;
            Chorus(centre,eye-centre,Mathf.Max(.002f,radius*u),age*7,fade);
            float front = radius * (1f - Mathf.Pow(1f - Mathf.Min(1f, age / .43f), 3));
            Vector3 x = Vector3.right, y = Vector3.up;
            if (room && (start - centre).sqrMagnitude > .0001f)
            {
                Basis((start - centre).normalized, out x, out y);
                float clearance = Mathf.Clamp01(Mathf.Abs(centre.z) * .65f / radius);
                x.z *= clearance; y.z *= clearance;
            }
            Arc(centre, x, y, front, 0, Tau, 52, .007f * fade, Alpha(ink, fade));
            Arc(centre, x, y, front * .945f, 0, Tau, 44, .0029f * fade, Alpha(Pearl, fade));
            // Side petals bloom in depth without spilling a room-only blast onto
            // the PC or producing MR fragments from an archive-only explosion.
            float depth = Mathf.Min(.31f * front, Mathf.Abs(centre.z) * .25f);
            for (int petal = 0; petal < 12; petal++)
            {
                float a = petal * Tau / 12f;
                Vector3 direction = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                float reach = front * (.76f + .17f * Mathf.Cos(petal * 2.13f));
                Vector3 end = centre + direction * reach + Vector3.forward * (depth * Mathf.Sin(2f * a));
                var petalInk = colourCount > 1 ? learnedInks[petal % colourCount] : Gold;
                Line(end - direction * .049f * fade, end, .0032f * fade, Alpha(petalInk, fade));
                if (petal % 2 == 0)
                    Arc(centre, x, y, front * (.68f + u * .16f),
                        a + u * .3f, .52f, 7, .0041f * fade, Alpha(petalInk, .86f * fade));
            }
            float glowRadius = Mathf.Min(radius * .33f, Mathf.Abs(centre.z) * .8f) * fade * fade;
            Glow(centre, glowRadius, Alpha(ink, .82f * fade));
            Glow(centre, glowRadius * .40f, Alpha(Pearl, fade));
        }
    }
}
