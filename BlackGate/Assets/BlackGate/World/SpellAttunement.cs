using UnityEngine;

namespace BlackGate
{
    sealed partial class SpellRibbons
    {
        // The card, palm and glass are in the same calibrated space in both renderers.
        // Reconstruct the brief handoff from the pick time, also after a late snapshot.
        void DrawAttunement(GateWire w)
        {
            var run = w.rogue;
            float age = w.cueTime - run.phaseAt;
            if (run.phase != RoguePhase.Wave || age < 0 || age >= .85f || !w.palmValid ||
                run.choices == null || (uint)run.pickedSlot >= (uint)run.choices.Length) return;
            int id = run.choices[run.pickedSlot];
            if ((uint)id >= (uint)RogueRun.CardCount) return;
            var kind = RogueRun.CardSpell(id);
            if (kind == SpellKind.Bolt) return;

            Color ink = Ink(kind);
            var card = RogueDraft.Center(run.pickedSlot, w.size);
            var palm = w.palm + w.palmForward.normalized * .012f;
            if (age < .47f)
            {
                float f = Mathf.SmoothStep(0, 1, age / .47f);
                var p = Vector3.Lerp(card, palm, f) + Vector3.up * (.045f * Mathf.Sin(f * Mathf.PI));
                float radius = Mathf.Lerp(.031f, .012f, f);
                Seal(p, w.eye - p, radius, f * 3f, ink, .92f, 5);
                Glow(p, radius * .54f, Alpha(ink, .86f));
                return;
            }

            // The glass answers at the same horizontal point as the chosen card.
            var gate = new Vector3(card.x * .70f, card.y, 0);
            float u = Mathf.Clamp01((age - .47f) / .23f);
            var end = gate + Vector3.forward * .034f;
            var spark = Vector3.Lerp(palm, end, u);
            if (u < 1)
            {
                Line(Vector3.Lerp(palm, end, Mathf.Max(0, u - .22f)), spark, .0023f, ink);
                Glow(spark, .008f, Pearl);
            }
            if (u < .9f) return;
            float open = Mathf.InverseLerp(.68f, .85f, age);
            Seal(gate + Vector3.forward * .003f, Vector3.back, .014f + .033f * open,
                open * .5f, ink, 1 - open, 5);
        }
    }
}
