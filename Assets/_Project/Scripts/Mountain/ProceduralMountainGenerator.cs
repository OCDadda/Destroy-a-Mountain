using System;
using System.Collections.Generic;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    /// <summary>
    /// Pure function (seed, x, y, z) -&gt; original material. Being deterministic lets the save
    /// system store only deltas: the original mountain is always regenerated from its seed.
    /// Thread-safe (no mutable state after construction).
    /// </summary>
    public sealed class ProceduralMountainGenerator
    {
        private readonly MountainDefinitionData _def;
        private readonly MaterialDefinitionData[] _ores;
        private readonly ulong _seed;
        private readonly float _cx, _cz, _radius, _peak;
        private readonly int _sandLevel;

        public MountainDefinitionData Definition => _def;

        public ProceduralMountainGenerator(MountainDefinitionData def, MaterialCatalog catalog)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            def.Validate();
            _def = def;
            _seed = Hash.Mix(def.Seed);
            _cx = (def.Width - 1) * 0.5f;
            _cz = (def.Depth - 1) * 0.5f;
            _radius = Math.Min(def.Width, def.Depth) * 0.5f * def.BaseRadiusFraction;
            _peak = (def.Height - 1) * def.PeakHeightFraction;
            _sandLevel = (int)(def.Height * def.SandLevelFraction);
            var ores = def.GenerateOres ? catalog.OresRarestFirst() : new List<MaterialDefinitionData>();
            _ores = ores.ToArray();
        }

        /// <summary>Surface height of the column (inclusive top voxel y), or -1 when the column is empty.</summary>
        public int HeightAt(int x, int z)
        {
            float dx = x - _cx;
            float dz = z - _cz;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);

            // Irregular footprint: perturb the radius with low-frequency noise.
            float warp = 1f + 0.18f * Noise.Fbm2D(_seed + 11, x * 0.015f, z * 0.015f, 3);
            float r = dist / (_radius * warp);
            if (r >= 1f) return -1;

            float profile = (float)Math.Pow(1f - r, _def.ProfileExponent);
            // Smooth the summit a little so it does not look like a needle.
            float summit = 1f - (float)Math.Exp(-r * 6f) * 0.08f;

            float detail = Noise.Fbm2D(_seed + 23, x * 0.035f, z * 0.035f, 4);
            float ridges = 1f - Math.Abs(Noise.Fbm2D(_seed + 37, x * 0.02f, z * 0.02f, 3));
            float rough = _def.Roughness;
            float shape = profile * summit * (1f - rough * 0.5f + rough * (0.35f * detail + 0.45f * ridges));

            int h = (int)(shape * _peak);
            if (h >= _def.Height) h = _def.Height - 1;
            return h < 0 ? -1 : h;
        }

        /// <summary>Material of a voxel given its column height (avoid recomputing the height per voxel).</summary>
        public byte MaterialAt(int x, int y, int z, int columnHeight)
        {
            if (y < 0 || y > columnHeight) return MaterialIds.Air;
            int depth = columnHeight - y;

            if (depth < 3)
            {
                return columnHeight <= _sandLevel ? MaterialIds.Sand : MaterialIds.Dirt;
            }

            for (int i = 0; i < _ores.Length; i++)
            {
                var ore = _ores[i];
                if (depth < ore.MinDepth) continue;
                float s = ore.VeinScale;
                float n = Noise.Value3D(_seed + (ulong)ore.Id * 7919UL, x * s, y * s, z * s);
                if (n > ore.VeinThreshold) return ore.Id;
            }

            return MaterialIds.Stone;
        }

        public byte MaterialAt(int x, int y, int z) => MaterialAt(x, y, z, HeightAt(x, z));

        /// <summary>Fills a chunk with original materials.</summary>
        public void FillChunk(VoxelChunk chunk)
        {
            const int S = VoxelChunk.Size;
            Int3 o = chunk.Origin;
            var heights = new int[S * S];
            int maxH = -1;
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    int wx = o.X + x, wz = o.Z + z;
                    int h = (wx < _def.Width && wz < _def.Depth) ? HeightAt(wx, wz) : -1;
                    heights[x + z * S] = h;
                    if (h > maxH) maxH = h;
                }
            }
            if (maxH < o.Y) return; // chunk entirely above the mountain

            for (int z = 0; z < S; z++)
            {
                for (int y = 0; y < S; y++)
                {
                    int wy = o.Y + y;
                    if (wy >= _def.Height) break;
                    for (int x = 0; x < S; x++)
                    {
                        int h = heights[x + z * S];
                        if (wy > h) continue;
                        chunk.Materials[VoxelChunk.Index(x, y, z)] = MaterialAt(o.X + x, wy, o.Z + z, h);
                    }
                }
            }
        }
    }
}
