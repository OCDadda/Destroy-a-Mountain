using System;
using System.Threading.Tasks;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    /// <summary>
    /// Builds a <see cref="MountainWorld"/> from a definition.
    ///
    /// Exact unit representation: with N solid voxels and T total units,
    /// every voxel holds base = T / N units and the first (T mod N) voxels in chunk order hold one more.
    /// Hence sum(capacities) == T exactly, for any T &gt;= N (validated).
    /// </summary>
    public static class MountainBuilder
    {
        public static MountainWorld Build(MountainDefinitionData def, MaterialCatalog materials, bool parallel = true)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (materials == null) throw new ArgumentNullException(nameof(materials));
            def.Validate();

            var gen = new ProceduralMountainGenerator(def, materials);
            var sizeInChunks = new Int3(
                (def.Width + VoxelChunk.Size - 1) / VoxelChunk.Size,
                (def.Height + def.GrowthHeadroom + VoxelChunk.Size - 1) / VoxelChunk.Size,
                (def.Depth + VoxelChunk.Size - 1) / VoxelChunk.Size);
            var world = new VoxelWorld(sizeInChunks);

            var generated = new VoxelChunk[world.ChunkSlotCount];
            Action<int> generate = slot =>
            {
                int cx = slot % sizeInChunks.X;
                int cy = (slot / sizeInChunks.X) % sizeInChunks.Y;
                int cz = slot / (sizeInChunks.X * sizeInChunks.Y);
                var chunk = new VoxelChunk(new Int3(cx, cy, cz));
                gen.FillChunk(chunk);
                chunk.RecountSolids();
                if (chunk.SolidCount > 0) generated[slot] = chunk;
            };

            if (parallel) Parallel.For(0, generated.Length, generate);
            else for (int i = 0; i < generated.Length; i++) generate(i);

            long solid = 0;
            foreach (var c in generated) if (c != null) solid += c.SolidCount;
            if (solid == 0) throw new InvalidOperationException("Mountain '" + def.Id + "' generated no solid voxels");
            if (solid > def.TotalUnits)
                throw new InvalidOperationException("Mountain '" + def.Id + "' has " + solid + " voxels but only " + def.TotalUnits +
                                                    " units; reduce the grid size or increase TotalUnits");

            long baseCap = def.TotalUnits / solid;
            long remainder = def.TotalUnits % solid;
            if (baseCap > int.MaxValue - 1)
                throw new InvalidOperationException("Too many units per voxel; increase the grid size of '" + def.Id + "'");

            long ordinal = 0;
            foreach (var c in generated)
            {
                if (c == null) continue;
                long extras = SafeMath.Clamp(remainder - ordinal, 0, c.SolidCount);
                c.AssignCapacity((int)baseCap, (int)extras);
                ordinal += c.SolidCount;
                world.SetChunk(c);
            }

            return new MountainWorld(def, materials, gen, world, (int)solid, (int)baseCap, def.Height + def.GrowthHeadroom);
        }
    }
}
