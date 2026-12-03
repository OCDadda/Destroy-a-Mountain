using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using DestroyAMountain.Core;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    /// <summary>Growth above the original mountain (streamer-configurable "add blocks").</summary>
    public class GrowthTests
    {
        private static (MountainWorld, MountainEditService) Setup(bool allow, double factor = 2.0)
        {
            var w = TestMountains.BuildSmall(1_000_000);
            var svc = new MountainEditService(w, new VoxelOperationScheduler(), 5);
            svc.Growth.AllowAboveInitial = allow;
            svc.Growth.MaxTotalFactor = factor;
            return (w, svc);
        }

        [Test]
        public void GrowthDisabledNeverExceedsInitial()
        {
            var (w, svc) = Setup(allow: false);
            svc.RemoveAnywhere(10_000, MiningSource.Player);
            svc.Scheduler.Flush();
            var op = svc.AddUnits(50_000, MiningSource.External);
            svc.Scheduler.Flush();
            Assert.AreEqual(10_000, op.ProcessedUnits, "only the destroyed part is rebuilt");
            Assert.AreEqual(0, op.GrownUnits);
            Assert.AreEqual(w.State.InitialUnits, w.State.RemainingUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void AddRebuildsHolesFirstThenGrowsAboveInitial()
        {
            var (w, svc) = Setup(allow: true);
            svc.RemoveAnywhere(10_000, MiningSource.Player);
            svc.Scheduler.Flush();
            var op = svc.AddUnits(60_000, MiningSource.External);
            int ticks = 0;
            while (svc.Scheduler.Count > 0) { svc.Scheduler.Tick(2_000); ticks++; Assert.Less(ticks, 100_000); }
            Assert.AreEqual(60_000, op.ProcessedUnits);
            Assert.AreEqual(10_000, op.RestoredUnits);
            Assert.AreEqual(50_000, op.GrownUnits);
            Assert.AreEqual(1_050_000, w.State.RemainingUnits);
            Assert.AreEqual(0, w.State.Completion, "completion never goes negative");
            Assert.Greater(w.Voxels.Chunks().Sum(c => c.AddedCount), 0);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void GrowthRespectsCap()
        {
            var (w, svc) = Setup(allow: true, factor: 1.03);
            var op = svc.AddUnits(500_000, MiningSource.External);
            svc.Scheduler.Flush();
            Assert.AreEqual(1_030_000, w.State.RemainingUnits);
            Assert.AreEqual(30_000, op.ProcessedUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void GrowthCanCreateChunksAboveTheOriginalGrid()
        {
            var (w, svc) = Setup(allow: true, factor: 10);
            int originalChunks = w.Voxels.Chunks().Count();
            svc.AddUnits(4_000_000, MiningSource.External);
            svc.Scheduler.Flush();
            Assert.Greater(w.State.RemainingUnits, w.State.InitialUnits);
            Assert.Greater(w.Voxels.Chunks().Count(), originalChunks, "headroom chunks are created on demand");
            int maxY = 0;
            foreach (var c in w.Voxels.Chunks())
                foreach (var kv in c.ExportAdded())
                    maxY = Math.Max(maxY, c.Origin.Y + VoxelChunk.IndexY(kv.Key));
            Assert.Less(maxY, w.MaxBuildHeight);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void DestroyingGrowthRemovesItAndRestoreDoesNotBringItBack()
        {
            var (w, svc) = Setup(allow: true);
            svc.AddUnits(20_000, MiningSource.External);
            svc.Scheduler.Flush();
            var chunk = w.Voxels.Chunks().First(c => c.AddedCount > 0);
            int idx = chunk.ExportAdded().First().Key;
            var o = chunk.Origin;
            var p = new Int3(o.X + VoxelChunk.IndexX(idx), o.Y + VoxelChunk.IndexY(idx), o.Z + VoxelChunk.IndexZ(idx));
            byte mat = w.Voxels.CurrentMaterial(p.X, p.Y, p.Z);
            Assert.AreEqual(MaterialIds.Dirt, mat);

            int removed = new DestructionService(w) { SpillRadius = 0 }.Hit(p, 1e9, MiningSource.Player).UnitsRemoved > 0 ? 1 : 0;
            Assert.AreEqual(1, removed);
            Assert.IsFalse(w.Voxels.IsSolid(p.X, p.Y, p.Z));
            Assert.IsFalse(chunk.IsAdded(idx));

            svc.ResetMountain(MiningSource.Debug);
            svc.Scheduler.Flush();
            Assert.IsFalse(w.Voxels.IsSolid(p.X, p.Y, p.Z), "reconstruction restores original material only");
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void RestoreAllKeepsGrowth()
        {
            var (w, svc) = Setup(allow: true);
            svc.RemoveAnywhere(30_000, MiningSource.Player);
            svc.Scheduler.Flush();
            svc.AddUnits(30_000 + 25_000, MiningSource.External);
            svc.Scheduler.Flush();
            svc.RemoveAnywhere(40_000, MiningSource.Player);
            svc.Scheduler.Flush();
            svc.ResetMountain(MiningSource.Debug);
            svc.Scheduler.Flush();
            long grown = w.Voxels.Chunks().Sum(c => c.AddedUnits);
            Assert.AreEqual(w.State.InitialUnits + grown, w.State.RemainingUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void GrowthMeshesInChunkWithoutOriginalSolids()
        {
            var world = new VoxelWorld(new Int3(1, 1, 1));
            var chunk = new VoxelChunk(Int3.Zero);
            chunk.RecountSolids();
            chunk.AssignCapacity(10, 0);
            world.SetChunk(chunk);
            Assert.AreEqual(10, chunk.Add(VoxelChunk.Index(3, 0, 3), MaterialIds.Dirt, 100));
            var mesh = new VoxelMeshData();
            new GreedyMesher().Build(world, chunk, mesh);
            Assert.AreEqual(6, mesh.QuadCount);
        }

        [Test]
        public void PartialGrowthVoxelHoldsExactUnits()
        {
            var chunk = new VoxelChunk(Int3.Zero);
            chunk.RecountSolids();
            chunk.AssignCapacity(10, 0);
            Assert.AreEqual(4, chunk.Add(0, MaterialIds.Stone, 4));
            Assert.AreEqual(4, chunk.RemainingAt(0));
            Assert.AreEqual(6, chunk.Restore(0, 50, out _), "top-up up to capacity");
            Assert.AreEqual(10, chunk.RemainingUnits);
            Assert.AreEqual(chunk.RecomputeRemainingUnits(), chunk.RemainingUnits);
        }

        [Test]
        public void SnapshotRoundTripWithGrowth()
        {
            var (w, svc) = Setup(allow: true, factor: 10);
            svc.RemoveAnywhere(77_777, MiningSource.Player);
            svc.Scheduler.Flush();
            svc.AddUnits(2_500_000, MiningSource.External);
            svc.Scheduler.Flush();
            new DestructionService(w).Hit(FirstAdded(w), 3, MiningSource.Player); // partial damage on a growth voxel

            var snap = MountainSnapshotCodec.Capture(w);
            var fresh = TestMountains.BuildSmall(1_000_000);
            MountainSnapshotCodec.Apply(fresh, snap);
            Assert.AreEqual(w.State.RemainingUnits, fresh.State.RemainingUnits);
            Assert.AreEqual(w.Voxels.Chunks().Sum(c => c.AddedCount), fresh.Voxels.Chunks().Sum(c => c.AddedCount));
            TestMountains.AssertConsistent(fresh);

            // Loading an older snapshot into a grown world removes the growth.
            var oldSnap = MountainSnapshotCodec.Capture(TestMountains.BuildSmall(1_000_000));
            MountainSnapshotCodec.Apply(fresh, oldSnap);
            Assert.AreEqual(fresh.State.InitialUnits, fresh.State.RemainingUnits);
            Assert.AreEqual(0, fresh.Voxels.Chunks().Sum(c => c.AddedCount));
            TestMountains.AssertConsistent(fresh);
        }

        [Test]
        public void VersionOneChunkPayloadStillLoads()
        {
            var (w, svc) = Setup(allow: false);
            svc.RemoveAnywhere(33_333, MiningSource.Player);
            svc.Scheduler.Flush();
            var snap = MountainSnapshotCodec.Capture(w);
            // Re-encode every chunk in the v1 layout (no growth section).
            foreach (var d in snap.Chunks)
            {
                var c = w.Voxels.GetChunk(d.X, d.Y, d.Z);
                d.Data = Convert.ToBase64String(EncodeV1(c));
            }
            var fresh = TestMountains.BuildSmall(1_000_000);
            MountainSnapshotCodec.Apply(fresh, snap);
            Assert.AreEqual(w.State.RemainingUnits, fresh.State.RemainingUnits);
            TestMountains.AssertConsistent(fresh);
        }

        private static Int3 FirstAdded(MountainWorld w)
        {
            var c = w.Voxels.Chunks().First(x => x.AddedCount > 0);
            int i = c.ExportAdded().First().Key;
            return new Int3(c.Origin.X + VoxelChunk.IndexX(i), c.Origin.Y + VoxelChunk.IndexY(i), c.Origin.Z + VoxelChunk.IndexZ(i));
        }

        private static byte[] EncodeV1(VoxelChunk chunk)
        {
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, CompressionLevel.Fastest, true))
                using (var bw = new BinaryWriter(deflate))
                {
                    bw.Write((byte)1);
                    var bits = chunk.ExportDestroyedBits();
                    bw.Write(bits != null);
                    if (bits != null) foreach (var word in bits) bw.Write(word);
                    var partial = new List<KeyValuePair<int, int>>(chunk.ExportPartial());
                    bw.Write(partial.Count);
                    foreach (var kv in partial) { bw.Write(kv.Key); bw.Write(kv.Value); }
                }
                return ms.ToArray();
            }
        }
    }
}
