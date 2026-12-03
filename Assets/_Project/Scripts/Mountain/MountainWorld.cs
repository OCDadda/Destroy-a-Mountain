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
        /// <summary>Exclusive Y limit for growth voxels (original height + headroom).</summary>
        public int MaxBuildHeight { get; }

        internal MountainWorld(MountainDefinitionData def, MaterialCatalog materials, ProceduralMountainGenerator gen,
            VoxelWorld voxels, int solidVoxels, int baseCapacity, int maxBuildHeight)
        {
            MaxBuildHeight = Math.Min(maxBuildHeight, voxels.SizeInVoxels.Y);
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
            material = chunk.CurrentMaterial(i);
            int removed = chunk.Remove(i, units, out destroyed);
            if (removed > 0)
            {
                if (destroyed) Voxels.MarkVoxelDirty(p.X, p.Y, p.Z);
                State.RecordDestroyed(removed, source, material);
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
                State.RecordRestored(restored, source, chunk.CurrentMaterial(i));
            }
            return restored;
        }

        /// <summary>
        /// Grows the mountain at p: tops up a damaged voxel, or creates a growth voxel in an empty cell that was air
        /// originally. Returns units added. Callers decide whether growth above the initial size is allowed.
        /// </summary>
        internal int GrowAt(Int3 p, int units, byte material, MiningSource source)
        {
            if (units <= 0 || p.Y < 0 || p.Y >= MaxBuildHeight || !Voxels.InVoxelBounds(p.X, p.Y, p.Z)) return 0;
            var chunk = EnsureChunk(p.X >> VoxelChunk.Shift, p.Y >> VoxelChunk.Shift, p.Z >> VoxelChunk.Shift);
            int i = VoxelChunk.Index(p.X & VoxelChunk.Mask, p.Y & VoxelChunk.Mask, p.Z & VoxelChunk.Mask);
            int added;
            bool appeared;
            if (chunk.IsSolid(i) || chunk.IsOriginallySolid(i))
            {
                added = chunk.Restore(i, units, out appeared);
            }
            else
            {
                added = chunk.Add(i, material, units);
                appeared = added > 0;
            }
            if (added > 0)
            {
                if (appeared) Voxels.MarkVoxelDirty(p.X, p.Y, p.Z);
                State.RecordRestored(added, source, chunk.CurrentMaterial(i));
            }
            return added;
        }

        /// <summary>Returns the chunk at the coordinate, creating an empty (all-air original) one if needed.</summary>
        internal VoxelChunk EnsureChunk(int cx, int cy, int cz)
        {
            var c = Voxels.GetChunk(cx, cy, cz);
            if (c != null) return c;
            if (!Voxels.InChunkBounds(cx, cy, cz)) throw new ArgumentOutOfRangeException(nameof(cx));
            c = new VoxelChunk(new Int3(cx, cy, cz));
            c.RecountSolids();
            c.AssignCapacity(BaseCapacity, 0);
            Voxels.SetChunk(c);
            return c;
        }

        /// <summary>True when the cell can receive a growth voxel: empty, inside limits and resting on something solid.</summary>
        internal bool CanGrowAt(Int3 p)
        {
            if (p.Y < 0 || p.Y >= MaxBuildHeight || !Voxels.InVoxelBounds(p.X, p.Y, p.Z)) return false;
            if (Voxels.IsSolid(p.X, p.Y, p.Z)) return false;
            if (Voxels.OriginalMaterial(p.X, p.Y, p.Z) != 0) return false; // reconstruction's job, not growth
            return p.Y == 0 || Voxels.IsSolid(p.X, p.Y - 1, p.Z);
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
