namespace DestroyAMountain.Core
{
    /// <summary>
    /// Small, fast, deterministic PRNG (xorshift64*) and stateless integer hashing.
    /// System.Random is avoided because its sequence is not guaranteed across runtimes,
    /// and mountain generation must be identical for the same seed on every machine.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong State => _state;

        public ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Uniform int in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) return min;
            ulong span = (ulong)((long)maxExclusive - min);
            return (int)((long)min + (long)(NextULong() % span));
        }

        /// <summary>Uniform double in [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        public float NextFloat() => (float)NextDouble();
    }

    public static class Hash
    {
        /// <summary>SplitMix64 finalizer.</summary>
        public static ulong Mix(ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }

        public static ulong Combine(ulong seed, int x, int y, int z)
        {
            ulong h = Mix(seed ^ (uint)x);
            h = Mix(h ^ ((ulong)(uint)y << 21));
            h = Mix(h ^ ((ulong)(uint)z << 42));
            return h;
        }

        /// <summary>Hash to float in [0, 1).</summary>
        public static float ToUnitFloat(ulong h) => (h >> 40) * (1f / (1 << 24));
    }
}
