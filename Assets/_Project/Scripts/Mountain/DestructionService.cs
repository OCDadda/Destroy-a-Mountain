using System;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    /// <summary>Result of a single tool hit.</summary>
    public readonly struct HitResult
    {
        public readonly bool HitSolid;
        public readonly byte Material;
        public readonly long UnitsRemoved;
        public readonly bool VoxelDestroyed;
        public readonly int VoxelRemaining;
        public readonly int VoxelCapacity;
        /// <summary>True when the target needs a better tool (tier too low); nothing was removed.</summary>
        public readonly bool TooHard;

        public HitResult(bool hitSolid, byte material, long unitsRemoved, bool destroyed, int remaining, int capacity, bool tooHard = false)
        {
            TooHard = tooHard;
            HitSolid = hitSolid;
            Material = material;
            UnitsRemoved = unitsRemoved;
            VoxelDestroyed = destroyed;
            VoxelRemaining = remaining;
            VoxelCapacity = capacity;
        }
    }

    /// <summary>
    /// Converts tool damage into removed units.
    /// Damage model: removing one unit of a material costs <c>Resistance</c> damage points.
    /// Fractional leftovers are carried between hits, so a 1-power pickaxe removes one stone unit every 2 hits.
    /// Overflow damage on a destroyed voxel spills to its neighbours (nearest first) so strong tools
    /// carve visibly instead of wasting damage.
    /// </summary>
    public sealed class DestructionService
    {
        private readonly MountainWorld _world;
        private double _carry;

        /// <summary>Maximum distance (voxels) that overflow damage may spill from the hit point.</summary>
        public int SpillRadius { get; set; } = 3;

        /// <summary>
        /// Tier of the tool dealing damage. Materials whose <c>RequiredToolTier</c> is higher cannot be damaged:
        /// the target reports <see cref="HitResult.TooHard"/> and spill skips them. Default: no restriction.
        /// </summary>
        public int ToolTier { get; set; } = int.MaxValue;
        public DestructionService(MountainWorld world)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public HitResult Hit(Int3 voxel, double damagePoints, MiningSource source)
        {
            if (double.IsNaN(damagePoints) || damagePoints <= 0) return default;
            var vw = _world.Voxels;
            if (!vw.TryLocate(voxel.X, voxel.Y, voxel.Z, out var chunk, out int idx) || !chunk.IsSolid(idx)) return default;

            byte mat = chunk.CurrentMaterial(idx);
            if (_world.Materials.RequiredTierOf(mat) > ToolTier)
                return new HitResult(true, mat, 0, false, chunk.RemainingAt(idx), chunk.Capacity(idx), tooHard: true);
            double budget = damagePoints + _carry;
            long totalRemoved = 0;
            bool targetDestroyed = false;

            var offsets = SphereOffsets.Get(SpillRadius);
            for (int k = 0; k < offsets.Length && budget > 0; k++)
            {
                var p = voxel + offsets[k];
                if (!vw.TryLocate(p.X, p.Y, p.Z, out var c, out int i) || !c.IsSolid(i)) continue;
                byte m = c.CurrentMaterial(i);
                if (k > 0 && _world.Materials.RequiredTierOf(m) > ToolTier) continue;
                float res = _world.Materials.ResistanceOf(m);
                double affordable = Math.Floor(budget / res);
                if (affordable < 1)
                {
                    if (k == 0)
                    {
                        // Not enough damage for one unit of the target: keep it for the next hit.
                        _carry = budget;
                        return new HitResult(true, mat, 0, false, chunk.RemainingAt(idx), chunk.Capacity(idx));
                    }
                    break;
                }
                int want = affordable > int.MaxValue ? int.MaxValue : (int)affordable;
                int removed = _world.RemoveAt(p, want, source, out _, out bool destroyed);
                budget -= removed * (double)res;
                totalRemoved += removed;
                if (k == 0)
                {
                    targetDestroyed = destroyed;
                    if (!destroyed) break; // target absorbed everything
                }
            }

            // Keep only a sub-unit fraction as carry; unspent damage beyond the spill radius is lost.
            _carry = budget > 0 && budget < _world.Materials.ResistanceOf(mat) ? budget : 0;
            return new HitResult(true, mat, totalRemoved, targetDestroyed, chunk.RemainingAt(idx), chunk.Capacity(idx));
        }

        public void ResetCarry() => _carry = 0;
    }
}
