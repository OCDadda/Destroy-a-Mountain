using System;
using System.Collections.Generic;
using DestroyAMountain.Core;

namespace DestroyAMountain.Voxels
{
    /// <summary>
    /// Dense grid of chunks. Chunks that contain no solid voxel at generation time are null
    /// (they can never become solid because reconstruction only restores original material).
    /// </summary>
    public sealed class VoxelWorld
    {
        public readonly Int3 SizeInChunks;
        public readonly Int3 SizeInVoxels;
        private readonly VoxelChunk[] _chunks;
        private readonly bool[] _dirtyFlags;
        private readonly Queue<int> _dirtyQueue = new Queue<int>();

        public VoxelWorld(Int3 sizeInChunks)
        {
            if (sizeInChunks.X <= 0 || sizeInChunks.Y <= 0 || sizeInChunks.Z <= 0)
                throw new ArgumentOutOfRangeException(nameof(sizeInChunks));
            SizeInChunks = sizeInChunks;
            SizeInVoxels = sizeInChunks * VoxelChunk.Size;
            _chunks = new VoxelChunk[sizeInChunks.X * sizeInChunks.Y * sizeInChunks.Z];
            _dirtyFlags = new bool[_chunks.Length];
        }

        public int ChunkSlotCount => _chunks.Length;

        public int ChunkSlot(int cx, int cy, int cz) => cx + SizeInChunks.X * (cy + SizeInChunks.Y * cz);

        public bool InChunkBounds(int cx, int cy, int cz) =>
            cx >= 0 && cy >= 0 && cz >= 0 && cx < SizeInChunks.X && cy < SizeInChunks.Y && cz < SizeInChunks.Z;

        public bool InVoxelBounds(int x, int y, int z) =>
            x >= 0 && y >= 0 && z >= 0 && x < SizeInVoxels.X && y < SizeInVoxels.Y && z < SizeInVoxels.Z;

        public VoxelChunk GetChunk(int cx, int cy, int cz) => InChunkBounds(cx, cy, cz) ? _chunks[ChunkSlot(cx, cy, cz)] : null;

        public VoxelChunk GetChunkBySlot(int slot) => _chunks[slot];

        public void SetChunk(VoxelChunk chunk)
        {
            var c = chunk.Coord;
            if (!InChunkBounds(c.X, c.Y, c.Z)) throw new ArgumentOutOfRangeException(nameof(chunk));
            _chunks[ChunkSlot(c.X, c.Y, c.Z)] = chunk;
        }

        public void ClearChunk(Int3 c) => _chunks[ChunkSlot(c.X, c.Y, c.Z)] = null;

        public IEnumerable<VoxelChunk> Chunks()
        {
            for (int i = 0; i < _chunks.Length; i++)
                if (_chunks[i] != null) yield return _chunks[i];
        }

        public bool TryLocate(int x, int y, int z, out VoxelChunk chunk, out int index)
        {
            chunk = null;
            index = -1;
            if (!InVoxelBounds(x, y, z)) return false;
            chunk = _chunks[ChunkSlot(x >> VoxelChunk.Shift, y >> VoxelChunk.Shift, z >> VoxelChunk.Shift)];
            if (chunk == null) return false;
            index = VoxelChunk.Index(x & VoxelChunk.Mask, y & VoxelChunk.Mask, z & VoxelChunk.Mask);
            return true;
        }

        public bool IsSolid(int x, int y, int z) => TryLocate(x, y, z, out var c, out int i) && c.IsSolid(i);

        public byte CurrentMaterial(int x, int y, int z) => TryLocate(x, y, z, out var c, out int i) ? c.CurrentMaterial(i) : (byte)0;

        public byte OriginalMaterial(int x, int y, int z) => TryLocate(x, y, z, out var c, out int i) ? c.Materials[i] : (byte)0;

        /// <summary>Highest currently solid voxel in the column, or -1.</summary>
        public int SurfaceHeight(int x, int z)
        {
            for (int y = SizeInVoxels.Y - 1; y >= 0; y--)
                if (IsSolid(x, y, z)) return y;
            return -1;
        }

        // ---------------- Dirty tracking (drives localized re-meshing) ----------------

        public int DirtyCount => _dirtyQueue.Count;

        public void MarkChunkDirty(int cx, int cy, int cz)
        {
            if (!InChunkBounds(cx, cy, cz)) return;
            int slot = ChunkSlot(cx, cy, cz);
            if (_chunks[slot] == null || _dirtyFlags[slot]) return;
            _dirtyFlags[slot] = true;
            _dirtyQueue.Enqueue(slot);
        }

        /// <summary>Marks the chunk containing the voxel, plus neighbours when the voxel sits on a chunk border.</summary>
        public void MarkVoxelDirty(int x, int y, int z)
        {
            int cx = x >> VoxelChunk.Shift, cy = y >> VoxelChunk.Shift, cz = z >> VoxelChunk.Shift;
            MarkChunkDirty(cx, cy, cz);
            int lx = x & VoxelChunk.Mask, ly = y & VoxelChunk.Mask, lz = z & VoxelChunk.Mask;
            if (lx == 0) MarkChunkDirty(cx - 1, cy, cz);
            else if (lx == VoxelChunk.Mask) MarkChunkDirty(cx + 1, cy, cz);
            if (ly == 0) MarkChunkDirty(cx, cy - 1, cz);
            else if (ly == VoxelChunk.Mask) MarkChunkDirty(cx, cy + 1, cz);
            if (lz == 0) MarkChunkDirty(cx, cy, cz - 1);
            else if (lz == VoxelChunk.Mask) MarkChunkDirty(cx, cy, cz + 1);
        }

        public void MarkChunkAndNeighboursDirty(Int3 c)
        {
            MarkChunkDirty(c.X, c.Y, c.Z);
            MarkChunkDirty(c.X - 1, c.Y, c.Z);
            MarkChunkDirty(c.X + 1, c.Y, c.Z);
            MarkChunkDirty(c.X, c.Y - 1, c.Z);
            MarkChunkDirty(c.X, c.Y + 1, c.Z);
            MarkChunkDirty(c.X, c.Y, c.Z - 1);
            MarkChunkDirty(c.X, c.Y, c.Z + 1);
        }

        /// <summary>Dequeues the next dirty chunk; returns false when none remain.</summary>
        public bool TryDequeueDirty(out VoxelChunk chunk)
        {
            while (_dirtyQueue.Count > 0)
            {
                int slot = _dirtyQueue.Dequeue();
                _dirtyFlags[slot] = false;
                chunk = _chunks[slot];
                if (chunk != null) return true;
            }
            chunk = null;
            return false;
        }

        public void MarkAllDirty()
        {
            for (int i = 0; i < _chunks.Length; i++)
            {
                if (_chunks[i] != null && !_dirtyFlags[i])
                {
                    _dirtyFlags[i] = true;
                    _dirtyQueue.Enqueue(i);
                }
            }
        }
    }
}
