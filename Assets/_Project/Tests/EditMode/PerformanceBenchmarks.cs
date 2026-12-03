using System.Diagnostics;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using DestroyAMountain.Save;
using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    /// <summary>
    /// CPU-side benchmarks of the engine-agnostic hot paths on the Billion Mountain.
    /// They assert generous upper bounds (to catch regressions of 10x, not noise) and print the
    /// numbers recorded in TESTING.md. GPU/frame-time measurements need the Unity Profiler.
    /// </summary>
    [Category("Performance")]
    public class PerformanceBenchmarks
    {
        private static MountainWorld _world;

        [OneTimeSetUp]
        public void Build()
        {
            var sw = Stopwatch.StartNew();
            _world = MountainBuilder.Build(MountainPresets.BillionMountain(), MaterialCatalog.CreateDefault(), parallel: true);
            TestContext.Progress.WriteLine("[bench] build billion (parallel): " + sw.ElapsedMilliseconds + " ms, voxels=" + _world.SolidVoxelCount);
        }

        [Test, Order(0)]
        public void CompositionAndProgressionOverhead()
        {
            var sw = Stopwatch.StartNew();
            var comp = MountainComposition.FromWorld(_world, withLayers: false);
            long compMs = sw.ElapsedMilliseconds;
            Assert.Less(compMs, 3000, "composition runs on the loading thread");

            // Crediting resources on every RemoveAt must stay cheap during mass destruction.
            var prog = new ProgressionService(GameModeRules.Streamer(), _world.Materials, ToolCatalog.CreateDefault());
            System.Action<MountainChanged> credit = c => { if (c.Delta < 0) prog.Collect(c.Material, -c.Delta, c.Source); };
            _world.State.Changed += credit;
            var scheduler = new VoxelOperationScheduler();
            var edits = new MountainEditService(_world, scheduler, 99);
            edits.RemoveAnywhere(2_000_000, MiningSource.External);
            sw.Restart();
            double worst = 0;
            int ticks = 0;
            while (scheduler.Count > 0)
            {
                var t = Stopwatch.StartNew();
                scheduler.Tick(25_000);
                worst = System.Math.Max(worst, t.Elapsed.TotalMilliseconds);
                ticks++;
            }
            _world.State.Changed -= credit;
            TestContext.Progress.WriteLine("[bench] composition " + compMs + " ms (avg resistance " + comp.AverageResistance.ToString("F2") +
                                           "); remove 2M with progression credit: " + ticks + " ticks, worst " + worst.ToString("F2") +
                                           " ms, coins " + prog.Coins.ToString("F0"));
            Assert.Greater(prog.Coins, 2_000_000);
            Assert.Less(worst, 50);
            TestMountains.AssertConsistent(_world);
        }

        [Test, Order(1)]
        public void MeshAllChunks()
        {
            var mesher = new GreedyMesher();
            var data = new VoxelMeshData();
            int chunks = 0, empty = 0;
            long quads = 0;
            double worst = 0;
            var total = Stopwatch.StartNew();
            foreach (var c in _world.Voxels.Chunks())
            {
                var sw = Stopwatch.StartNew();
                mesher.Build(_world.Voxels, c, data);
                worst = System.Math.Max(worst, sw.Elapsed.TotalMilliseconds);
                chunks++;
                if (data.QuadCount == 0) empty++;
                quads += data.QuadCount;
            }
            double ms = total.Elapsed.TotalMilliseconds;
            long bytes = quads * 4 * 32 + quads * 6 * 4;
            TestContext.Progress.WriteLine("[bench] mesh " + chunks + " chunks (" + empty + " empty): " + ms.ToString("F0") + " ms total, " +
                                           (ms / chunks).ToString("F2") + " ms avg, " + worst.ToString("F2") + " ms worst; quads=" + quads +
                                           " (~" + bytes / (1024 * 1024) + " MB GPU vertex+index)");
            Assert.Less(ms / chunks, 50, "average chunk meshing regressed");
        }

        [Test, Order(2)]
        public void MassDestructionPerFrameCost()
        {
            var edits = new MountainEditService(_world, new VoxelOperationScheduler(), 11);
            edits.RemoveAnywhere(5_000_000, MiningSource.External, 40);
            int frames = 0;
            double worst = 0;
            var total = Stopwatch.StartNew();
            while (edits.Scheduler.Count > 0)
            {
                var sw = Stopwatch.StartNew();
                edits.Scheduler.Tick(25_000);
                worst = System.Math.Max(worst, sw.Elapsed.TotalMilliseconds);
                frames++;
            }
            TestContext.Progress.WriteLine("[bench] remove 5M units: " + frames + " frames @25k voxel budget, worst tick " + worst.ToString("F2") +
                                           " ms, total " + total.ElapsedMilliseconds + " ms, dirty chunks=" + _world.Voxels.DirtyCount);
            Assert.Less(worst, 100, "a single budgeted tick must stay well under a frame");
        }

        [Test, Order(3)]
        public void SnapshotSizeAndTime()
        {
            var edits = new MountainEditService(_world, new VoxelOperationScheduler(), 12);
            for (int i = 0; i < 20; i++) edits.RemoveAnywhere(5_000_000, MiningSource.External, 40);
            edits.Scheduler.Flush();
            var sw = Stopwatch.StartNew();
            var snap = MountainSnapshotCodec.Capture(_world);
            long captureMs = sw.ElapsedMilliseconds;
            sw.Restart();
            string text = SaveSerializer.Serialize(new GameSaveData { Mountain = snap });
            long serializeMs = sw.ElapsedMilliseconds;
            TestContext.Progress.WriteLine("[bench] snapshot after ~" + (_world.State.DestroyedNet / 1_000_000) + "M destroyed: " + snap.Chunks.Count +
                                           " chunks, capture " + captureMs + " ms, serialize " + serializeMs + " ms, file " + text.Length / 1024 + " KB");
            Assert.Less(text.Length, 50 * 1024 * 1024);
            TestMountains.AssertConsistent(_world);
        }
    
        [Test, Order(4)]
        public void GrowthAboveInitialPerFrameCost()
        {
            var edits = new MountainEditService(_world, new VoxelOperationScheduler(), 13);
            edits.Growth.AllowAboveInitial = true;
            edits.Growth.MaxTotalFactor = 1.5;
            long before = _world.State.RemainingUnits;
            var op = edits.AddUnits(250_000_000, MiningSource.External);
            int frames = 0;
            double worst = 0;
            var total = Stopwatch.StartNew();
            while (edits.Scheduler.Count > 0 && frames < 20_000)
            {
                var sw = Stopwatch.StartNew();
                edits.Scheduler.Tick(25_000);
                worst = System.Math.Max(worst, sw.Elapsed.TotalMilliseconds);
                frames++;
            }
            TestContext.Progress.WriteLine("[bench] add 250M units (rebuild " + (op.RestoredUnits / 1_000_000) + "M + grow " + (op.GrownUnits / 1_000_000) +
                                           "M): " + frames + " frames @25k, worst tick " + worst.ToString("F2") + " ms, total " + total.ElapsedMilliseconds +
                                           " ms, remaining " + (_world.State.RemainingUnits / 1_000_000) + "M");
            Assert.AreEqual(before + op.ProcessedUnits, _world.State.RemainingUnits);
            Assert.Less(worst, 100);
            TestMountains.AssertConsistent(_world);
        }
    }
}
