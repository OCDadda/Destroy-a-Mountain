using System;
using System.Collections.Generic;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Gameplay
{
    /// <summary>
    /// What a mountain is made of: units per material, overall and by depth below the original surface.
    /// Used for the automation rate (average resistance) and by the balancing simulator (onion-peeling model:
    /// players dig from the surface inwards, so early income comes from the top layers).
    /// </summary>
    public sealed class MountainComposition
    {
        public sealed class Layer
        {
            public readonly double[] Units = new double[256];
            public double Total;
        }

        public double[] UnitsByMaterial { get; } = new double[256];
        public double TotalUnits { get; private set; }
        /// <summary>Unit-weighted resistance of the whole mountain (damage per unit for automation).</summary>
        public double AverageResistance { get; private set; } = 1;
        /// <summary>Layers ordered from the surface inwards (index = depth bucket).</summary>
        public List<Layer> Layers { get; } = new List<Layer>();
        public double UnitsPerVoxel { get; private set; } = 1;
        public int DepthPerLayer { get; private set; } = 1;

        /// <summary>Reads the original (generated) mountain. O(grid); call once, off the main thread if possible.</summary>
        public static MountainComposition FromWorld(MountainWorld world, int depthPerLayer = 2, bool withLayers = true)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            var comp = new MountainComposition { DepthPerLayer = Math.Max(1, depthPerLayer), UnitsPerVoxel = world.UnitsPerVoxel };
            var vw = world.Voxels;
            int sx = vw.SizeInVoxels.X, sz = vw.SizeInVoxels.Z;
            int[] surface = null;
            if (withLayers)
            {
                surface = new int[sx * sz];
                for (int i = 0; i < surface.Length; i++) surface[i] = -1;
                foreach (var c in vw.Chunks())
                {
                    var o = c.Origin;
                    for (int i = 0; i < VoxelChunk.Volume; i++)
                    {
                        if (c.Materials[i] == 0) continue;
                        int x = o.X + VoxelChunk.IndexX(i), y = o.Y + VoxelChunk.IndexY(i), z = o.Z + VoxelChunk.IndexZ(i);
                        int col = x + z * sx;
                        if (y > surface[col]) surface[col] = y;
                    }
                }
            }

            double resSum = 0;
            foreach (var c in vw.Chunks())
            {
                var o = c.Origin;
                for (int i = 0; i < VoxelChunk.Volume; i++)
                {
                    byte m = c.Materials[i];
                    if (m == 0) continue;
                    int cap = c.BaseCapacity + (i < c.ExtraThreshold ? 1 : 0);
                    comp.UnitsByMaterial[m] += cap;
                    comp.TotalUnits += cap;
                    resSum += cap * (double)world.Materials.ResistanceOf(m);
                    if (surface == null) continue;
                    int x = o.X + VoxelChunk.IndexX(i), y = o.Y + VoxelChunk.IndexY(i), z = o.Z + VoxelChunk.IndexZ(i);
                    int depth = surface[x + z * sx] - y;
                    int bucket = Math.Max(0, depth) / comp.DepthPerLayer;
                    while (comp.Layers.Count <= bucket) comp.Layers.Add(new Layer());
                    var layer = comp.Layers[bucket];
                    layer.Units[m] += cap;
                    layer.Total += cap;
                }
            }
            comp.AverageResistance = comp.TotalUnits > 0 ? resSum / comp.TotalUnits : 1;
            return comp;
        }
    }
}
