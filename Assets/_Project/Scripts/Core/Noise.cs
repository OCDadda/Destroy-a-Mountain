using System;

namespace DestroyAMountain.Core
{
    /// <summary>
    /// Deterministic gradient-free value noise with fractal Brownian motion.
    /// Pure C# so it runs identically in Unity, in worker threads and in unit tests.
    /// </summary>
    public static class Noise
    {
        private static float Smooth(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Lattice(ulong seed, int x, int y, int z) => Hash.ToUnitFloat(Hash.Combine(seed, x, y, z)) * 2f - 1f;

        /// <summary>2D value noise in [-1, 1].</summary>
        public static float Value2D(ulong seed, float x, float y)
        {
            int x0 = (int)Math.Floor(x);
            int y0 = (int)Math.Floor(y);
            float tx = Smooth(x - x0);
            float ty = Smooth(y - y0);
            float a = Lattice(seed, x0, y0, 0);
            float b = Lattice(seed, x0 + 1, y0, 0);
            float c = Lattice(seed, x0, y0 + 1, 0);
            float d = Lattice(seed, x0 + 1, y0 + 1, 0);
            return Lerp(Lerp(a, b, tx), Lerp(c, d, tx), ty);
        }

        /// <summary>3D value noise in [-1, 1].</summary>
        public static float Value3D(ulong seed, float x, float y, float z)
        {
            int x0 = (int)Math.Floor(x);
            int y0 = (int)Math.Floor(y);
            int z0 = (int)Math.Floor(z);
            float tx = Smooth(x - x0);
            float ty = Smooth(y - y0);
            float tz = Smooth(z - z0);

            float c000 = Lattice(seed, x0, y0, z0);
            float c100 = Lattice(seed, x0 + 1, y0, z0);
            float c010 = Lattice(seed, x0, y0 + 1, z0);
            float c110 = Lattice(seed, x0 + 1, y0 + 1, z0);
            float c001 = Lattice(seed, x0, y0, z0 + 1);
            float c101 = Lattice(seed, x0 + 1, y0, z0 + 1);
            float c011 = Lattice(seed, x0, y0 + 1, z0 + 1);
            float c111 = Lattice(seed, x0 + 1, y0 + 1, z0 + 1);

            float x00 = Lerp(c000, c100, tx);
            float x10 = Lerp(c010, c110, tx);
            float x01 = Lerp(c001, c101, tx);
            float x11 = Lerp(c011, c111, tx);
            return Lerp(Lerp(x00, x10, ty), Lerp(x01, x11, ty), tz);
        }

        /// <summary>Fractal 2D noise, roughly in [-1, 1].</summary>
        public static float Fbm2D(ulong seed, float x, float y, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, norm = 0f, freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value2D(seed + (ulong)i * 1013UL, x * freq, y * freq) * amp;
                norm += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return norm > 0f ? sum / norm : 0f;
        }
    }
}
