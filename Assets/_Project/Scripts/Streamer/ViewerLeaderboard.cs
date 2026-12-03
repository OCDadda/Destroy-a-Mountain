using System;
using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    public sealed class ViewerStats
    {
        public string UserId;
        public string Name;
        /// <summary>Stable anonymous label ("Viewer #12") shown when names are hidden.</summary>
        public string Alias;
        public long UnitsDestroyed;
        public long UnitsAdded;
        public long Events;
        public double GiftValue;
        public double LastSeen;
    }

    public enum LeaderboardSort
    {
        Destroyed = 0,
        Added = 1,
        GiftValue = 2,
    }

    /// <summary>
    /// Session ranking of viewers. In memory only (nothing is written to disk), bounded to <see cref="MaxViewers"/>
    /// entries (least recently seen are evicted), and can show aliases instead of names.
    /// </summary>
    public sealed class ViewerLeaderboard
    {
        public const int MaxViewers = 2000;

        private readonly Dictionary<string, ViewerStats> _viewers = new Dictionary<string, ViewerStats>(StringComparer.Ordinal);
        private int _nextAlias = 1;

        public bool HideNames { get; set; }
        public int Count => _viewers.Count;

        public ViewerStats Touch(StreamerEvent e, double now)
        {
            string id = e.UserId ?? e.UserName ?? "?";
            if (!_viewers.TryGetValue(id, out var v))
            {
                if (_viewers.Count >= MaxViewers) EvictOldest();
                v = new ViewerStats { UserId = id, Alias = "#" + _nextAlias++ };
                _viewers[id] = v;
            }
            v.Name = e.UserName ?? v.Name;
            v.LastSeen = now;
            v.Events++;
            if (e.Type == StreamerEventType.Gift) v.GiftValue += e.TotalValue;
            return v;
        }

        public void Credit(ViewerStats v, ActionCategory category, long units)
        {
            if (v == null || units <= 0) return;
            if (category == ActionCategory.Sabotage) v.UnitsAdded += units;
            else v.UnitsDestroyed += units;
        }

        public string DisplayName(ViewerStats v) => v == null ? "?" : HideNames || string.IsNullOrEmpty(v.Name) ? v.Alias : v.Name;

        public string DisplayName(StreamerEvent e, ViewerStats v) => HideNames ? (v != null ? v.Alias : "?") : e.UserName ?? "?";

        public List<ViewerStats> Top(int count, LeaderboardSort sort)
        {
            var list = new List<ViewerStats>(_viewers.Values);
            Comparison<ViewerStats> cmp;
            switch (sort)
            {
                case LeaderboardSort.Added: cmp = (a, b) => b.UnitsAdded.CompareTo(a.UnitsAdded); break;
                case LeaderboardSort.GiftValue: cmp = (a, b) => b.GiftValue.CompareTo(a.GiftValue); break;
                default: cmp = (a, b) => b.UnitsDestroyed.CompareTo(a.UnitsDestroyed); break;
            }
            list.Sort(cmp);
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        public void Clear()
        {
            _viewers.Clear();
            _nextAlias = 1;
        }

        private void EvictOldest()
        {
            string oldest = null;
            double t = double.MaxValue;
            foreach (var kv in _viewers)
                if (kv.Value.LastSeen < t)
                {
                    t = kv.Value.LastSeen;
                    oldest = kv.Key;
                }
            if (oldest != null) _viewers.Remove(oldest);
        }
    }
}
