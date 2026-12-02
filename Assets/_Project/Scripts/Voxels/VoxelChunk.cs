using System;
using System.Collections.Generic;
using DestroyAMountain.Core;

namespace DestroyAMountain.Voxels
{
    /// <summary>
    /// A 32x32x32 block of voxels.
    ///
    /// Data model (see TECHNICAL_ARCHITECTURE.md, "Voxel state"):
    ///  - <see cref="Materials"/> holds the ORIGINAL procedural material of every voxel (0 = air).
    ///    It is written once at generation time and never mutated, which makes reconstruction trivial.
    ///  - Destruction is stored as a delta: a lazily allocated bitset of fully destroyed voxels plus a
    ///    sparse dictionary of partially damaged voxels (units removed so far).
    ///  - Every solid voxel holds an integer number of "units" (its capacity). The sum of all capacities
    ///    equals the mountain's total units exactly (see MountainBuilder).
    /// </summary>
    public sealed class VoxelChunk
    {
        public const int Size = 32;
        public const int Shift = 5;
        public const int Mask = Size - 1;
        public const int Volume = Size * Size * Size;
        private const int BitWords = Volume / 64;

        public readonly Int3 Coord;
        public readonly byte[] Materials;

        private ulong[] _destroyed;
        private Dictionary<int, int> _partial;

        /// <summary>Number of originally solid voxels.</summary>
        public int SolidCount { get; private set; }

        /// <summary>Number of currently fully destroyed voxels.</summary>
        public int DestroyedCount { get; private set; }

        /// <summary>Capacity (units) shared by every solid voxel.</summary>
        public int BaseCapacity { get; private set; }

        /// <summary>Solid voxels with index &lt; this threshold hold BaseCapacity + 1 units (exact remainder distribution).</summary>
        public int ExtraThreshold { get; private set; }

        public long OriginalUnits { get; private set; }
        public long RemainingUnits { get; private set; }

        public VoxelChunk(Int3 coord)
        {
            Coord = coord;
            Materials = new byte[Volume];
        }

        public static int Index(int x, int y, int z) => x | (y << Shift) | (z << (Shift * 2));
        public static int IndexX(int i) => i & Mask;
        public static int IndexY(int i) => (i >> Shift) & Mask;
        public static int IndexZ(int i) => (i >> (Shift * 2)) & Mask;

        public Int3 Origin => new Int3(Coord.X * Size, Coord.Y * Size, Coord.Z * Size);

        public bool IsModified => DestroyedCount > 0 || (_partial != null && _partial.Count > 0);
        public int PartialCount => _partial == null ? 0 : _partial.Count;

        /// <summary>Recounts solids after generation. Must be called before <see cref="AssignCapacity"/>.</summary>
        public void RecountSolids()
        {
            int n = 0;
            for (int i = 0; i < Volume; i++) if (Materials[i] != 0) n++;
            SolidCount = n;
        }

        /// <summary>
        /// Assigns per-voxel capacity. <paramref name="extraVoxels"/> of this chunk's solid voxels
        /// (the first ones by index) receive one extra unit.
        /// </summary>
        public void AssignCapacity(int baseCapacity, int extraVoxels)
        {
            if (baseCapacity < 1) throw new ArgumentOutOfRangeException(nameof(baseCapacity));
            BaseCapacity = baseCapacity;
            extraVoxels = SafeMath.Clamp(extraVoxels, 0, SolidCount);
            int threshold = 0;
            if (extraVoxels == SolidCount)
            {
                threshold = Volume;
            }
            else if (extraVoxels > 0)
            {
                int seen = 0;
                for (int i = 0; i < Volume; i++)
                {
                    if (Materials[i] == 0) continue;
                    seen++;
                    if (seen == extraVoxels)
                    {
                        threshold = i + 1;
                        break;
                    }
                }
            }
            ExtraThreshold = threshold;
            OriginalUnits = (long)SolidCount * baseCapacity + extraVoxels;
            RemainingUnits = OriginalUnits;
            _destroyed = null;
            _partial = null;
            DestroyedCount = 0;
        }

        public bool IsOriginallySolid(int i) => Materials[i] != 0;

        public bool IsDestroyed(int i) => _destroyed != null && (_destroyed[i >> 6] & (1UL << (i & 63))) != 0;

        public bool IsSolid(int i) => Materials[i] != 0 && !IsDestroyed(i);

        /// <summary>Current visible material (0 when air or destroyed).</summary>
        public byte CurrentMaterial(int i) => IsSolid(i) ? Materials[i] : (byte)0;

        public int Capacity(int i) => Materials[i] == 0 ? 0 : BaseCapacity + (i < ExtraThreshold ? 1 : 0);

        public int RemovedUnits(int i)
        {
            if (Materials[i] == 0) return 0;
            if (IsDestroyed(i)) return Capacity(i);
            if (_partial != null && _partial.TryGetValue(i, out int d)) return d;
            return 0;
        }

        public int RemainingAt(int i) => Capacity(i) - RemovedUnits(i);

