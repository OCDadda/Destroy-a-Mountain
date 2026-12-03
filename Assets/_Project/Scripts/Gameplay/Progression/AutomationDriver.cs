using System;
using DestroyAMountain.Core;
using DestroyAMountain.Mountain;

namespace DestroyAMountain.Gameplay
{
    /// <summary>
    /// Turns the aggregated automation damage into budgeted removal operations (never one object per miner or
    /// per unit). Damage accumulates and is flushed a few times per second into a single dig site that wanders
    /// over the mountain as it is exhausted. Backlog is capped so a slow frame budget never queues millions of
    /// operations.
    /// </summary>
    public sealed class AutomationDriver
    {
        private readonly MountainWorld _world;
        private readonly MountainEditService _edits;
        private readonly double _damagePerUnit;
        private readonly DeterministicRandom _rng;
        private double _pendingUnits;
        private double _flushTimer;
        private RemoveUnitsOperation _current;
        private Int3 _site;
        private bool _hasSite;

        /// <summary>Seconds between flushes.</summary>
        public double FlushInterval { get; set; } = 0.25;
        /// <summary>Radius of the automation dig site.</summary>
        public int DigRadius { get; set; } = 7;
        /// <summary>Maximum seconds of automation that may wait in the queue before new work is dropped.</summary>
        public double MaxBacklogSeconds { get; set; } = 10;

        public double UnitsDropped { get; private set; }

        public AutomationDriver(MountainWorld world, MountainEditService edits, double averageResistance, ulong seed)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _damagePerUnit = averageResistance > 0 ? averageResistance : 1;
            _rng = new DeterministicRandom(seed);
        }

        /// <summary>Units per second removed by a given automation damage per second.</summary>
        public double UnitsPerSecond(double dps) => dps / _damagePerUnit;

        /// <summary>Advances automation by dt seconds of the given damage per second.</summary>
        public void Tick(double dt, double dps)
        {
            if (!(dt > 0) || !(dps > 0) || _world.State.IsCompleted) return;
            double ups = UnitsPerSecond(dps);
            _pendingUnits += ups * dt;
            double cap = ups * MaxBacklogSeconds;
            if (_pendingUnits > cap)
            {
                UnitsDropped += _pendingUnits - cap;
                _pendingUnits = cap;
            }
            _flushTimer += dt;
            if (_flushTimer < FlushInterval) return;
            _flushTimer = 0;
            Flush(ups);
        }

        /// <summary>Adds a lump of work (offline progress). Executed over the following frames through the scheduler.</summary>
        public long AddLump(double units)
        {
            if (!(units >= 1)) return 0;
            long u = units > long.MaxValue / 2 ? long.MaxValue / 2 : (long)units;
            var op = _edits.RemoveAnywhere(u, MiningSource.Automation, DigRadius * 2);
            return op == null ? 0 : u;
        }

        private void Flush(double unitsPerSecond)
        {
            if (_pendingUnits < 1) return;
            // Keep at most ~1 s of automation queued; the rest waits here (bounded by MaxBacklogSeconds).
            if (_current != null && !_current.IsDone && _current.PendingUnits > unitsPerSecond) return;
            if (_current != null)
            {
                _site = _current.Center;
                _hasSite = true;
            }
            if (!_hasSite || !_world.Voxels.IsSolid(_site.X, _site.Y, _site.Z))
            {
                if (!_world.TryFindSurfacePoint(_rng, out _site)) return;
                _hasSite = true;
            }
            long units = (long)Math.Floor(_pendingUnits);
            var op = _edits.RemoveAround(_site, units, MiningSource.Automation, DigRadius);
            if (op == null) return;
            _pendingUnits -= units;
            _current = op;
        }
    }
}
