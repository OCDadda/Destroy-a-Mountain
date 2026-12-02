using System;
using DestroyAMountain.Core;

namespace DestroyAMountain.Mountain
{
    /// <summary>
    /// High level API for mass edits used by events, automation and debug tools.
    /// All requests go through the budgeted scheduler so visual updates stay smooth.
    /// </summary>
    public sealed class MountainEditService
    {
        private readonly MountainWorld _world;
        private readonly VoxelOperationScheduler _scheduler;
        private readonly DeterministicRandom _rng;

        public int DefaultRadius { get; set; } = 24;

        public MountainEditService(MountainWorld world, VoxelOperationScheduler scheduler, ulong seed)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _rng = new DeterministicRandom(seed);
        }

        public VoxelOperationScheduler Scheduler => _scheduler;

        /// <summary>Removes units around a point (e.g. explosion, laser impact).</summary>
        public RemoveUnitsOperation RemoveAround(Int3 center, long units, MiningSource source, int radius = -1)
        {
            if (units <= 0) return null;
            var op = new RemoveUnitsOperation(_world, center, units, source, radius < 0 ? DefaultRadius : radius, _rng.NextULong());
            return _scheduler.Enqueue(op) ? op : null;
        }

        /// <summary>Removes units at a random surface location (viewer gift "destroy N blocks").</summary>
        public RemoveUnitsOperation RemoveAnywhere(long units, MiningSource source, int radius = -1)
        {
            if (units <= 0 || !_world.TryFindSurfacePoint(_rng, out var p)) return null;
            return RemoveAround(p, units, source, radius);
        }

        /// <summary>Restores units anywhere the mountain was damaged (bottom-up). Never exceeds the original mountain.</summary>
        public RestoreUnitsOperation RestoreAnywhere(long units, MiningSource source)
        {
            if (units <= 0) return null;
            var op = RestoreUnitsOperation.Global(_world, units, source);
            return _scheduler.Enqueue(op) ? op : null;
        }

        public RestoreUnitsOperation RestoreAround(Int3 center, long units, MiningSource source, int radius = -1)
        {
            if (units <= 0) return null;
            var op = RestoreUnitsOperation.Local(_world, center, units, source, radius < 0 ? DefaultRadius : radius);
            return _scheduler.Enqueue(op) ? op : null;
        }

        /// <summary>Restores a fraction (0..1) of the ORIGINAL mountain, e.g. 0.10 for "restore 10%".</summary>
        public RestoreUnitsOperation RestoreFraction(double fraction, MiningSource source)
        {
            if (double.IsNaN(fraction) || fraction <= 0) return null;
            fraction = Math.Min(1.0, fraction);
            return RestoreAnywhere(SafeMath.MulFactor(_world.State.InitialUnits, fraction), source);
        }

        /// <summary>Queues a full reset of the mountain to its original shape.</summary>
        public RestoreUnitsOperation ResetMountain(MiningSource source) => RestoreAnywhere(_world.State.InitialUnits, source);
    }
}
