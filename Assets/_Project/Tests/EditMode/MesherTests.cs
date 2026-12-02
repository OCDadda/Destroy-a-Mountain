using DestroyAMountain.Voxels;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class MesherTests
    {
        private static void AssertOutwardWinding(VoxelMeshData mesh)
        {
            for (int t = 0; t < mesh.Indices.Count; t += 3)
            {
                var a = mesh.Vertices[mesh.Indices[t]];
                var b = mesh.Vertices[mesh.Indices[t + 1]];
                var c = mesh.Vertices[mesh.Indices[t + 2]];
                float ex = b.Px - a.Px, ey = b.Py - a.Py, ez = b.Pz - a.Pz;
                float fx = c.Px - a.Px, fy = c.Py - a.Py, fz = c.Pz - a.Pz;
                float cx = ey * fz - ez * fy, cy = ez * fx - ex * fz, cz = ex * fy - ey * fx;
                Assert.Greater(cx * a.Nx + cy * a.Ny + cz * a.Nz, 0f, "triangle winding must match its normal");
            }
        }

        [Test]
        public void SingleVoxelHasSixFaces()
        {
            var world = TestMountains.SingleChunk(c => c.Materials[VoxelChunk.Index(5, 5, 5)] = 3);
            var mesh = new VoxelMeshData();
            new GreedyMesher().Build(world, world.GetChunk(0, 0, 0), mesh);
            Assert.AreEqual(6, mesh.QuadCount);
            Assert.AreEqual(36, mesh.Indices.Count);
            AssertOutwardWinding(mesh);
        }

        [Test]
        public void FlatSlabMergesIntoSixQuads()
        {
            var world = TestMountains.SingleChunk(c =>
            {
                for (int z = 0; z < 32; z++)
                    for (int x = 0; x < 32; x++)
                        c.Materials[VoxelChunk.Index(x, 0, z)] = 1;
            });
            var mesh = new VoxelMeshData();
            new GreedyMesher().Build(world, world.GetChunk(0, 0, 0), mesh);
            Assert.AreEqual(6, mesh.QuadCount, "greedy meshing must merge the 32x32 slab");
            AssertOutwardWinding(mesh);
        }

        [Test]
        public void DifferentMaterialsAreNotMerged()
        {
            var world = TestMountains.SingleChunk(c =>
            {
                c.Materials[VoxelChunk.Index(0, 0, 0)] = 1;
                c.Materials[VoxelChunk.Index(1, 0, 0)] = 2;
            });
            var mesh = new VoxelMeshData();
            new GreedyMesher().Build(world, world.GetChunk(0, 0, 0), mesh);
            // 2 voxels -> 10 visible faces; top/bottom/front/back can't merge across materials -> 10 quads.
            Assert.AreEqual(10, mesh.QuadCount);
        }

        [Test]
        public void DestroyedVoxelsOpenFaces()
        {
            var world = TestMountains.SingleChunk(c =>
            {
                for (int x = 0; x < 3; x++) c.Materials[VoxelChunk.Index(x, 0, 0)] = 1;
            });
            var chunk = world.GetChunk(0, 0, 0);
            var mesh = new VoxelMeshData();
            var mesher = new GreedyMesher();
            mesher.Build(world, chunk, mesh);
            Assert.AreEqual(6, mesh.QuadCount);
            chunk.Remove(VoxelChunk.Index(1, 0, 0), 1, out bool destroyed);
            Assert.IsTrue(destroyed);
            mesher.Build(world, chunk, mesh);
            Assert.AreEqual(12, mesh.QuadCount, "two separate cubes");
            AssertOutwardWinding(mesh);
        }

        [Test]
        public void MountainChunksMeshWithoutErrors()
        {
            var w = TestMountains.BuildSmall();
            var mesher = new GreedyMesher();
            var mesh = new VoxelMeshData();
            int quads = 0;
            foreach (var c in w.Voxels.Chunks())
            {
                mesher.Build(w.Voxels, c, mesh);
                quads += mesh.QuadCount;
                AssertOutwardWinding(mesh);
            }
            Assert.Greater(quads, 0);
        }
    }
}
