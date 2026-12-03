using System;
using System.Text;

namespace DestroyAMountain.Streamer
{
    /// <summary>Kinds of live-stream interactions the game understands. Anything else is rejected.</summary>
    public enum StreamerEventType
    {
        Gift = 0,
        Comment = 1,
        Like = 2,
        Follow = 3,
        Subscribe = 4,
        Share = 5,
        Raid = 6,
    }

    /// <summary>
    /// One interaction from a live platform, as delivered by an external adapter (HTTP, simulator...).
    /// Pure data: it can never carry code. <see cref="Value"/> is the platform's own virtual gift value used only to
    /// size in-game effects; the game never converts it to or from real money.
    /// </summary>
    public sealed class StreamerEvent
    {
        public const int MaxIdLength = 128;
        public const int MaxNameLength = 32;
        public const int MaxTextLength = 120;
        public const int MaxCount = 100_000;
        public const double MaxValue = 10_000_000;

        /// <summary>Platform event id, used to drop duplicates (adapters often retry). Optional.</summary>
        public string EventId;
        public string Platform;
        public StreamerEventType Type;
        /// <summary>Stable viewer id from the platform (kept in memory only, never saved).</summary>
        public string UserId;
        public string UserName;
        /// <summary>Gift name or comment command; free text is sanitised.</summary>
        public string GiftName;
        /// <summary>Repetitions (gift combo, like batch). At least 1.</summary>
        public int Count = 1;
        /// <summary>Virtual value of ONE gift in platform coins (demo sizing only).</summary>
        public double Value;
        public string Text;

        public StreamerEvent Clone() => (StreamerEvent)MemberwiseClone();

        /// <summary>Total value of the event (value × count).</summary>
        public double TotalValue => Value * Count;

        /// <summary>
        /// Normalises an event received from outside: trims and strips markup/control characters, clamps numbers.
        /// Returns false (with a reason) when the event is unusable.
        /// </summary>
        public bool Sanitize(out string error)
        {
            error = null;
            if (!Enum.IsDefined(typeof(StreamerEventType), Type))
            {
                error = "unknown event type";
                return false;
            }
            EventId = Clean(EventId, MaxIdLength);
            Platform = Clean(Platform, 24);
            UserId = Clean(UserId, MaxIdLength);
            UserName = Clean(UserName, MaxNameLength);
            GiftName = Clean(GiftName, 48);
            Text = Clean(Text, MaxTextLength);
            if (string.IsNullOrEmpty(UserName)) UserName = string.IsNullOrEmpty(UserId) ? "?" : "#" + Short(UserId);
            if (string.IsNullOrEmpty(UserId)) UserId = UserName;
            if (Count < 1) Count = 1;
            if (Count > MaxCount) Count = MaxCount;
            if (double.IsNaN(Value) || double.IsInfinity(Value) || Value < 0) Value = 0;
            if (Value > MaxValue) Value = MaxValue;
            return true;
        }

        private static string Short(string s) => s.Length <= 6 ? s : s.Substring(s.Length - 6);

        /// <summary>
        /// Removes control characters and the characters used by rich-text markup (&lt; &gt;) so a viewer name can never
        /// inject formatting into the HUD; collapses whitespace and cuts to <paramref name="max"/> characters.
        /// </summary>
        public static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var sb = new StringBuilder(Math.Min(s.Length, max));
            bool space = false;
            foreach (char c in s)
            {
                if (sb.Length >= max) break;
                if (char.IsControl(c) || char.IsWhiteSpace(c))
                {
                    space = sb.Length > 0;
                    continue;
                }
                if (c == '<' || c == '>' || c == '​' || c == '﻿') continue;
                if (char.IsSurrogate(c) && sb.Length >= max - 1) break;
                if (space)
                {
                    sb.Append(' ');
                    space = false;
                    if (sb.Length >= max) break;
                }
                sb.Append(c);
            }
            return sb.Length == 0 ? null : sb.ToString();
        }
    }
}
