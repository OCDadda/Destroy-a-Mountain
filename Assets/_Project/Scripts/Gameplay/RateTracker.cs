using System;

namespace DestroyAMountain.Gameplay
{
    /// <summary>
    /// Rolling-window rate meter (units per second) using fixed one-second buckets - O(1) memory,
    /// no allocations, safe for 24h streams. Used for "Mining speed" and the completion ETA.
    /// </summary>
    public sealed class RateTracker
    {
        private readonly long[] _buckets;
        private double _bucketStart;
        private int _head;
        private double _now;
        private bool _started;

        public RateTracker(int windowSeconds = 10)
        {
            if (windowSeconds < 1) throw new ArgumentOutOfRangeException(nameof(windowSeconds));
            _buckets = new long[windowSeconds];
        }

        public int WindowSeconds => _buckets.Length;

        public void Advance(double now)
        {
            if (!_started)
            {
                _started = true;
                _bucketStart = now;
                _now = now;
                return;
            }
            if (now < _now) return; // clocks never go backwards for us
            _now = now;
            if (now - _bucketStart >= _buckets.Length + 1)
            {
                // Long pause (e.g. game minimized): the whole window is stale.
                Array.Clear(_buckets, 0, _buckets.Length);
                _head = 0;
                _bucketStart = now;
                return;
            }
            while (now - _bucketStart >= 1.0)
            {
                _bucketStart += 1.0;
                _head = (_head + 1) % _buckets.Length;
                _buckets[_head] = 0;
            }
        }

        public void Add(long units, double now)
        {
            Advance(now);
            if (units > 0) _buckets[_head] += units;
        }

        /// <summary>Average units/second over the window (completed buckets plus the current partial one).</summary>
        public double Rate
        {
            get
            {
                if (!_started) return 0;
                long sum = 0;
                foreach (var b in _buckets) sum += b;
                double partial = Math.Max(0.0, Math.Min(1.0, _now - _bucketStart));
                double span = (_buckets.Length - 1) + partial;
                return span <= 0.0001 ? 0 : sum / span;
            }
        }

        /// <summary>Estimated seconds to remove <paramref name="remaining"/> units at the current net rate; +inf when not progressing.</summary>
        public static double EstimateSeconds(long remaining, double netRate)
        {
            if (remaining <= 0) return 0;
            if (netRate <= 0.000001) return double.PositiveInfinity;
            return remaining / netRate;
        }

        public void Reset()
        {
            Array.Clear(_buckets, 0, _buckets.Length);
            _started = false;
            _head = 0;
        }
    }
}
