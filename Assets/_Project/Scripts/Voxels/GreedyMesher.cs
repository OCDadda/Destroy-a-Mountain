using System;
using DestroyAMountain.Core;

namespace DestroyAMountain.Voxels
{
    /// <summary>
    /// Greedy meshing (after Mikola Lysenko): merges coplanar faces of the same material into
    /// maximal rectangles, so a flat wall of 32x32 equal voxels produces 1 quad instead of 1024.
    /// Only faces between a solid voxel and air are emitted (hidden faces are culled).
    ///
    /// Not thread-safe per instance (it owns scratch buffers). Use one instance per thread.
    /// Mesh coordinates are local to the chunk, in voxel units.
    /// </summary>
    public sealed class GreedyMesher
    {
        private const int S = VoxelChunk.Size;
        private const int P = S + 2; // padded size
        private readonly byte[] _padded = new byte[P * P * P];
        private readonly int[] _mask = new int[S * S];

        /// <summary>Width of the material color atlas (texture pixels along U). The atlas has 2 rows: sides and tops.</summary>
        public int AtlasWidth { get; set; } = 32;

        private static int PIndex(int x, int y, int z) => (x + 1) + P * ((y + 1) + P * (z + 1));

        public void Build(VoxelWorld world, VoxelChunk chunk, VoxelMeshData output)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (chunk == null) throw new ArgumentNullException(nameof(chunk));
            output.Clear();
            // A chunk without current solids owns no faces (neighbour faces belong to neighbours).
            if (chunk.DestroyedCount >= chunk.SolidCount) return;
            FillPadded(world, chunk);

            var x = new int[3];
            var q = new int[3];
            var du = new int[3];
            var dv = new int[3];

            for (int d = 0; d < 3; d++)
            {
                int u = (d + 1) % 3;
                int v = (d + 2) % 3;
                q[0] = q[1] = q[2] = 0;
                q[d] = 1;

                for (x[d] = -1; x[d] < S;)
                {
                    int n = 0;
                    for (x[v] = 0; x[v] < S; x[v]++)
                    {
                        for (x[u] = 0; x[u] < S; x[u]++)
                        {
                            byte a = _padded[PIndex(x[0], x[1], x[2])];
                            byte b = _padded[PIndex(x[0] + q[0], x[1] + q[1], x[2] + q[2])];
                            int m = 0;
                            if (a != 0 && b == 0)
                            {
                                if (x[d] >= 0) m = a; // face owned by voxel a (inside chunk), facing +d
                            }
                            else if (a == 0 && b != 0)
                            {
                                if (x[d] + 1 < S) m = -b; // face owned by voxel b, facing -d
                            }
                            _mask[n++] = m;
                        }
                    }

                    x[d]++;

                    n = 0;
                    for (int j = 0; j < S; j++)
                    {
                        for (int i = 0; i < S;)
                        {
                            int c = _mask[n];
                            if (c == 0)
                            {
                                i++;
                                n++;
                                continue;
                            }

                            int w = 1;
                            while (i + w < S && _mask[n + w] == c) w++;

                            int h = 1;
                            bool done = false;
                            while (j + h < S)
                            {
                                for (int k = 0; k < w; k++)
                                {
                                    if (_mask[n + k + h * S] != c)
                                    {
                                        done = true;
                                        break;
                                    }
                                }
                                if (done) break;
                                h++;
                            }

                            x[u] = i;
                            x[v] = j;
                            du[0] = du[1] = du[2] = 0;
                            dv[0] = dv[1] = dv[2] = 0;
                            du[u] = w;
                            dv[v] = h;
                            EmitQuad(output, x, du, dv, d, c > 0 ? 1 : -1, (byte)Math.Abs(c));

                            for (int l = 0; l < h; l++)
                                for (int k = 0; k < w; k++)
                                    _mask[n + k + l * S] = 0;

                            i += w;
                            n += w;
                        }
                    }
                }
            }
        }

        private void FillPadded(VoxelWorld world, VoxelChunk chunk)
        {
            Int3 o = chunk.Origin;
            for (int z = -1; z <= S; z++)
            {
                for (int y = -1; y <= S; y++)
                {
                    for (int x = -1; x <= S; x++)
                    {
                        byte m;
                        if (x >= 0 && y >= 0 && z >= 0 && x < S && y < S && z < S)
                            m = chunk.CurrentMaterial(VoxelChunk.Index(x, y, z));
                        else
                            m = world.CurrentMaterial(o.X + x, o.Y + y, o.Z + z);
                        _padded[PIndex(x, y, z)] = m;
                    }
                }
            }
        }

        private void EmitQuad(VoxelMeshData output, int[] x, int[] du, int[] dv, int axis, int sign, byte material)
        {
            float nx = axis == 0 ? sign : 0f;
            float ny = axis == 1 ? sign : 0f;
            float nz = axis == 2 ? sign : 0f;
            float uvU = (material + 0.5f) / AtlasWidth;
            // Atlas row 0 (v = 0.25) = side/bottom colors, row 1 (v = 0.75) = top colors (e.g. grass on dirt).
            float uvV = axis == 1 && sign > 0 ? 0.75f : 0.25f;

            float p0x = x[0], p0y = x[1], p0z = x[2];
            float p1x = x[0] + du[0], p1y = x[1] + du[1], p1z = x[2] + du[2];
            float p2x = x[0] + du[0] + dv[0], p2y = x[1] + du[1] + dv[1], p2z = x[2] + du[2] + dv[2];
            float p3x = x[0] + dv[0], p3y = x[1] + dv[1], p3z = x[2] + dv[2];

            // Orientation: Unity treats triangle (a,b,c) as front-facing towards cross(b-a, c-a).
            float ex = p1x - p0x, ey = p1y - p0y, ez = p1z - p0z;
            float fx = p2x - p0x, fy = p2y - p0y, fz = p2z - p0z;
            float cx = ey * fz - ez * fy;
            float cy = ez * fx - ex * fz;
            float cz = ex * fy - ey * fx;
            bool flip = cx * nx + cy * ny + cz * nz < 0f;

            int b = output.Vertices.Count;
            output.Vertices.Add(new VoxelVertex(p0x, p0y, p0z, nx, ny, nz, uvU, uvV));
            output.Vertices.Add(new VoxelVertex(p1x, p1y, p1z, nx, ny, nz, uvU, uvV));
            output.Vertices.Add(new VoxelVertex(p2x, p2y, p2z, nx, ny, nz, uvU, uvV));
            output.Vertices.Add(new VoxelVertex(p3x, p3y, p3z, nx, ny, nz, uvU, uvV));

            if (!flip)
            {
                output.Indices.Add(b); output.Indices.Add(b + 1); output.Indices.Add(b + 2);
                output.Indices.Add(b); output.Indices.Add(b + 2); output.Indices.Add(b + 3);
            }
            else
            {
                output.Indices.Add(b); output.Indices.Add(b + 2); output.Indices.Add(b + 1);
                output.Indices.Add(b); output.Indices.Add(b + 3); output.Indices.Add(b + 2);
            }
        }
    }
}
