using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// JSON for the streamer configuration (import/export, presets) and the local API. Type names are never read
    /// from the input (<see cref="TypeNameHandling.None"/>), depth and size are limited, and everything that comes
    /// in is sanitised before use.
    /// </summary>
    public static class StreamerJson
    {
        public const int MaxConfigChars = 1_000_000;
        public const int MaxRequestChars = 64 * 1024;
        public const int MaxEventsPerRequest = 100;

        private static JsonSerializerSettings Settings() => new JsonSerializerSettings
        {
            TypeNameHandling = TypeNameHandling.None,
            MaxDepth = 16,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            NullValueHandling = NullValueHandling.Include,
            Formatting = Formatting.Indented,
            Converters = { new StringEnumConverter() },
        };

        public static string SerializeConfig(StreamerConfig config) => JsonConvert.SerializeObject(config, Settings());

        /// <summary>Parses and sanitises a configuration. Returns null (and an error) when it cannot be used at all.</summary>
        public static StreamerConfig DeserializeConfig(string json, ActionRegistry registry, out List<string> problems)
        {
            problems = new List<string>();
            if (string.IsNullOrWhiteSpace(json))
            {
                problems.Add("empty");
                return null;
            }
            if (json.Length > MaxConfigChars)
            {
                problems.Add("file too large");
                return null;
            }
            StreamerConfig c;
            try
            {
                c = JsonConvert.DeserializeObject<StreamerConfig>(json, Settings());
            }
            catch (Exception e)
            {
                problems.Add("invalid JSON: " + e.Message);
                return null;
            }
            if (c == null)
            {
                problems.Add("empty");
                return null;
            }
            problems.AddRange(StreamerConfigValidator.Sanitize(c, registry));
            return c;
        }

        // ------------------------------------------------------------------ API

        /// <summary>
        /// Parses the body of <c>POST /api/v1/events</c>: one event object or an array of up to
        /// <see cref="MaxEventsPerRequest"/>. Fields: id, platform, type (gift/comment/like/follow/subscribe/share/raid),
        /// userId, user, gift, count, value, text. Invalid entries are skipped and counted.
        /// </summary>
        public static bool TryParseEvents(string body, List<StreamerEvent> into, out int invalid, out string error)
        {
            invalid = 0;
            error = null;
            if (string.IsNullOrWhiteSpace(body))
            {
                error = "empty body";
                return false;
            }
            if (body.Length > MaxRequestChars)
            {
                error = "body too large";
                return false;
            }
            JToken root;
            try
            {
                using (var reader = new JsonTextReader(new System.IO.StringReader(body)) { MaxDepth = 8, DateParseHandling = DateParseHandling.None })
                    root = JToken.ReadFrom(reader);
            }
            catch (Exception)
            {
                error = "invalid JSON";
                return false;
            }
            if (root is JObject single)
            {
                if (TryReadEvent(single, out var e)) into.Add(e);
                else invalid++;
                return true;
            }
            if (root is JArray array)
            {
                if (array.Count > MaxEventsPerRequest)
                {
                    error = "too many events (max " + MaxEventsPerRequest + ")";
                    return false;
                }
                foreach (var item in array)
                {
                    if (item is JObject o && TryReadEvent(o, out var e)) into.Add(e);
                    else invalid++;
                }
                return true;
            }
            error = "expected an object or an array";
            return false;
        }

        public static bool TryReadEvent(JObject o, out StreamerEvent e)
        {
            e = null;
            if (!TryParseType(Str(o, "type"), out var type)) return false;
            e = new StreamerEvent
            {
                EventId = Str(o, "id") ?? Str(o, "eventId"),
                Platform = Str(o, "platform"),
                Type = type,
                UserId = Str(o, "userId"),
                UserName = Str(o, "user") ?? Str(o, "userName"),
                GiftName = Str(o, "gift") ?? Str(o, "giftName"),
                Count = (int)Math.Max(1, Math.Min(StreamerEvent.MaxCount, Num(o, "count", 1))),
                Value = Num(o, "value", 0),
                Text = Str(o, "text") ?? Str(o, "comment"),
            };
            return e.Sanitize(out _);
        }

        public static bool TryParseType(string s, out StreamerEventType type)
        {
            type = StreamerEventType.Gift;
            if (string.IsNullOrEmpty(s)) return false;
            switch (s.Trim().ToLowerInvariant())
            {
                case "gift": type = StreamerEventType.Gift; return true;
                case "comment":
                case "chat":
                case "command": type = StreamerEventType.Comment; return true;
                case "like":
                case "likes": type = StreamerEventType.Like; return true;
                case "follow": type = StreamerEventType.Follow; return true;
                case "subscribe":
                case "sub":
                case "member": type = StreamerEventType.Subscribe; return true;
                case "share": type = StreamerEventType.Share; return true;
                case "raid": type = StreamerEventType.Raid; return true;
                default: return false;
            }
        }

        private static string Str(JObject o, string key)
        {
            var t = o[key];
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.String || t.Type == JTokenType.Integer || t.Type == JTokenType.Float) return t.ToString();
            return null;
        }

        private static double Num(JObject o, string key, double fallback)
        {
            var t = o[key];
            if (t == null) return fallback;
            if (t.Type == JTokenType.Integer || t.Type == JTokenType.Float)
            {
                double d = t.Value<double>();
                return double.IsNaN(d) || double.IsInfinity(d) ? fallback : d;
            }
            if (t.Type == JTokenType.String && double.TryParse((string)t, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double v) && !double.IsNaN(v) && !double.IsInfinity(v))
                return v;
            return fallback;
        }

        // ------------------------------------------------------------------ tokens

        /// <summary>New random API token (URL-safe, 32 chars) from a cryptographic generator.</summary>
        public static string NewToken()
        {
            var bytes = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        }

        /// <summary>Compares secrets in time independent of where they differ.</summary>
        public static bool TokenEquals(string expected, string given)
        {
            if (string.IsNullOrEmpty(expected) || given == null) return false;
            int diff = expected.Length ^ given.Length;
            for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ (i < given.Length ? given[i] : 0);
            return diff == 0;
        }

        // ------------------------------------------------------------------ overlay state

        public sealed class OverlayState
        {
            public long Remaining;
            public long Initial;
            public double Percent;
            public long DestroyedByViewers;
            public long AddedByViewers;
            public bool Paused;
            public string Mountain;
            public List<string> Recent = new List<string>();
            public List<OverlayViewer> Top = new List<OverlayViewer>();
        }

        public sealed class OverlayViewer
        {
            public string Name;
            public long Destroyed;
        }

        public static string SerializeState(OverlayState s) => JsonConvert.SerializeObject(s, Formatting.None);
    }
}
