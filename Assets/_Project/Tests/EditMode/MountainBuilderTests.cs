using System.Linq;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class MountainBuilderTests
    {
        [Test]
        public void TotalUnitsAreRepresentedExactly()
        {
            foreach (long units in new long[] { 100_000, 123_457, 999_999, 7_777_777_777 })
            {
                var w = TestMountains.BuildSmall(units);
                long sum = w.Voxels.Chunks().Sum(c => c.OriginalUnits);
                Assert.AreEqual(units, sum, "units " + units);
                Assert.AreEqual(units, w.State.RemainingUnits);
                TestMountains.AssertConsistent(w);
            }
        }

        [Test]
        public void TrainingHillBuildsWithinBudget()
        {
            var w = MountainBuilder.Build(MountainPresets.TrainingHill(), MaterialCatalog.CreateDefault());
            Assert.AreEqual(100_000, w.State.InitialUnits);
            TestContext.WriteLine("Training Hill voxels: " + w.SolidVoxelCount + ", units/voxel: " + w.UnitsPerVoxel.ToString("F2"));
            Assert.LessOrEqual(w.SolidVoxelCount, 100_000);
            Assert.Greater(w.SolidVoxelCount, 20_000, "training hill should look like a hill");
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void GenerationIsDeterministicAndThreadIndependent()
        {
            var cat = MaterialCatalog.CreateDefault();
            var a = MountainBuilder.Build(TestMountains.Small(), cat, parallel: true);
            var b = MountainBuilder.Build(TestMountains.Small(), cat, parallel: false);
            Assert.AreEqual(a.SolidVoxelCount, b.SolidVoxelCount);
            foreach (var ca in a.Voxels.Chunks())
            {
                var cb = b.Voxels.GetChunk(ca.Coord.X, ca.Coord.Y, ca.Coord.Z);
                Assert.IsNotNull(cb);
                CollectionAssert.AreEqual(ca.Materials, cb.Materials);
                Assert.AreEqual(ca.OriginalUnits, cb.OriginalUnits);
            }
        }

        [Test]
        public void TooFewUnitsForVoxelsIsRejected()
        {
            Assert.Throws<System.InvalidOperationException>(() => TestMountains.BuildSmall(10));
        }

        [Test, Category("Slow")]
        public void BillionMountainIsExactAndHasOres()
        {
            var w = MountainBuilder.Build(MountainPresets.BillionMountain(), MaterialCatalog.CreateDefault());
            Assert.AreEqual(1_000_000_000L, w.Voxels.Chunks().Sum(c => c.OriginalUnits));
            TestMountains.AssertConsistent(w);

            var counts = new long[256];
            foreach (var c in w.Voxels.Chunks())
                for (int i = 0; i < VoxelChunk.Volume; i++) counts[c.Materials[i]]++;

            TestContext.WriteLine("Solid voxels: " + w.SolidVoxelCount + ", units/voxel: " + w.UnitsPerVoxel.ToString("F1"));
            for (int m = 1; m <= MaterialIds.EnergyCore; m++)
                TestContext.WriteLine(w.Materials.Get((byte)m).Key + ": " + counts[m]);

            Assert.Greater(counts[MaterialIds.Stone], counts[MaterialIds.Coal]);
            Assert.Greater(counts[MaterialIds.Coal], 0);
            Assert.Greater(counts[MaterialIds.Iron], 0);
            Assert.Greater(counts[MaterialIds.Gold], 0);
            Assert.Greater(counts[MaterialIds.Diamond], 0);
            Assert.Less(w.SolidVoxelCount, 8_000_000, "keep memory and meshing cost bounded");
        }
    }
}