        /// <summary>Removes up to <paramref name="units"/> from voxel i. Returns units actually removed.</summary>
        public int Remove(int i, int units, out bool destroyedNow)
        {
            destroyedNow = false;
            if (units <= 0 || !IsSolid(i)) return 0;
            int cap = Capacity(i);
            int removed = 0;
            if (_partial != null) _partial.TryGetValue(i, out removed);
            int take = Math.Min(units, cap - removed);
            if (take <= 0) return 0;
            removed += take;
            if (removed >= cap)
            {
                if (_partial != null) _partial.Remove(i);
                SetDestroyedBit(i, true);
                DestroyedCount++;
                destroyedNow = true;
            }
            else
            {
                if (_partial == null) _partial = new Dictionary<int, int>();
                _partial[i] = removed;
            }
            RemainingUnits -= take;
            return take;
        }

        /// <summary>Restores up to <paramref name="units"/> to voxel i. Returns units restored.</summary>
        public int Restore(int i, int units, out bool reappeared)
        {
            reappeared = false;
            if (units <= 0 || Materials[i] == 0) return 0;
            int removed = RemovedUnits(i);
            if (removed == 0) return 0;
            int give = Math.Min(units, removed);
            int left = removed - give;
            if (IsDestroyed(i))
            {
                SetDestroyedBit(i, false);
                DestroyedCount--;
                reappeared = true;
            }
            if (left > 0)
            {
                if (_partial == null) _partial = new Dictionary<int, int>();
                _partial[i] = left;
            }
            else if (_partial != null)
            {
                _partial.Remove(i);
            }
            RemainingUnits += give;
            return give;
        }

        /// <summary>Fully restores this chunk. Returns units restored.</summary>
        public long RestoreAll()
        {
            long restored = OriginalUnits - RemainingUnits;
            _destroyed = null;
            _partial = null;
            DestroyedCount = 0;
            RemainingUnits = OriginalUnits;
            return restored;
        }

        /// <summary>Fully destroys this chunk. Returns units removed.</summary>
        public long DestroyAll()
        {
            long removed = RemainingUnits;
            _partial = null;
            _destroyed = new ulong[BitWords];
            for (int i = 0; i < Volume; i++)
            {
                if (Materials[i] != 0) _destroyed[i >> 6] |= 1UL << (i & 63);
            }
            DestroyedCount = SolidCount;
            RemainingUnits = 0;
            return removed;
        }

        /// <summary>Recomputes remaining units from raw voxel state (slow; used for validation and tests).</summary>
        public long RecomputeRemainingUnits()
        {
            long sum = 0;
            for (int i = 0; i < Volume; i++)
            {
                if (Materials[i] != 0) sum += RemainingAt(i);
            }
            return sum;
        }

        private void SetDestroyedBit(int i, bool value)
        {
            if (_destroyed == null)
            {
                if (!value) return;
                _destroyed = new ulong[BitWords];
            }
            if (value) _destroyed[i >> 6] |= 1UL << (i & 63);
            else _destroyed[i >> 6] &= ~(1UL << (i & 63));
        }

        // ---- Persistence accessors (delta only; materials are regenerated from the seed) ----

        public ulong[] ExportDestroyedBits() => _destroyed == null ? null : (ulong[])_destroyed.Clone();

        public IEnumerable<KeyValuePair<int, int>> ExportPartial()
        {
            if (_partial == null) yield break;
            foreach (var kv in _partial) yield return kv;
        }

        /// <summary>Applies persisted delta on top of a freshly generated chunk.</summary>
        public void ImportDelta(ulong[] destroyedBits, IEnumerable<KeyValuePair<int, int>> partial)
        {
            RestoreAll();
            long removedUnits = 0;
            if (destroyedBits != null)
            {
                if (destroyedBits.Length != BitWords) throw new FormatException("Invalid destroyed bitset length");
                _destroyed = new ulong[BitWords];
                for (int i = 0; i < Volume; i++)
                {
                    if ((destroyedBits[i >> 6] & (1UL << (i & 63))) != 0 && Materials[i] != 0)
                    {
                        _destroyed[i >> 6] |= 1UL << (i & 63);
                        DestroyedCount++;
                        removedUnits += Capacity(i);
                    }
                }
            }
            if (partial != null)
            {
                foreach (var kv in partial)
                {
                    int i = kv.Key;
                    if (i < 0 || i >= Volume || Materials[i] == 0 || IsDestroyed(i)) continue;
                    int cap = Capacity(i);
                    int d = SafeMath.Clamp(kv.Value, 0, cap);
                    if (d == 0) continue;
                    if (d >= cap)
                    {
                        SetDestroyedBit(i, true);
                        DestroyedCount++;
                    }
                    else
                    {
                        if (_partial == null) _partial = new Dictionary<int, int>();
                        _partial[i] = d;
                    }
                    removedUnits += d;
                }
            }
            RemainingUnits = OriginalUnits - removedUnits;
        }
    }
}
