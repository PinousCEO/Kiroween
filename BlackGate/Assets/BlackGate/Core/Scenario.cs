using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BlackGate
{
    /// <summary>
    /// Everything about the story that is still undecided lives here, loaded from Resources/Scenario.json: who the
    /// operator is, what the nodes are called, every line of dialogue and both endings. The game code only raises
    /// named events ("cell.verified", "entity.room", ...); which lines answer them is data.
    /// </summary>
    [Serializable]
    public class Scenario
    {
        public string title = "BLACK GATE";
        [JsonProperty("operator")] public string operatorName = "RELAY";
        public string unknown = "UNKNOWN", system = "SYSTEM", player = "YOU";
        public int defaultMode;
        public int[] cipherKey = { 1, 2, 3 };
        public Dictionary<string, string> strings = new Dictionary<string, string>();
        public List<NodeDef> nodes = new List<NodeDef>();
        public List<CellDef> cells = new List<CellDef>();
        public List<LineDef> lines = new List<LineDef>();
        public List<EndingDef> endings = new List<EndingDef>();

        public int[] lockOrder;
        public InterviewPrompt[] interview;

        public static Scenario Load(bool lockTrial = false)
        {
            var text = Resources.Load<TextAsset>("Scenario");
            if (!text) throw new InvalidOperationException("Resources/Scenario.json is missing");
            if (!lockTrial) return JsonConvert.DeserializeObject<Scenario>(text.text);
            var data = JObject.Parse(text.text);
            var overlay = JObject.Parse(Resources.Load<TextAsset>("LockTrial").text);
            data.Merge(overlay, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace });
            var scenario = data.ToObject<Scenario>();
            if (scenario.interview == null || scenario.interview.Length == 0)
                throw new InvalidOperationException("LockTrial.interview needs at least one prompt.");
            for (int i = 0; i < scenario.interview.Length; i++)
            {
                var prompt = scenario.interview[i];
                if (prompt == null || !scenario.strings.ContainsKey(prompt.text)
                    || !prompt.Valid(i + 1 < scenario.interview.Length))
                    throw new InvalidOperationException("Invalid interview prompt at index " + i);
            }
            return scenario;
        }

        /// <summary>Player-facing text by key, with optional {0} arguments. Unknown keys show themselves.</summary>
        public string T(string key, params object[] args)
        {
            if (!strings.TryGetValue(key, out var s)) s = key;
            return args.Length == 0 ? s : string.Format(s, args);
        }

        public string Sender(string from)
        {
            switch (from) { case "operator": return operatorName; case "unknown": return unknown; case "player": return player; default: return system; }
        }

        public EndingDef Ending(int mode)
        {
            foreach (var e in endings) if (e.mode == mode) return e;
            return endings.Count > 0 ? endings[0] : new EndingDef { title = "", body = "" };
        }
    }

    [Serializable]
    public class InterviewPrompt
    {
        public string text, voice, yes, no;
        public bool Valid(bool hasNext)
        {
            bool Route(string value) => value == "cross" || value == "collapse" || (hasNext && value == "next");
            return Route(yes) && Route(no);
        }
    }

    [Serializable]
    public class NodeDef
    {
        public string id, kind = "locked", label, reveal, code, @lock;
        public int cell = -1;
        public float x, y;
        public List<string> links = new List<string>();
    }

    [Serializable]
    public class CellDef
    {
        public string code, name, ward, question, brief;
        public string[] glyphs = new string[0];
    }

    [Serializable]
    public class LineDef
    {
        public string id, on, from = "operator", text;
        public int cell = -1, mode = -1;
        public float delay = 0.6f, typing = -1;
        public bool cut;
        public List<ReplyDef> replies;
    }

    [Serializable]
    public class ReplyDef { public string text, say; }

    [Serializable]
    public class EndingDef { public int mode; public string title, body; }
}
