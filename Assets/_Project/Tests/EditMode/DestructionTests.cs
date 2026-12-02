using DestroyAMountain.Core;
using DestroyAMountain.Mountain;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class DestructionTests
    {
        private static Int3 TopOf(MountainWorld w)
        {
            int x = w.Definition.Width / 2, z = w.Definition.Depth / 2;
            return new Int3(x, w.Voxels.SurfaceHeight(x, z), z);
        }

        [Test]
        public void HitRemovesUnitsAndUpdatesCounter()
        {
            var w = TestMountains.BuildSmall(200_000);
            var svc = new DestructionService(w);
            var top = TopOf(w);
            byte mat = w.Voxels.CurrentMaterial(top.X, top.Y, top.Z);
            Assert.AreEqual(MaterialIds.Dirt, mat, "surface is dirt");

            var r = svc.Hit(top, 1, MiningSource.Player);
            Assert.IsTrue(r.HitSolid);
            Assert.AreEqual(1, r.UnitsRemoved);
            Assert.AreEqual(200_000 - 1, w.State.RemainingUnits);
            Assert.AreEqual(1, w.State.DestroyedBy(MiningSource.Player));
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void ResistanceCarriesFractionalDamage()
        {
            var w = TestMountains.BuildSmall(200_000);
            var svc = new DestructionService(w);
            // Find a stone voxel.
            Int3 stone = default;
            bool found = false;
            for (int y = 0; y < 20 && !found; y++)
            {
                var p = new Int3(32, y, 32);
                if (w.Voxels.CurrentMaterial(p.X, p.Y, p.Z) == MaterialIds.Stone) { stone = p; found = true; }
            }
            Assume.That(found);
            Assert.AreEqual(0, svc.Hit(stone, 1, MiningSource.Player).UnitsRemoved, "stone needs 2 damage per unit");
            Assert.AreEqual(1, svc.Hit(stone, 1, MiningSource.Player).UnitsRemoved, "carry completes the unit");
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void DestroyingVoxelMarksChunkDirtyAndSpillsOverflow()
        {
            var w = TestMountains.BuildSmall(200_000);
            var svc = new DestructionService(w);
            var top = TopOf(w);
            while (w.Voxels.TryDequeueDirty(out _)) { }

            int cap = 0;
            w.Voxels.TryLocate(top.X, top.Y, top.Z, out var chunk, out int idx);
            cap = chunk.Capacity(idx);

            var r = svc.Hit(top, cap * 5, MiningSource.Player);
            Assert.IsTrue(r.VoxelDestroyed);
            Assert.IsFalse(w.Voxels.IsSolid(top.X, top.Y, top.Z));
            Assert.Greater(r.UnitsRemoved, cap, "overflow spilled to neighbours");
            Assert.Greater(w.Voxels.DirtyCount, 0);
            TestMountains.AssertConsistent(w);
        }

        [Test]
        public void HittingAirDoesNothing()
        {
            var w = TestMountains.BuildSmall();
            var svc = new DestructionService(w);
            var r = svc.Hit(new Int3(0, 39, 0), 1000, MiningSource.Player);
            Assert.IsFalse(r.HitSolid);
            Assert.AreEqual(w.State.InitialUnits, w.State.RemainingUnits);
        }
    }
}
