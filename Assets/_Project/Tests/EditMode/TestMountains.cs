using DestroyAMountain.Core;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Tests
{
    internal static class TestMountains
    {
        public static MountainDefinitionData Small(long units = 500_000) => new MountainDefinitionData
        {
            Id = "test_small",
            NameKey = "mountain.test",
            TotalUnits = units,
            Seed = 42,
            Width = 64,
            Height = 40,
            Depth = 64,
        };

        public static MountainWorld BuildSmall(long units = 500_000) =>
            MountainBuilder.Build(Small(units), MaterialCatalog.CreateDefault(), parallel: false);

        /// <summary>Single-chunk world for mesher tests. Fill callback sets materials.</summary>
        public static VoxelWorld SingleChunk(System.Action<VoxelChunk> fill)
        {
            var world = new VoxelWorld(new Int3(1, 1, 1));
            var chunk = new VoxelChunk(Int3.Zero);
            fill(chunk);
            chunk.RecountSolids();
            chunk.AssignCapacity(1, 0);
            world.SetChunk(chunk);
            return world;
        }

        public static void AssertConsistent(MountainWorld w)
        {
            bool ok = w.ValidateConsistency(out string error, deep: true);
            NUnit.Framework.Assert.IsTrue(ok, error);
        }
    }
}
