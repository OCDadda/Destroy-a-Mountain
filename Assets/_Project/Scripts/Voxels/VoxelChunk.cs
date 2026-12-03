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
    ///  - Destruction of original voxels is a delta: a lazily allocated bitset of fully destroyed voxels plus a
    ///    sparse dictionary of partially damaged voxels (units removed so far).
    ///  - Growth ("added" voxels) lives in a separate lazily allocated layer and only occupies cells that were
    ///    air originally. Added voxels hold <see cref="BaseCapacity"/> units; destroying one returns the cell to air
    ///    (it is never "restored" - it simply stops existing).
    ///  - Every original solid voxel holds an integer number of units (its capacity). The sum of all original
    ///    capacities equals the mountain's total units exactly (see MountainBuilder).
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
        private byte[] _added;

        /// <summary>Number of originally solid voxels.</summary>
        public int SolidCount { get; private set; }

        /// <summary>Number of currently fully destroyed ORIGINAL voxels.</summary>
        public int DestroyedCount { get; private set; }

        /// <summary>Number of currently existing added (growth) voxels.</summary>
        public int AddedCount { get; private set; }

        /// <summary>Units currently held by added (growth) voxels.</summary>
        public long AddedUnits { get; private set; }

        /// <summary>Capacity (units) shared by every solid voxel (added voxels use exactly this).</summary>
        public int BaseCapacity { get; private set; }

        /// <summary>Original solid voxels with index &lt; this threshold hold BaseCapacity + 1 units (exact remainder distribution).</summary>
        public int ExtraThreshold { get; private set; }

        public long OriginalUnits { get; private set; }

        /// <summary>All units currently in the chunk (original + growth).</summary>
        public long RemainingUnits { get; private set; }

        /// <summary>Units of the original mountain still present in this chunk.</summary>
        public long RemainingOriginalUnits => RemainingUnits - AddedUnits;

        /// <summary>Original units missing from this chunk (what reconstruction can give back).</summary>
        public long MissingOriginalUnits => OriginalUnits - RemainingOriginalUnits;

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

        public bool IsModified => DestroyedCount > 0 || AddedCount > 0 || (_partial != null && _partial.Count > 0);
        public int PartialCount => _partial == null ? 0 : _partial.Count;

        /// <summary>True when at least one voxel is currently solid (original or added).</summary>
        public bool HasSolid => DestroyedCount < SolidCount || AddedCount > 0;

        /// <summary>Recounts solids after generation. Must be called before <see cref="AssignCapacity"/>.</summary>
        public void RecountSolids()
        {
            int n = 0;
            for (int i = 0; i < Volume; i++) if (Materials[i] != 0) n++;
            SolidCount = n;
        }

        /// <summary>
        /// Assigns per-voxel capacity. <paramref name="extraVoxels"/> of this chunk's solid voxels
        /// (the first ones by index) receive one extra unit. Resets all deltas.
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
            ResetToOriginal();
        }

        public bool IsOriginallySolid(int i) => Materials[i] != 0;

        public bool IsAdded(int i) => _added != null && _added[i] != 0;

        public bool IsDestroyed(int i) => _destroyed != null && (_destroyed[i >> 6] & (1UL << (i & 63))) != 0;

        public bool IsSolid(int i) => Materials[i] != 0 ? !IsDestroyed(i) : IsAdded(i);

        /// <summary>Current visible material (0 when air or destroyed).</summary>
        public byte CurrentMaterial(int i)
        {
            byte m = Materials[i];
            if (m != 0) return IsDestroyed(i) ? (byte)0 : m;
            return _added == null ? (byte)0 : _added[i];
        }

        public int Capacity(int i)
        {
            if (Materials[i] != 0) return BaseCapacity + (i < ExtraThreshold ? 1 : 0);
            return IsAdded(i) ? BaseCapacity : 0;
        }

        public int RemovedUnits(int i)
        {
            if (Materials[i] == 0 && !IsAdded(i)) return 0;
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
            bool added = Materials[i] == 0;
            int cap = Capacity(i);
            int removed = 0;
            if (_partial != null) _partial.TryGetValue(i, out removed);
            int take = Math.Min(units, cap - removed);
            if (take <= 0) return 0;
            removed += take;
            if (removed >= cap)
            {
                if (_partial != null) _partial.Remove(i);
                if (added)
                {
                    _added[i] = 0; // growth voxels vanish completely
                    AddedCount--;
                }
                else
                {
                    SetDestroyedBit(i, true);
                    DestroyedCount++;
                }
                destroyedNow = true;
            }
            else
            {
                if (_partial == null) _partial = new Dictionary<int, int>();
                _partial[i] = removed;
            }
            RemainingUnits -= take;
            if (added) AddedUnits -= take;
            return take;
        }

        /// <summary>
        /// Restores up to <paramref name="units"/> to voxel i (original voxels, or tops up a damaged added voxel).
        /// Returns units restored.
        /// </summary>
        public int Restore(int i, int units, out bool reappeared)
        {
            reappeared = false;
            if (units <= 0) return 0;
            bool added = Materials[i] == 0;
            if (added && !IsAdded(i)) return 0;
            int removed = RemovedUnits(i);
            if (removed == 0) return 0;
            int give = Math.Min(units, removed);
            int left = removed - give;
            if (!added && IsDestroyed(i))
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
            if (added) AddedUnits += give;
            return give;
        }

        /// <summary>
        /// Creates a growth voxel in a cell that is air in the original mountain and currently empty.
        /// Holds min(units, BaseCapacity) units (a partially filled voxel when fewer units are given).
        /// Returns units added (0 when the cell is not available).
        /// </summary>
        public int Add(int i, byte material, int units)
        {
            if (units <= 0 || material == 0 || Materials[i] != 0 || IsAdded(i)) return 0;
            if (_added == null) _added = new byte[Volume];
            int cap = BaseCapacity;
            int give = Math.Min(units, cap);
            _added[i] = material;
            AddedCount++;
            if (give < cap)
            {
                if (_partial == null) _partial = new Dictionary<int, int>();
                _partial[i] = cap - give;
            }
            RemainingUnits += give;
            AddedUnits += give;
            return give;
        }

        /// <summary>Restores every ORIGINAL voxel of this chunk; growth voxels are kept. Returns units restored.</summary>
        public long RestoreAll()
        {
            long restored = MissingOriginalUnits;
            _destroyed = null;
            DestroyedCount = 0;
            if (_partial != null)
            {
                List<int> originals = null;
                foreach (var kv in _partial)
                {
                    if (Materials[kv.Key] == 0) continue;
                    if (originals == null) originals = new List<int>();
                    originals.Add(kv.Key);
                }
                if (originals != null) foreach (int i in originals) _partial.Remove(i);
                if (_partial.Count == 0) _partial = null;
            }
            RemainingUnits += restored;
            return restored;
        }

        /// <summary>Discards every delta (destruction and growth): the chunk becomes the freshly generated original.</summary>
        public void ResetToOriginal()
        {
            _destroyed = null;
            _partial = null;
            _added = null;
            DestroyedCount = 0;
            AddedCount = 0;
            AddedUnits = 0;
            RemainingUnits = OriginalUnits;
        }

        /// <summary>Fully destroys this chunk (original and growth). Returns units removed.</summary>
        public long DestroyAll()
        {
            long removed = RemainingUnits;
            _partial = null;
            _added = null;
            AddedCount = 0;
            AddedUnits = 0;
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
                if (Materials[i] != 0 || IsAdded(i)) sum += RemainingAt(i);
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

        // ---- Persistence accessors (delta only; original materials are regenerated from the seed) ----

        public ulong[] ExportDestroyedBits() => _destroyed == null ? null : (ulong[])_destroyed.Clone();

        public IEnumerable<KeyValuePair<int, int>> ExportPartial()
        {
            if (_partial == null) yield break;
            foreach (var kv in _partial) yield return kv;
        }

        public IEnumerable<KeyValuePair<int, byte>> ExportAdded()
        {
            if (_added == null || AddedCount == 0) yield break;
            for (int i = 0; i < Volume; i++)
                if (_added[i] != 0) yield return new KeyValuePair<int, byte>(i, _added[i]);
        }

        /// <summary>Applies persisted delta on top of the original chunk (all previous deltas are discarded).</summary>
        public void ImportDelta(ulong[] destroyedBits, IEnumerable<KeyValuePair<int, int>> partial, IEnumerable<KeyValuePair<int, byte>> added = null)
        {
            ResetToOriginal();
            if (destroyedBits != null)
            {
                if (destroyedBits.Length != BitWords) throw new FormatException("Invalid destroyed bitset length");
                for (int i = 0; i < Volume; i++)
                {
                    if ((destroyedBits[i >> 6] & (1UL << (i & 63))) != 0 && Materials[i] != 0)
                    {
                        SetDestroyedBit(i, true);
                        DestroyedCount++;
                        RemainingUnits -= Capacity(i);
                    }
                }
            }
            if (added != null)
            {
                foreach (var kv in added)
                {
                    if (kv.Key < 0 || kv.Key >= Volume) throw new FormatException("Invalid added voxel index");
                    Add(kv.Key, kv.Value, BaseCapacity);
                }
            }
            if (partial != null)
            {
                foreach (var kv in partial)
                {
                    int i = kv.Key;
                    if (i < 0 || i >= Volume || !IsSolid(i)) continue;
                    int cap = Capacity(i);
                    int d = SafeMath.Clamp(kv.Value, 0, cap - 1);
                    if (d == 0) continue;
                    if (_partial == null) _partial = new Dictionary<int, int>();
                    _partial[i] = d;
                    RemainingUnits -= d;
                    if (Materials[i] == 0) AddedUnits -= d;
                }
            }
        }
    }
}
