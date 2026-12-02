using System;
using System.Collections.Generic;
using DestroyAMountain.Mountain;

namespace DestroyAMountain.Save
{
    /// <summary>
    /// Root of a save file. Versioned: <see cref="FormatVersion"/> is bumped on every breaking change
    /// and <see cref="SaveMigrator"/> upgrades older files step by step.
    /// The voxel grid is never stored - only the mountain seed + per-chunk deltas (see MountainSnapshot).
    /// </summary>
    [Serializable]
    public sealed class GameSaveData
    {
        public const int CurrentFormatVersion = 1;

        public int FormatVersion = CurrentFormatVersion;
        public string GameVersion = "0.1.0";
        public string CreatedUtc;
        public string SavedUtc;
        public string GameMode = "classic";
        public double PlayTimeSeconds;
        public MountainSnapshot Mountain;
        public PlayerSaveData Player = new PlayerSaveData();
        /// <summary>Free-form numeric statistics (hits, voxels destroyed...).</summary>
        public Dictionary<string, long> Stats = new Dictionary<string, long>();
    }

    [Serializable]
    public sealed class PlayerSaveData
    {
        public float X, Y, Z;
        public float Yaw, Pitch;
        public string ToolId = "wooden_pickaxe";
        public bool HasPosition;
    }
}
