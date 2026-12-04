using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LivingPartner.Shared
{
    public static class Proto
    {
        public const int Version = 1;
        public const int DefaultPort = 47610;
        public const int BeaconPort = 47611;
        public const string BeaconMagic = "LIVING-AI-PARTNER/1";

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            Formatting = Formatting.None,
        };
        static readonly JsonSerializer Serializer = JsonSerializer.Create(Settings);

        public static string Pack(string type, object body, string id = null, long seq = 0, double t = 0)
        {
            var env = new Envelope { v = Version, type = type, id = id ?? Guid.NewGuid().ToString("N"), seq = seq, t = t, body = body == null ? null : JToken.FromObject(body, Serializer) };
            return JsonConvert.SerializeObject(env, Settings);
        }

        public static Envelope Parse(string json)
        {
            try { return JsonConvert.DeserializeObject<Envelope>(json, Settings); }
            catch { return null; }
        }

        public static string ToJson(object o, bool indented = false) => JsonConvert.SerializeObject(o, indented ? Formatting.Indented : Formatting.None, Settings);
        public static T FromJson<T>(string json) { try { return JsonConvert.DeserializeObject<T>(json, Settings); } catch { return default; } }
    }

    public sealed class Envelope
    {
        public int v;
        public string type;
        public string id;      // unique message id (used for de-duplication)
        public long seq;       // per-sender sequence
        public double t;       // host time (s) when sent by the host, sender-estimated host time otherwise
        public JToken body;
        public T Body<T>() where T : class { try { return body?.ToObject<T>(); } catch { return null; } }
    }

}
