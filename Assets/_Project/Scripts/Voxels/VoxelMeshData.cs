using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DestroyAMountain.Voxels
{
    /// <summary>
    /// Interleaved vertex layout (position, normal, uv). Blittable so the Unity layer can upload it
    /// directly with Mesh.SetVertexBufferData without per-vertex conversion.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct VoxelVertex
    {
        public float Px, Py, Pz;
        public float Nx, Ny, Nz;
        public float U, V;

        public VoxelVertex(float px, float py, float pz, float nx, float ny, float nz, float u, float v)
        {
            Px = px; Py = py; Pz = pz;
            Nx = nx; Ny = ny; Nz = nz;
            U = u; V = v;
        }
    }

    /// <summary>Reusable mesh output buffer (avoid per-rebuild allocations).</summary>
    public sealed class VoxelMeshData
    {
        public readonly List<VoxelVertex> Vertices = new List<VoxelVertex>(4096);
        public readonly List<int> Indices = new List<int>(8192);

        public int QuadCount => Vertices.Count / 4;

        public void Clear()
        {
            Vertices.Clear();
            Indices.Clear();
        }
    }
}
