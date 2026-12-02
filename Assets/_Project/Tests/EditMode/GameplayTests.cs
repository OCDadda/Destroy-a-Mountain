using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class GameplayTests
    {
        [Test]
        public void RateTrackerAveragesOverWindow()
        {
            var r = new RateTracker(10);
            for (int s = 0; s <= 20; s++) r.Add(100, s);
            Assert.That(r.Rate, Is.EqualTo(100).Within(15));
            r.Advance(40); // long pause clears the window
            Assert.AreEqual(0, r.Rate, 1e-9);
        }

        [Test]
        public void EtaHandlesStalls()
        {
            Assert.AreEqual(0, RateTracker.EstimateSeconds(0, 10));
            Assert.AreEqual(double.PositiveInfinity, RateTracker.EstimateSeconds(100, 0));
            Assert.AreEqual(10, RateTracker.EstimateSeconds(100, 10), 1e-9);
        }

        [Test]
        public void DefaultToolsProgressMonotonically()
        {
            var tools = ToolCatalog.CreateDefault();
            Assert.GreaterOrEqual(tools.Count, 5);
            for (int i = 1; i < tools.Count; i++)
            {
                Assert.Greater(tools[i].Tier, tools[i - 1].Tier);
                Assert.Greater(tools[i].DamagePerSecond, tools[i - 1].DamagePerSecond);
                Assert.Greater(tools[i].Price, tools[i - 1].Price);
            }
        }

        [Test]
        public void NumberFormatting()
        {
            Assert.AreEqual("873.450.291", NumberFormatter.European.Grouped(873_450_291));
            Assert.AreEqual("1,000,000,000", NumberFormatter.English.Grouped(1_000_000_000));
            Assert.AreEqual("-1,234", NumberFormatter.English.Grouped(-1234));
            Assert.AreEqual("0", NumberFormatter.English.Grouped(0));
            Assert.AreEqual("12,65%", NumberFormatter.European.Percent(0.1265));
            Assert.AreEqual("1.5M", NumberFormatter.English.Compact(1_500_000));
            Assert.AreEqual("2h 05m", NumberFormatter.Duration(7500));
            Assert.AreEqual("--", NumberFormatter.Duration(double.PositiveInfinity));
        }

        [Test]
        public void VoxelRaycastHitsTopFace()
        {
            var world = TestMountains.SingleChunk(c => c.Materials[VoxelChunk.Index(4, 2, 4)] = 1);
            Assert.IsTrue(VoxelRaycast.Cast(world, 4.5f, 10f, 4.5f, 0, -1, 0, 20, out var hit));
            Assert.AreEqual(new Int3(4, 2, 4), hit.Voxel);
            Assert.AreEqual(new Int3(0, 1, 0), hit.Normal);
            Assert.AreEqual(7f, hit.Distance, 1e-4);
            Assert.IsFalse(VoxelRaycast.Cast(world, 4.5f, 10f, 4.5f, 0, -1, 0, 5, out _), "out of reach");
            Assert.IsTrue(VoxelRaycast.Cast(world, 0.2f, 2.5f, 4.5f, 1, 0, 0, 20, out hit));
            Assert.AreEqual(new Int3(-1, 0, 0), hit.Normal);
        }
    }
}
