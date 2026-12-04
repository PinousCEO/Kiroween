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
        GUIStyle caption;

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

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var frame = new Rect(0, 0, Screen.width, Screen.height);
            GUI.depth = -1000;
            GUI.color = new Color(.052f, .053f, .09f);
            GUI.DrawTexture(frame, Texture2D.whiteTexture);
            if (court)
            {
                GUI.color=Color.white;
                GUI.DrawTexture(frame,court,ScaleMode.ScaleToFit);
            }
            float h = Mathf.Clamp(Screen.height * .057f, 34f, 80f);
            GUI.color = new Color(.055f, .046f, .09f, .90f);
            GUI.DrawTexture(new Rect(0, Screen.height-h, Screen.width, h), Texture2D.whiteTexture);
            if (caption == null) caption = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            caption.fontSize = Mathf.RoundToInt(h * .38f);
            caption.normal.textColor = new Color(.99f, .90f, .72f);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, Screen.height-h, Screen.width, h), "Preparing the courtyard", caption);
        }
    }
}
