using System;
using System.Collections.Generic;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    /// <summary>
    /// A generated mountain: definition + voxel world + authoritative counters.
    /// Owns no Unity objects; rendering observes <see cref="Voxels"/> dirty chunks.
    /// </summary>
    public sealed class MountainWorld
    {
        public MountainDefinitionData Definition { get; }
        public MaterialCatalog Materials { get; }
        public ProceduralMountainGenerator Generator { get; }
        public VoxelWorld Voxels { get; }
        public MountainState State { get; }
        public int SolidVoxelCount { get; }
        public int BaseCapacity { get; }

        internal MountainWorld(MountainDefinitionData def, MaterialCatalog materials, ProceduralMountainGenerator gen,
            VoxelWorld voxels, int solidVoxels, int baseCapacity)
        {
            Definition = def;
            Materials = materials;
            Generator = gen;
            Voxels = voxels;
            SolidVoxelCount = solidVoxels;
            BaseCapacity = baseCapacity;
            State = new MountainState(def.TotalUnits);
        }

        /// <summary>Average units represented by one visual voxel.</summary>
        public double UnitsPerVoxel => (double)Definition.TotalUnits / SolidVoxelCount;

        /// <summary>
        /// Picks a random currently-solid surface voxel, biased towards the mountain centre
        /// (where events look best). Returns false when the mountain is gone.
        /// </summary>
        public bool TryFindSurfacePoint(DeterministicRandom rng, out Int3 point)
        {
            var size = Voxels.SizeInVoxels;
            int w = Math.Min(Definition.Width, size.X);
            int d = Math.Min(Definition.Depth, size.Z);
            for (int attempt = 0; attempt < 48; attempt++)
            {
                // Average of two uniforms = triangular distribution centred on the middle.
                int x = (rng.Range(0, w) + rng.Range(0, w)) / 2;
                int z = (rng.Range(0, d) + rng.Range(0, d)) / 2;
                int y = Voxels.SurfaceHeight(x, z);
                if (y >= 0)
                {
                    point = new Int3(x, y, z);
                    return true;
                }
            }
            // Fallback: scan for any remaining solid chunk.
            foreach (var chunk in Voxels.Chunks())
            {
                if (chunk.RemainingUnits <= 0) continue;
                var o = chunk.Origin;
                for (int i = VoxelChunk.Volume - 1; i >= 0; i--)
                {
                    if (chunk.IsSolid(i))
                    {
                        point = new Int3(o.X + VoxelChunk.IndexX(i), o.Y + VoxelChunk.IndexY(i), o.Z + VoxelChunk.IndexZ(i));
                        return true;
                    }
                }
            }
            point = Int3.Zero;
            return false;
        }

        /// <summary>
        /// Full consistency check between counters and voxels. O(voxels): use in tests, debug tools
        /// and after loading a save - never every frame.
        /// </summary>
        public bool ValidateConsistency(out string error, bool deep = false)
        {
            long chunkSum = 0;
            long originalSum = 0;
            foreach (var c in Voxels.Chunks())
            {
                chunkSum += c.RemainingUnits;
                originalSum += c.OriginalUnits;
                if (deep)
                {
                    long recomputed = c.RecomputeRemainingUnits();
                    if (recomputed != c.RemainingUnits)
                    {
                        error = "Chunk " + c.Coord + " remaining " + c.RemainingUnits + " but voxels hold " + recomputed;
                        return false;
                    }
                }
            }
            if (originalSum != State.InitialUnits)
            {
                error = "Original voxel units " + originalSum + " != initial units " + State.InitialUnits;
                return false;
            }
            if (chunkSum != State.RemainingUnits)
            {
                error = "Voxel units " + chunkSum + " != counter " + State.RemainingUnits;
                return false;
            }
            long expected = State.InitialUnits - State.TotalDestroyed + State.TotalRestored;
            if (expected != State.RemainingUnits)
            {
                error = "Counter equation broken: " + expected + " != " + State.RemainingUnits;
                return false;
            }
            error = null;
            return true;
        }

        // ---- Mutation entry points used by services (single place that keeps counters + voxels + dirty flags in sync) ----

        internal int RemoveAt(Int3 p, int units, MiningSource source, out byte material, out bool destroyed)
        {
            material = 0;
            destroyed = false;
            if (!Voxels.TryLocate(p.X, p.Y, p.Z, out var chunk, out int i)) return 0;
            if (!chunk.IsSolid(i)) return 0;
            material = chunk.Materials[i];
            int removed = chunk.Remove(i, units, out destroyed);
            if (removed > 0)
            {
                if (destroyed) Voxels.MarkVoxelDirty(p.X, p.Y, p.Z);
                State.RecordDestroyed(removed, source);
            }
            return removed;
        }

        internal int RestoreAt(Int3 p, int units, MiningSource source)
        {
            if (!Voxels.TryLocate(p.X, p.Y, p.Z, out var chunk, out int i)) return 0;
            int restored = chunk.Restore(i, units, out bool reappeared);
            if (restored > 0)
            {
                if (reappeared) Voxels.MarkVoxelDirty(p.X, p.Y, p.Z);
                State.RecordRestored(restored, source);
            }
            return restored;
        }

        internal long RestoreWholeChunk(VoxelChunk chunk, MiningSource source)
        {
            bool hadHoles = chunk.DestroyedCount > 0;
            long restored = chunk.RestoreAll();
            if (restored > 0)
            {
                if (hadHoles) Voxels.MarkChunkAndNeighboursDirty(chunk.Coord);
                State.RecordRestored(restored, source);
            }
            return restored;
        }

        internal List<VoxelChunk> ModifiedChunksBottomUp()
        {
            var list = new List<VoxelChunk>();
            foreach (var c in Voxels.Chunks()) if (c.IsModified) list.Add(c);
            list.Sort((a, b) =>
            {
                int r = a.Coord.Y.CompareTo(b.Coord.Y);
                if (r != 0) return r;
                r = a.Coord.Z.CompareTo(b.Coord.Z);
                return r != 0 ? r : a.Coord.X.CompareTo(b.Coord.X);
            });
            return list;
        }
    }
}
