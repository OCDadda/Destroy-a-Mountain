using DestroyAMountain.Core;
using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class VoxelChunkTests
    {
        private static VoxelChunk Make(int solids, int baseCap, int extras)
        {
            var c = new VoxelChunk(Int3.Zero);
            for (int i = 0; i < solids; i++) c.Materials[i * 3] = 3;
            c.RecountSolids();
            c.AssignCapacity(baseCap, extras);
            return c;
        }

        [Test]
        public void CapacityDistributesRemainderToFirstVoxels()
        {
            var c = Make(10, 5, 3);
            Assert.AreEqual(53, c.OriginalUnits);
            Assert.AreEqual(6, c.Capacity(0));
            Assert.AreEqual(6, c.Capacity(6));
            Assert.AreEqual(5, c.Capacity(9));
            Assert.AreEqual(0, c.Capacity(1)); // air
            Assert.AreEqual(53, c.RecomputeRemainingUnits());
        }

        [Test]
        public void PartialRemovalThenDestroyThenRestore()
        {
            var c = Make(4, 10, 0);
            Assert.AreEqual(4, c.Remove(0, 4, out bool d1));
            Assert.IsFalse(d1);
            Assert.IsTrue(c.IsSolid(0));
            Assert.AreEqual(6, c.RemainingAt(0));
            Assert.AreEqual(6, c.Remove(0, 100, out bool d2));
            Assert.IsTrue(d2);
            Assert.IsFalse(c.IsSolid(0));
            Assert.AreEqual(0, c.Remove(0, 5, out _), "destroyed voxels yield nothing");
            Assert.AreEqual(30, c.RemainingUnits);

            Assert.AreEqual(3, c.Restore(0, 3, out bool back));
            Assert.IsTrue(back);
            Assert.IsTrue(c.IsSolid(0));
            Assert.AreEqual(3, c.RemainingAt(0));
            Assert.AreEqual(7, c.Restore(0, 100, out _));
            Assert.AreEqual(0, c.Restore(0, 100, out _), "cannot exceed original capacity");
            Assert.AreEqual(40, c.RemainingUnits);
            Assert.AreEqual(c.RecomputeRemainingUnits(), c.RemainingUnits);
        }

        [Test]
        public void AirCannotBeRestoredIntoMaterial()
        {
            var c = Make(2, 10, 0);
            Assert.AreEqual(0, c.Restore(1, 10, out _));
            Assert.AreEqual(20, c.RemainingUnits);
        }

        [Test]
        public void DestroyAllAndRestoreAll()
        {
            var c = Make(100, 7, 50);
            long total = c.OriginalUnits;
            Assert.AreEqual(total, c.DestroyAll());
            Assert.AreEqual(0, c.RemainingUnits);
            Assert.AreEqual(0, c.RecomputeRemainingUnits());
            Assert.AreEqual(total, c.RestoreAll());
            Assert.AreEqual(total, c.RecomputeRemainingUnits());
        }
    }
}
