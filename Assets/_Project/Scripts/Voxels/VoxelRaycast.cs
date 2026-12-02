using System;
using DestroyAMountain.Core;

namespace DestroyAMountain.Voxels
{
    public struct VoxelRayHit
    {
        public Int3 Voxel;
        /// <summary>Face normal of the entered face (zero when the ray started inside a solid voxel).</summary>
        public Int3 Normal;
        public float Distance;
    }

    /// <summary>
    /// Exact grid traversal (Amanatides &amp; Woo). Mining uses this instead of physics colliders,
    /// so targeting is precise and does not depend on collider rebuilds.
    /// World space == voxel space (voxel (x,y,z) spans [x, x+1)).
    /// </summary>
    public static class VoxelRaycast
    {
        public static bool Cast(VoxelWorld world, float ox, float oy, float oz, float dx, float dy, float dz, float maxDistance, out VoxelRayHit hit)
        {
            hit = default;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-6f || maxDistance <= 0f) return false;
            dx /= len; dy /= len; dz /= len;

            int x = (int)Math.Floor(ox), y = (int)Math.Floor(oy), z = (int)Math.Floor(oz);
            int stepX = dx > 0 ? 1 : (dx < 0 ? -1 : 0);
            int stepY = dy > 0 ? 1 : (dy < 0 ? -1 : 0);
            int stepZ = dz > 0 ? 1 : (dz < 0 ? -1 : 0);

            float tDeltaX = stepX != 0 ? Math.Abs(1f / dx) : float.PositiveInfinity;
            float tDeltaY = stepY != 0 ? Math.Abs(1f / dy) : float.PositiveInfinity;
            float tDeltaZ = stepZ != 0 ? Math.Abs(1f / dz) : float.PositiveInfinity;

            float tMaxX = stepX > 0 ? (x + 1 - ox) * tDeltaX : (stepX < 0 ? (ox - x) * tDeltaX : float.PositiveInfinity);
            float tMaxY = stepY > 0 ? (y + 1 - oy) * tDeltaY : (stepY < 0 ? (oy - y) * tDeltaY : float.PositiveInfinity);
            float tMaxZ = stepZ > 0 ? (z + 1 - oz) * tDeltaZ : (stepZ < 0 ? (oz - z) * tDeltaZ : float.PositiveInfinity);

            Int3 normal = Int3.Zero;
            float t = 0f;
            int guard = 0;
            while (t <= maxDistance && guard++ < 100_000)
            {
                if (world.IsSolid(x, y, z))
                {
                    hit = new VoxelRayHit { Voxel = new Int3(x, y, z), Normal = normal, Distance = t };
                    return true;
                }
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    x += stepX; t = tMaxX; tMaxX += tDeltaX; normal = new Int3(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    y += stepY; t = tMaxY; tMaxY += tDeltaY; normal = new Int3(0, -stepY, 0);
                }
                else
                {
                    z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ; normal = new Int3(0, 0, -stepZ);
                }
            }
            return false;
        }
    }
}
