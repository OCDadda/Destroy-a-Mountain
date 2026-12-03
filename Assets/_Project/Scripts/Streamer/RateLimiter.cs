using System;

namespace DestroyAMountain.Streamer
{
    /// <summary>Token bucket: <see cref="PerSecond"/> sustained, bursts up to <see cref="Burst"/>. Thread-safe.</summary>
    public sealed class RateLimiter
    {
        private readonly object _lock = new object();
        private double _tokens;
        private double _last = double.NaN;

        public double PerSecond { get; }
        public double Burst { get; }

        public RateLimiter(double perSecond, double burst)
        {
            PerSecond = Math.Max(0, perSecond);
            Burst = Math.Max(1, burst);
            _tokens = Burst;
        }

        public bool TryTake(double now, double cost = 1)
        {
            lock (_lock)
            {
                if (!double.IsNaN(_last) && now > _last) _tokens = Math.Min(Burst, _tokens + (now - _last) * PerSecond);
                _last = now;
                if (_tokens < cost) return false;
                _tokens -= cost;
                return true;
            }
        }
    }
}
