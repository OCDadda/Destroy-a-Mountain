using System;
using System.Collections.Generic;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    public enum VoxelOperationKind
    {
        Remove,
        Restore,
    }

    /// <summary>
    /// A resumable, budgeted mass edit. Big events (a laser removing 5 million units, a viewer
    /// restoring 25% of the mountain) are split across frames: each <see cref="Step"/> visits at most
    /// <c>budget</c> voxels, so no single frame does millions of operations.
    /// </summary>
    public abstract class VoxelOperation
    {
        public long RequestedUnits { get; }
        public long ProcessedUnits { get; protected set; }
        public MiningSource Source { get; }
        public string Tag { get; set; }
        public abstract VoxelOperationKind Kind { get; }
        public bool IsDone { get; protected set; }
        public long PendingUnits => RequestedUnits - ProcessedUnits;

        protected VoxelOperation(long units, MiningSource source)
        {
            if (units < 0) throw new ArgumentOutOfRangeException(nameof(units));
            RequestedUnits = units;
            Source = source;
            IsDone = units == 0;
        }

        /// <summary>Advances the operation. Decrements <paramref name="budget"/> by the work done.</summary>
        public abstract void Step(ref int budget);
    }

    /// <summary>Removes units around a center, nearest first; relocates to new surface points when the sphere is exhausted.</summary>
    public sealed class RemoveUnitsOperation : VoxelOperation
    {
        private readonly MountainWorld _world;
        private readonly DeterministicRandom _rng;
        private readonly Int3[] _offsets;
        private Int3 _center;
        private int _cursor;
        private int _relocations;

        public int MaxRelocations { get; set; } = 64;
        public Int3 Center => _center;
        public override VoxelOperationKind Kind => VoxelOperationKind.Remove;

        public RemoveUnitsOperation(MountainWorld world, Int3 center, long units, MiningSource source, int radius, ulong seed)
            : base(units, source)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _center = center;
            _offsets = SphereOffsets.Get(radius);
            _rng = new DeterministicRandom(seed);
        }

        public override void Step(ref int budget)
        {
            while (!IsDone && budget > 0)
            {
                if (_world.State.RemainingUnits <= 0)
                {
                    IsDone = true;
                    return;
                }
                if (_cursor >= _offsets.Length)
                {
                    if (_relocations++ >= MaxRelocations || !_world.TryFindSurfacePoint(_rng, out _center))
                    {
                        IsDone = true;
                        return;
                    }
                    _cursor = 0;
                }
                var p = _center + _offsets[_cursor++];
                budget--;
                long left = PendingUnits;
                int want = left > int.MaxValue ? int.MaxValue : (int)left;
                ProcessedUnits += _world.RemoveAt(p, want, Source, out _, out _);
                if (PendingUnits <= 0) IsDone = true;
            }
        }
    }

    /// <summary>
    /// Restores previously removed units.
    /// Local mode: around a center (nearest first). Global mode: modified chunks bottom-up,
    /// restoring whole chunks in one step when the remaining amount allows (aggregated fast path).
    /// Reconstruction is capped at the original mountain: it can never exceed the initial units.
    /// </summary>
    public sealed class RestoreUnitsOperation : VoxelOperation
    {
        private const int WholeChunkCost = 64;
        private readonly MountainWorld _world;
        private readonly bool _global;
        private readonly Int3[] _offsets;
        private readonly Int3 _center;
        private int _cursor;
        private List<VoxelChunk> _chunks;
        private int _chunkIndex;
        private int _voxelCursor;

        public override VoxelOperationKind Kind => VoxelOperationKind.Restore;
        public bool IsGlobal => _global;

        private RestoreUnitsOperation(MountainWorld world, long units, MiningSource source, bool global, Int3 center, int radius)
            : base(units, source)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _global = global;
            _center = center;
            if (!global) _offsets = SphereOffsets.Get(radius);
        }

        public static RestoreUnitsOperation Local(MountainWorld world, Int3 center, long units, MiningSource source, int radius) =>
            new RestoreUnitsOperation(world, units, source, false, center, radius);

        public static RestoreUnitsOperation Global(MountainWorld world, long units, MiningSource source) =>
            new RestoreUnitsOperation(world, units, source, true, Int3.Zero, 0);

        public override void Step(ref int budget)
        {
            if (_global) StepGlobal(ref budget);
            else StepLocal(ref budget);
        }

        private void StepLocal(ref int budget)
        {
            while (!IsDone && budget > 0)
            {
                if (_cursor >= _offsets.Length || _world.State.RemainingUnits >= _world.State.InitialUnits)
                {
                    IsDone = true;
                    return;
                }
                var p = _center + _offsets[_cursor];
                budget--;
                long left = PendingUnits;
                int restored = _world.RestoreAt(p, left > int.MaxValue ? int.MaxValue : (int)left, Source);
                ProcessedUnits += restored;
                // Stay on this voxel only if it still has damage (cannot happen unless budget split) - otherwise advance.
                _cursor++;
                if (PendingUnits <= 0) IsDone = true;
            }
        }

        private void StepGlobal(ref int budget)
        {
            if (_chunks == null) _chunks = _world.ModifiedChunksBottomUp();
            while (!IsDone && budget > 0)
            {
                if (_chunkIndex >= _chunks.Count)
                {
                    IsDone = true;
                    return;
                }
                var chunk = _chunks[_chunkIndex];
                long missing = chunk.OriginalUnits - chunk.RemainingUnits;
                if (missing <= 0)
                {
                    NextChunk();
                    budget--;
                    continue;
                }
                if (_voxelCursor == 0 && missing <= PendingUnits)
                {
                    ProcessedUnits += _world.RestoreWholeChunk(chunk, Source);
                    budget -= WholeChunkCost;
                    NextChunk();
                    if (PendingUnits <= 0) IsDone = true;
                    continue;
                }

                // Partial chunk: restore voxels bottom-up (y-major order) until the amount runs out.
                var o = chunk.Origin;
                while (_voxelCursor < VoxelChunk.Volume && budget > 0 && PendingUnits > 0)
                {
                    int c = _voxelCursor++;
                    int y = c >> (VoxelChunk.Shift * 2);
                    int z = (c >> VoxelChunk.Shift) & VoxelChunk.Mask;
                    int x = c & VoxelChunk.Mask;
                    budget--;
                    long left = PendingUnits;
                    ProcessedUnits += _world.RestoreAt(new Int3(o.X + x, o.Y + y, o.Z + z), left > int.MaxValue ? int.MaxValue : (int)left, Source);
                }
                if (PendingUnits <= 0) IsDone = true;
                else if (_voxelCursor >= VoxelChunk.Volume) NextChunk();
            }
        }

        private void NextChunk()
        {
            _chunkIndex++;
            _voxelCursor = 0;
        }
    }

    /// <summary>FIFO scheduler that runs voxel operations under a per-tick voxel budget.</summary>
    public sealed class VoxelOperationScheduler
    {
        private readonly List<VoxelOperation> _ops = new List<VoxelOperation>();

        /// <summary>Raised when an operation finishes (successfully or because nothing was left to process).</summary>
        public event Action<VoxelOperation> Completed;

        /// <summary>Maximum number of queued operations; extra requests are rejected (protects long streams).</summary>
        public int Capacity { get; set; } = 256;

        public int Count => _ops.Count;

        public long PendingRemoveUnits
        {
            get
            {
                long s = 0;
                foreach (var o in _ops) if (o.Kind == VoxelOperationKind.Remove) s += o.PendingUnits;
                return s;
            }
        }

        public long PendingRestoreUnits
        {
            get
            {
                long s = 0;
                foreach (var o in _ops) if (o.Kind == VoxelOperationKind.Restore) s += o.PendingUnits;
                return s;
            }
        }

        public bool Enqueue(VoxelOperation op)
        {
            if (op == null) throw new ArgumentNullException(nameof(op));
            if (_ops.Count >= Capacity) return false;
            if (op.IsDone)
            {
                Completed?.Invoke(op);
                return true;
            }
            _ops.Add(op);
            return true;
        }

        /// <summary>Runs queued operations. Operations share the budget in FIFO order.</summary>
        public void Tick(int voxelBudget)
        {
            int budget = voxelBudget;
            while (budget > 0 && _ops.Count > 0)
            {
                var op = _ops[0];
                op.Step(ref budget);
                if (op.IsDone)
                {
                    _ops.RemoveAt(0);
                    Completed?.Invoke(op);
                }
            }
        }

        /// <summary>Runs everything to completion (tests, loading, headless tools).</summary>
        public void Flush(int budgetPerTick = 1_000_000)
        {
            while (_ops.Count > 0) Tick(budgetPerTick);
        }

        public void Clear() => _ops.Clear();
    }
}
