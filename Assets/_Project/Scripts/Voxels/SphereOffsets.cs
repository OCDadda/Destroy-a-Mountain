using System;
using System.Collections.Generic;
using DestroyAMountain.Core;

namespace DestroyAMountain.Voxels
{
    /// <summary>
    /// Cached list of integer offsets inside a sphere, sorted by distance (nearest first).
    /// Used by area destruction/reconstruction to visit voxels outward from an impact point
    /// in a resumable way (an operation only needs to remember its cursor into this list).
    /// </summary>
    public static class SphereOffsets
    {
        private static readonly Dictionary<int, Int3[]> Cache = new Dictionary<int, Int3[]>();
        private static readonly object Lock = new object();

        public const int MaxRadius = 64;

        public static Int3[] Get(int radius)
        {
            radius = SafeMath.Clamp(radius, 0, MaxRadius);
            lock (Lock)
            {
                if (Cache.TryGetValue(radius, out var cached)) return cached;
                var list = new List<Int3>();
                int r2 = radius * radius;
                for (int z = -radius; z <= radius; z++)
                    for (int y = -radius; y <= radius; y++)
                        for (int x = -radius; x <= radius; x++)
                        {
                            var o = new Int3(x, y, z);
                            if (o.SqrMagnitude <= r2) list.Add(o);
                        }
                list.Sort((a, b) =>
                {
                    int c = a.SqrMagnitude.CompareTo(b.SqrMagnitude);
                    if (c != 0) return c;
                    // Prefer higher voxels first among equals: carving from the top looks natural.
                    c = b.Y.CompareTo(a.Y);
                    if (c != 0) return c;
                    c = a.X.CompareTo(b.X);
                    return c != 0 ? c : a.Z.CompareTo(b.Z);
                });
                var arr = list.ToArray();
                Cache[radius] = arr;
                return arr;
            }
        }
    }
}
