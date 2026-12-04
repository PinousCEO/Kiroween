using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// The message panel's logic. Game code raises named events; every line in Scenario.json that listens for the
    /// event (and matches the cell and the scenario variant) is queued once. Nothing here knows who the operator is.
    /// </summary>
    public partial class BlackGateGame
    {
        /// <summary>Records a progress event and sends whatever dialogue answers it.</summary>
        void Raise(string name, int cell = -1)
        {
            s.Record(name, cell);
            if (RelayOffline) return;
            foreach (var line in story.lines)
            {
                if (line.on != name) continue;
                if (line.cell >= 0 && line.cell != cell) continue;
                if (line.mode >= 0 && line.mode != s.mode) continue;
                if (s.spoken.Contains(line.id)) continue;
                s.spoken.Add(line.id);
                float typing = line.typing >= 0 ? line.typing : Mathf.Clamp(line.text.Length * 0.028f, 0.7f, 2.4f);
                var d = Say(line.from, line.text, line.delay, typing);
                d.id = line.id; d.cut = line.cut; d.replies = line.replies;
            }
        }

        Dispatch Say(string from, string body, float delay, float typing)
        {
            var d = new Dispatch
            {
                from = from, sender = story.Sender(from), body = body, delay = delay, typing = typing,
                stamp = DateTime.Now.ToString("HH:mm"), instant = typing <= 0 && delay <= 0,
            };
            if (d.instant) d.shown = body.Length;
            s.history.Add(d);
            if (s.history.Count > 120) s.history.RemoveAt(0);
            s.Touch();
            return d;
        }

        /// <summary>Delays, the typing indicator and the reveal of each line. Runs while paused messages wait.</summary>
        void TickRelay(float dt)
        {
            foreach (var d in s.history)
            {
                if (d.Complete) continue;
                if (d.delay > 0) { d.delay -= dt; continue; }
                if (d.typing > 0)
                {
                    d.typing -= dt;
                    if (d.typing <= 0) { sound?.Play(d.from == "unknown" ? Sound.Clip.Static : Sound.Clip.Message, Vector3.zero, false, 0.55f); s.Touch(); }
                    continue;
                }
                float speed = d.from == "system" ? 400f : d.from == "unknown" ? 26f : 58f;
                d.shown = Mathf.Min(d.body.Length, d.shown + dt * speed);
            }
        }

        /// <summary>A reply button under one of the operator's lines.</summary>
        public void Reply(Dispatch to, int index)
        {
            if (RelayOffline) return;
            if (to == null || to.replies == null || to.chosen >= 0 || index < 0 || index >= to.replies.Count) return;
            to.chosen = index;
            Say("player", to.replies[index].text, 0, 0);
            if (!string.IsNullOrEmpty(to.replies[index].say)) Say(to.from, to.replies[index].say, 0.7f, Mathf.Clamp(to.replies[index].say.Length * 0.028f, 0.7f, 2.2f));
            sound?.Play(Sound.Clip.Tick, Vector3.zero, false, 0.5f);
        }

        /// <summary>Free text typed into the relay. In the Watcher's cell it is tried as the answer.</summary>
        public void Submit(string text)
        {
            if (RelayOffline) return;
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (s.page == Page.Cell && s.active == 1 && !C.Verified && C.clues == 3) { Answer(text); return; }
            Say("player", text, 0, 0);
            string reply = story.T("relay.default");
            Say("operator", reply == "relay.default" ? "Stay on the nodes." : reply, 0.8f, 1.0f);
        }

        /// <summary>The choices offered for the Watcher's question: the two orders of the two marks.</summary>
        public List<string> AnswerChoices()
        {
            var list = new List<string>();
            if (s.page != Page.Cell || s.active != 1 || C.Verified || C.clues != 3 || CueRunning) return list;
            var g = story.cells[1].glyphs;
            // fixed but not alphabetical, so the right answer is not always the first button
            list.Add(g[1] + " " + g[0]);
            list.Add(g[0] + " " + g[1]);
            return list;
        }
    }
}
