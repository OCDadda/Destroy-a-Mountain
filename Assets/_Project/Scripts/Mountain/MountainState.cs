using System;
using DestroyAMountain.Core;

namespace DestroyAMountain.Mountain
{
    /// <summary>Payload published whenever the mountain's unit count changes.</summary>
    public readonly struct MountainChanged
    {
        public readonly long Delta;          // negative = destroyed, positive = restored
        public readonly long Remaining;
        public readonly MiningSource Source;
        /// <summary>Material of the affected voxel, or 0 when the change spans several materials (whole-chunk restore).</summary>
        public readonly byte Material;

        public MountainChanged(long delta, long remaining, MiningSource source, byte material = 0)
        {
            Delta = delta;
            Remaining = remaining;
            Source = source;
            Material = material;
        }
    }

    /// <summary>
    /// Authoritative counters for one mountain.
    /// Invariant (checked by tests and <see cref="MountainWorld.ValidateConsistency"/>):
    ///   Remaining == Initial - TotalDestroyed + TotalRestored == sum of chunk remaining units.
    /// Counters only change through <see cref="RecordDestroyed"/> / <see cref="RecordRestored"/>,
    /// which are called by the services that actually modify voxels - so the HUD can never show
    /// a number that does not match the visible mountain.
    /// </summary>
    public sealed class MountainState
    {
        private readonly long[] _destroyedBySource = new long[MiningSourceInfo.Count];
        private readonly long[] _restoredBySource = new long[MiningSourceInfo.Count];

        public long InitialUnits { get; }
        public long RemainingUnits { get; private set; }
        public long TotalDestroyed { get; private set; }
        public long TotalRestored { get; private set; }

        public event Action<MountainChanged> Changed;

        public MountainState(long initialUnits)
        {
            if (initialUnits <= 0) throw new ArgumentOutOfRangeException(nameof(initialUnits));
            InitialUnits = initialUnits;
            RemainingUnits = initialUnits;
        }

        public long DestroyedNet => InitialUnits - RemainingUnits;
        public bool IsCompleted => RemainingUnits <= 0;

        /// <summary>Completion in [0, 1] (net destroyed / initial).</summary>
        public double Completion => InitialUnits <= 0 ? 0 : Math.Max(0.0, Math.Min(1.0, (double)DestroyedNet / InitialUnits));

        public long DestroyedBy(MiningSource s) => _destroyedBySource[(int)s];
        public long RestoredBy(MiningSource s) => _restoredBySource[(int)s];

        internal void RecordDestroyed(long units, MiningSource source, byte material = 0)
        {
            if (units <= 0) return;
            RemainingUnits = SafeMath.SaturatingSub(RemainingUnits, units);
            TotalDestroyed = SafeMath.SaturatingAdd(TotalDestroyed, units);
            _destroyedBySource[(int)source] = SafeMath.SaturatingAdd(_destroyedBySource[(int)source], units);
            Changed?.Invoke(new MountainChanged(-units, RemainingUnits, source, material));
        }

        internal void RecordRestored(long units, MiningSource source, byte material = 0)
        {
            if (units <= 0) return;
            RemainingUnits = SafeMath.SaturatingAdd(RemainingUnits, units);
            TotalRestored = SafeMath.SaturatingAdd(TotalRestored, units);
            _restoredBySource[(int)source] = SafeMath.SaturatingAdd(_restoredBySource[(int)source], units);
            Changed?.Invoke(new MountainChanged(units, RemainingUnits, source, material));
        }

        /// <summary>Restores counters from a save (the voxel delta must be applied separately).</summary>
        internal void LoadCounters(long remaining, long totalDestroyed, long totalRestored, long[] destroyedBySource, long[] restoredBySource)
        {
            RemainingUnits = remaining;
            TotalDestroyed = totalDestroyed;
            TotalRestored = totalRestored;
            Array.Clear(_destroyedBySource, 0, _destroyedBySource.Length);
            Array.Clear(_restoredBySource, 0, _restoredBySource.Length);
            if (destroyedBySource != null) Array.Copy(destroyedBySource, _destroyedBySource, Math.Min(destroyedBySource.Length, _destroyedBySource.Length));
            if (restoredBySource != null) Array.Copy(restoredBySource, _restoredBySource, Math.Min(restoredBySource.Length, _restoredBySource.Length));
        }

        internal long[] CopyDestroyedBySource() => (long[])_destroyedBySource.Clone();
        internal long[] CopyRestoredBySource() => (long[])_restoredBySource.Clone();
    }
}
