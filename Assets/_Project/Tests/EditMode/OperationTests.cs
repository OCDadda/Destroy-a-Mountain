using DestroyAMountain.Core;
using DestroyAMountain.Mountain;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class OperationTests
    {
        private static (MountainWorld, MountainEditService) Setup(long units = 1_000_000)
        {
            var w = TestMountains.BuildSmall(units);
            var svc = new MountainEditService(w, new VoxelOperationScheduler(), 7);
            return (w, svc);
        }

        [Test]
        public void RemoveAnywhereRemovesExactAmountAcrossTicks()
        {
            var (w, svc) = Setup();
            var op = svc.RemoveAnywhere(50_000, MiningSource.External);
            Assert.IsNotNull(op);
            int ticks = 0;
            while (svc.Scheduler.Count > 0)
            {
                svc.Scheduler.Tick(500);
                ticks++;
                Assert.Less(ticks, 10_000);
            }
            Assert.Greater(ticks, 1, "work must be split across ticks");
            Assert.AreEqual(50_000, op.ProcessedUnits);
            Assert.AreEqual(1_000_000 - 50_000, w.State.RemainingUnits);
            Assert.AreEqual(50_000, w.State.DestroyedBy(MiningSource.External));
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void RemovingMoreThanTheMountainStopsAtZero()
        {
            var (w, svc) = Setup(300_000);
            svc.RemoveAnywhere(5_000_000, MiningSource.Debug, radius: 64).MaxRelocations = 100_000;
            svc.Scheduler.Flush();
            Assert.AreEqual(0, w.State.RemainingUnits);
            Assert.IsTrue(w.State.IsCompleted);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void RestoreAnywhereNeverExceedsOriginal()
        {
            var (w, svc) = Setup();
            svc.RemoveAnywhere(100_000, MiningSource.Player);
            svc.Scheduler.Flush();
            var op = svc.RestoreAnywhere(1_000_000, MiningSource.External);
            svc.Scheduler.Flush();
            Assert.AreEqual(100_000, op.ProcessedUnits);
            Assert.AreEqual(w.State.InitialUnits, w.State.RemainingUnits);
            Assert.AreEqual(100_000, w.State.TotalRestored);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void PartialRestoreIsExact()
        {
            var (w, svc) = Setup();
            svc.RemoveAnywhere(200_000, MiningSource.Player);
            svc.Scheduler.Flush();
            var op = svc.RestoreAnywhere(12_345, MiningSource.External);
            while (svc.Scheduler.Count > 0) svc.Scheduler.Tick(300);
            Assert.AreEqual(12_345, op.ProcessedUnits);
            Assert.AreEqual(1_000_000 - 200_000 + 12_345, w.State.RemainingUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void ResetAndFractionRestore()
        {
            var (w, svc) = Setup();
            svc.RemoveAnywhere(400_000, MiningSource.Player);
            svc.Scheduler.Flush();
            svc.RestoreFraction(0.10, MiningSource.External);
            svc.Scheduler.Flush();
            Assert.AreEqual(700_000, w.State.RemainingUnits);
            svc.ResetMountain(MiningSource.Debug);
            svc.Scheduler.Flush();
            Assert.AreEqual(1_000_000, w.State.RemainingUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void LocalRestoreRebuildsCrater()
        {
            var (w, svc) = Setup();
            int x = 32, z = 32;
            var top = new Int3(x, w.Voxels.SurfaceHeight(x, z), z);
            svc.RemoveAround(top, 20_000, MiningSource.Player, radius: 20);
            svc.Scheduler.Flush();
            Assert.IsFalse(w.Voxels.IsSolid(top.X, top.Y, top.Z));
            svc.RestoreAround(top, 20_000, MiningSource.External, radius: 20);
            svc.Scheduler.Flush();
            Assert.IsTrue(w.Voxels.IsSolid(top.X, top.Y, top.Z));
            Assert.AreEqual(w.State.InitialUnits, w.State.RemainingUnits);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void SchedulerRejectsWhenFull()
        {
            var (w, svc) = Setup();
            svc.Scheduler.Capacity = 2;
            Assert.IsNotNull(svc.RemoveAnywhere(10, MiningSource.External));
            Assert.IsNotNull(svc.RemoveAnywhere(10, MiningSource.External));
            Assert.IsNull(svc.RemoveAnywhere(10, MiningSource.External));
        }
    }
}
