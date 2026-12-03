using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using DestroyAMountain.Core;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Mountain
{
    /// <summary>Serializable (JSON-friendly) snapshot of a mountain's mutable state.</summary>
    [Serializable]
    public sealed class MountainSnapshot
    {
        public string MountainId;
        public ulong Seed;
        public long InitialUnits;
        public long RemainingUnits;
        public long TotalDestroyed;
        public long TotalRestored;
        public long[] DestroyedBySource;
        public long[] RestoredBySource;
        /// <summary>Only modified chunks are stored. Never the full voxel grid.</summary>
        public List<ChunkDelta> Chunks = new List<ChunkDelta>();
    }

    [Serializable]
    public sealed class ChunkDelta
    {
        public int X, Y, Z;
        /// <summary>Deflate-compressed binary payload (base64) of destroyed bitset + partial damage.</summary>
        public string Data;
    }

    /// <summary>
    /// Captures and applies mountain state. The original mountain is always regenerated from its seed;
    /// only the delta (destroyed bits + partial damage) is persisted, compressed per chunk.
    /// </summary>
    public static class MountainSnapshotCodec
    {
        /// <summary>v1: destroyed bits + partial damage. v2: + growth (added) voxels. v1 is still readable.</summary>
        private const byte PayloadVersion = 2;

        public static MountainSnapshot Capture(MountainWorld world)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            var s = world.State;
            var snap = new MountainSnapshot
            {
                MountainId = world.Definition.Id,
                Seed = world.Definition.Seed,
                InitialUnits = s.InitialUnits,
                RemainingUnits = s.RemainingUnits,
                TotalDestroyed = s.TotalDestroyed,
                TotalRestored = s.TotalRestored,
                DestroyedBySource = s.CopyDestroyedBySource(),
                RestoredBySource = s.CopyRestoredBySource(),
            };
            foreach (var chunk in world.Voxels.Chunks())
            {
                if (!chunk.IsModified) continue;
                snap.Chunks.Add(new ChunkDelta
                {
                    X = chunk.Coord.X, Y = chunk.Coord.Y, Z = chunk.Coord.Z,
                    Data = Convert.ToBase64String(EncodeChunk(chunk)),
                });
            }
            return snap;
        }

        /// <summary>
        /// Applies a snapshot to a freshly built world of the same mountain/seed.
        /// Throws <see cref="InvalidDataException"/> when the snapshot does not match or is inconsistent.
        /// </summary>
        public static void Apply(MountainWorld world, MountainSnapshot snap)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (snap == null) throw new ArgumentNullException(nameof(snap));
            if (snap.MountainId != world.Definition.Id || snap.Seed != world.Definition.Seed)
                throw new InvalidDataException("Snapshot belongs to another mountain");
            if (snap.InitialUnits != world.State.InitialUnits)
                throw new InvalidDataException("Snapshot initial units mismatch (mountain definition changed?)");

            foreach (var c in world.Voxels.Chunks()) c.ResetToOriginal();
            if (snap.Chunks != null)
            {
                foreach (var delta in snap.Chunks)
                {
                    if (!world.Voxels.InChunkBounds(delta.X, delta.Y, delta.Z))
                        throw new InvalidDataException("Snapshot references a chunk outside the mountain");
                    // Chunks above the original mountain exist only when the mountain grew.
                    var chunk = world.EnsureChunk(delta.X, delta.Y, delta.Z);
                    DecodeChunk(chunk, Convert.FromBase64String(delta.Data ?? string.Empty));
                }
            }

            long voxelRemaining = 0;
            foreach (var c in world.Voxels.Chunks()) voxelRemaining += c.RemainingUnits;
            if (voxelRemaining != snap.RemainingUnits)
                throw new InvalidDataException("Snapshot counters (" + snap.RemainingUnits + ") do not match voxel data (" + voxelRemaining + ")");

            // Keep the counter equation valid even if older saves had inconsistent cumulative stats.
            long destroyed = snap.TotalDestroyed;
            long restored = snap.TotalRestored;
            if (snap.InitialUnits - destroyed + restored != snap.RemainingUnits)
                restored = snap.RemainingUnits - snap.InitialUnits + destroyed;

            world.State.LoadCounters(snap.RemainingUnits, destroyed, restored, snap.DestroyedBySource, snap.RestoredBySource);
            world.Voxels.MarkAllDirty();
        }

        private static byte[] EncodeChunk(VoxelChunk chunk)
        {
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, CompressionLevel.Fastest, true))
                using (var w = new BinaryWriter(deflate))
                {
                    w.Write(PayloadVersion);
                    var bits = chunk.ExportDestroyedBits();
                    w.Write(bits != null);
                    if (bits != null) foreach (var word in bits) w.Write(word);
                    var partial = new List<KeyValuePair<int, int>>(chunk.ExportPartial());
                    w.Write(partial.Count);
                    foreach (var kv in partial)
                    {
                        w.Write(kv.Key);
                        w.Write(kv.Value);
                    }
                    var added = new List<KeyValuePair<int, byte>>(chunk.ExportAdded());
                    w.Write(added.Count);
                    foreach (var kv in added)
                    {
                        w.Write(kv.Key);
                        w.Write(kv.Value);
                    }
                }
                return ms.ToArray();
            }
        }

        private static void DecodeChunk(VoxelChunk chunk, byte[] data)
        {
            try
            {
                using (var ms = new MemoryStream(data))
                using (var deflate = new DeflateStream(ms, CompressionMode.Decompress))
                using (var r = new BinaryReader(deflate))
                {
                    byte version = r.ReadByte();
                    if (version < 1 || version > PayloadVersion) throw new InvalidDataException("Unsupported chunk payload version " + version);
                    ulong[] bits = null;
                    if (r.ReadBoolean())
                    {
                        bits = new ulong[VoxelChunk.Volume / 64];
                        for (int i = 0; i < bits.Length; i++) bits[i] = r.ReadUInt64();
                    }
                    int count = r.ReadInt32();
                    if (count < 0 || count > VoxelChunk.Volume) throw new InvalidDataException("Invalid partial count");
                    var partial = new List<KeyValuePair<int, int>>(count);
                    for (int i = 0; i < count; i++) partial.Add(new KeyValuePair<int, int>(r.ReadInt32(), r.ReadInt32()));
                    List<KeyValuePair<int, byte>> added = null;
                    if (version >= 2)
                    {
                        int addedCount = r.ReadInt32();
                        if (addedCount < 0 || addedCount > VoxelChunk.Volume) throw new InvalidDataException("Invalid added count");
                        added = new List<KeyValuePair<int, byte>>(addedCount);
                        for (int i = 0; i < addedCount; i++) added.Add(new KeyValuePair<int, byte>(r.ReadInt32(), r.ReadByte()));
                    }
                    chunk.ImportDelta(bits, partial, added);
                }
            }
            catch (FormatException e)
            {
                throw new InvalidDataException("Invalid chunk payload: " + e.Message, e);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("Truncated chunk payload", e);
            }
        }
    }
}
