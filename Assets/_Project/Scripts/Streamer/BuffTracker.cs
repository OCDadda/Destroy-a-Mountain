using System;
using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    public enum BuffKind
    {
        /// <summary>Multiplies the player's tool damage (boost &gt; 1, sabotage &lt; 1).</summary>
        ToolDamage = 0,
        /// <summary>Multiplies automation damage (0 = miners frozen).</summary>
        Automation = 1,
    }

    /// <summary>
    /// Temporary multipliers granted by viewer actions. Bounded: at most <see cref="MaxActive"/> buffs, each at most
    /// <see cref="MaxSeconds"/> long, and the combined multiplier of a kind is clamped to [<see cref="MinMultiplier"/>,
    /// <see cref="MaxMultiplier"/>] so no amount of gifts can break the game.
    /// </summary>
    public sealed class BuffTracker
    {
        public const int MaxActive = 32;
        public const double MaxSeconds = 600;
        public const double MinMultiplier = 0.0;
        public const double MaxMultiplier = 10.0;

        private struct Buff
        {
            public BuffKind Kind;
            public double Multiplier;
            public double EndsAt;
        }

        private readonly List<Buff> _buffs = new List<Buff>();

        public int ActiveCount => _buffs.Count;

        /// <summary>Adds a buff. A buff with the same kind and multiplier is extended instead of stacked.</summary>
        public bool Add(BuffKind kind, double multiplier, double seconds, double now)
        {
            if (double.IsNaN(multiplier) || double.IsNaN(seconds) || seconds <= 0 || multiplier < 0) return false;
            seconds = Math.Min(seconds, MaxSeconds);
            Expire(now);
            for (int i = 0; i < _buffs.Count; i++)
            {
                var b = _buffs[i];
                if (b.Kind != kind || b.Multiplier != multiplier) continue;
                b.EndsAt = Math.Min(now + MaxSeconds, Math.Max(b.EndsAt, now) + seconds);
                _buffs[i] = b;
                return true;
            }
            if (_buffs.Count >= MaxActive) return false;
            _buffs.Add(new Buff { Kind = kind, Multiplier = multiplier, EndsAt = now + seconds });
            return true;
        }

        public double Multiplier(BuffKind kind, double now)
        {
            Expire(now);
            double m = 1;
            foreach (var b in _buffs) if (b.Kind == kind) m *= b.Multiplier;
            return Math.Max(MinMultiplier, Math.Min(MaxMultiplier, m));
        }

        /// <summary>Seconds until the last buff of the kind ends (0 when none).</summary>
        public double Remaining(BuffKind kind, double now)
        {
            double r = 0;
            foreach (var b in _buffs) if (b.Kind == kind) r = Math.Max(r, b.EndsAt - now);
            return Math.Max(0, r);
        }

        public void Clear() => _buffs.Clear();

        private void Expire(double now) => _buffs.RemoveAll(b => b.EndsAt <= now);
    }
}
