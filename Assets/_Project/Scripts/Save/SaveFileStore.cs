using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DestroyAMountain.Save
{
    public enum SaveLoadStatus
    {
        Loaded,
        RecoveredFromBackup,
        NotFound,
        Corrupted,
    }

    public sealed class SaveLoadResult
    {
        public SaveLoadStatus Status;
        public GameSaveData Data;
        public string Error;
    }

    /// <summary>
    /// Slot-based local storage with atomic writes:
    ///   1. write slot_N.json.tmp and flush it to disk;
    ///   2. replace slot_N.json, keeping the previous file as slot_N.json.bak.
    /// A crash at any point leaves either the old or the new file intact. Loading falls back to the
    /// backup when the main file fails its checksum. The directory is injectable so Steam Cloud
    /// (or tests) can point it elsewhere.
    /// </summary>
    public sealed class SaveFileStore
    {
        public const int MaxSlots = 10;
        /// <summary>
        /// Each game mode gets its own bank of <see cref="MaxSlots"/> slots, starting at a multiple of this offset
        /// (Classic 0–9, Streamer 100–109), so modes never share progress.
        /// </summary>
        public const int ModeSlotOffset = 100;
        public const int MaxModes = 4;

        public static bool IsValidSlot(int slot) =>
            slot >= 0 && slot < ModeSlotOffset * MaxModes && slot % ModeSlotOffset < MaxSlots;
        private readonly string _directory;
        private readonly SaveMigrator _migrator;

        public SaveFileStore(string directory, SaveMigrator migrator = null)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Save directory required");
            _directory = directory;
            _migrator = migrator ?? SaveMigrator.Default;
        }

        public string Directory => _directory;

        public string PathFor(int slot)
        {
            if (!IsValidSlot(slot)) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(_directory, "slot_" + slot + ".json");
        }

        public bool Exists(int slot) => File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak");

        public IEnumerable<int> ExistingSlots()
        {
            for (int mode = 0; mode < MaxModes; mode++)
                for (int i = 0; i < MaxSlots; i++)
                    if (Exists(mode * ModeSlotOffset + i)) yield return mode * ModeSlotOffset + i;
        }

        public void Save(int slot, GameSaveData data)
        {
            System.IO.Directory.CreateDirectory(_directory);
            string path = PathFor(slot);
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            data.SavedUtc = DateTime.UtcNow.ToString("o");
            if (string.IsNullOrEmpty(data.CreatedUtc)) data.CreatedUtc = data.SavedUtc;
            string content = SaveSerializer.Serialize(data);

            var bytes = new UTF8Encoding(false).GetBytes(content);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }

            if (File.Exists(path))
            {
                File.Replace(tmp, path, bak, true);
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public SaveLoadResult Load(int slot)
        {
            string path = PathFor(slot);
            string bak = path + ".bak";
            if (!File.Exists(path) && !File.Exists(bak)) return new SaveLoadResult { Status = SaveLoadStatus.NotFound };

            string mainError = null;
            if (File.Exists(path))
            {
                try
                {
                    return new SaveLoadResult { Status = SaveLoadStatus.Loaded, Data = SaveSerializer.Deserialize(File.ReadAllText(path, Encoding.UTF8), _migrator) };
                }
                catch (Exception e) when (e is InvalidDataException || e is IOException || e is Newtonsoft.Json.JsonException)
                {
                    mainError = e.Message;
                }
            }

            if (File.Exists(bak))
            {
                try
                {
                    var data = SaveSerializer.Deserialize(File.ReadAllText(bak, Encoding.UTF8), _migrator);
                    return new SaveLoadResult { Status = SaveLoadStatus.RecoveredFromBackup, Data = data, Error = mainError };
                }
                catch (Exception e) when (e is InvalidDataException || e is IOException || e is Newtonsoft.Json.JsonException)
                {
                    return new SaveLoadResult { Status = SaveLoadStatus.Corrupted, Error = (mainError ?? "main missing") + "; backup: " + e.Message };
                }
            }
            return new SaveLoadResult { Status = SaveLoadStatus.Corrupted, Error = mainError };
        }

        public void Delete(int slot)
        {
            string path = PathFor(slot);
            foreach (var p in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(p)) File.Delete(p);
        }
    }
}
