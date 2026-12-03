using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// Drops events whose id was already seen within a time window (adapters retry on timeouts). Bounded memory:
    /// at most <see cref="MaxEntries"/> ids are remembered; the oldest are forgotten first. Thread-safe.
    /// Events without an id are never considered duplicates.
    /// </summary>
    public sealed class EventDeduplicator
    {
        private readonly Dictionary<string, double> _seen = new Dictionary<string, double>();
        private readonly Queue<(string id, double time)> _order = new Queue<(string, double)>();
        private readonly object _lock = new object();

        public double WindowSeconds { get; }
        public int MaxEntries { get; }
        public long DuplicatesDropped { get; private set; }

        public EventDeduplicator(double windowSeconds = 600, int maxEntries = 50_000)
        {
            WindowSeconds = windowSeconds;
            MaxEntries = maxEntries;
        }

        public int Count
        {
            get { lock (_lock) return _seen.Count; }
        }

        /// <summary>Registers the id and returns true when it was already seen (the event must be dropped).</summary>
        public bool IsDuplicate(string eventId, double now)
        {
            if (string.IsNullOrEmpty(eventId)) return false;
            lock (_lock)
            {
                Expire(now);
                if (_seen.ContainsKey(eventId))
                {
                    DuplicatesDropped++;
                    return true;
                }
                _seen[eventId] = now;
                _order.Enqueue((eventId, now));
                while (_seen.Count > MaxEntries && _order.Count > 0) Forget(_order.Dequeue());
                return false;
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _seen.Clear();
                _order.Clear();
            }
        }

        private void Expire(double now)
        {
            while (_order.Count > 0 && now - _order.Peek().time > WindowSeconds) Forget(_order.Dequeue());
        }

        private void Forget((string id, double time) e)
        {
            // Only remove when the stored time matches (the id may have been re-registered later).
            if (_seen.TryGetValue(e.id, out double t) && t == e.time) _seen.Remove(e.id);
        }
    }
}
