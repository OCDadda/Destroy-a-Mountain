using System;

namespace DestroyAMountain.Core
{
    /// <summary>
    /// Saturating arithmetic for game counters. Counters must never wrap around:
    /// an overflow silently turning "remaining blocks" negative would be a game-breaking bug.
    /// </summary>
    public static class SafeMath
    {
        public static long SaturatingAdd(long a, long b)
        {
            long r = a + b;
            // Overflow happens only when both operands share a sign and the result does not.
            if (((a ^ r) & (b ^ r)) < 0)
            {
                return a < 0 ? long.MinValue : long.MaxValue;
            }
            return r;
        }

        public static long SaturatingSub(long a, long b)
        {
            if (b == long.MinValue)
            {
                return a >= 0 ? long.MaxValue : a - b;
            }
            return SaturatingAdd(a, -b);
        }

        public static long SaturatingMul(long a, long b)
        {
            if (a == 0 || b == 0) return 0;
            long r;
            try
            {
                r = checked(a * b);
            }
            catch (OverflowException)
            {
                return (a > 0) == (b > 0) ? long.MaxValue : long.MinValue;
            }
            return r;
        }

        /// <summary>Multiplies a long by a double factor with saturation; NaN/negative factors yield 0.</summary>
        public static long MulFactor(long value, double factor)
        {
            if (double.IsNaN(factor) || factor <= 0 || value == 0) return 0;
            double r = value * factor;
            if (r >= long.MaxValue) return long.MaxValue;
            if (r <= long.MinValue) return long.MinValue;
            return (long)r;
        }

        public static long Clamp(long v, long min, long max) => v < min ? min : (v > max ? max : v);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}
