using UnityEngine;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

namespace BlackGate
{
    sealed partial class LanternCourt
    {
        static readonly int SpellPoint = Shader.PropertyToID("_CourtSpellPoint");
        static readonly int SpellInk = Shader.PropertyToID("_CourtSpellInk");

        // A single local light keeps the stone readable during overlapping casts.
        // The head, projectiles and shader surfaces are all in measured gate metres.
        internal struct SpellLight
        {
            public Vector3 position;
            public SpellKind spell;
            public float energy, radius;

            public void Consider(Vector3 location, SpellKind kind, float power, float reach)
            {
                power *= Mathf.SmoothStep(0, 1, Mathf.Clamp01(location.z / .045f));
                if (power <= energy) return;
                position = location;
                spell = kind;
                energy = power;
                radius = reach;
            }
        }

        internal static SpellLight SampleSpellLight(RogueRun run, float now, Vector2 glass)
        {
            var light = new SpellLight();
            if (run == null) return light;
            if (run.casts != null)
            {
                foreach (var cast in run.casts)
                {
                    if (cast == null || cast.id <= 0 || cast.travel <= 0) continue;
                    if (cast.spell == SpellKind.Recall || cast.spell == SpellKind.Echo ||
                        cast.spell == SpellKind.Glaive || (cast.spell == SpellKind.Aegis && !cast.wardShot)) continue;
                    float age = now - cast.at;
                    float afterArrival = age - cast.travel;
                    if (age < 0 || afterArrival >= .26f || !RogueRun.CrossesGlass(cast.from, cast.to, glass)) continue;
                    var tip = Vector3.Lerp(cast.from, cast.to, Mathf.Clamp01(age / cast.travel));
                    float power = afterArrival <= 0 ? 1 : (cast.hit ? 1.55f : 1) *
                        (1 - Mathf.SmoothStep(0, 1, afterArrival / .26f));
                    light.Consider(tip, cast.spell, power, .54f);
                }
            }
            if (run.soulBombs != null)
            {
                foreach (var bomb in run.soulBombs)
                {
                    if (bomb == null || bomb.roomFlight || bomb.shotId <= 0 || bomb.duration <= 0) continue;
                    float flight = (now - bomb.at) / bomb.duration;
                    if (bomb.phase == SoulBombPhase.Flying && flight >= 0 && flight <= 1)
                        light.Consider(RogueRun.SoulBombFlightPosition(bomb.start, bomb.seam, bomb.end, flight, false),
                            SpellKind.Echo, 1.3f, .58f);
                    float impactAge = now - bomb.impactAt;
                    if (bomb.phase == SoulBombPhase.Recharging && impactAge >= 0 && impactAge < .55f)
                        light.Consider(bomb.end, SpellKind.Echo, 2.2f * (1 - Mathf.SmoothStep(0, 1, impactAge / .55f)),
                            RogueRun.SoulBurstRadius(glass) + .38f);
                }
            }
            if (run.GlaiveInFlight(now) && run.glaive.throughGlass && now >= run.glaive.thrownAt)
            {
                float phase = (now - run.glaive.thrownAt) / RogueRun.GlaiveDuration;
                light.Consider(run.glaive.Position(phase), SpellKind.Glaive, .92f, .50f);
            }
            return light;
        }

        void UpdateSpellLight(GateWire w)
        {
            var light = SampleSpellLight(w.rogue, w.cueTime, w.size);
            var position = light.position;
            surface.SetVector(SpellPoint, new Vector4(position.x, position.y, position.z, light.energy));
            if (light.energy <= 0) return;
            var ink = SpellRibbons.Ink(light.spell).linear;
            surface.SetVector(SpellInk, new Vector4(ink.r, ink.g, ink.b, light.radius));
        }
    }
}
