using System;

namespace DestroyAMountain.Settings
{
    /// <summary>Player settings persisted as JSON (JsonUtility) in persistentDataPath/settings.json.</summary>
    [Serializable]
    public sealed class SettingsData
    {
        public int version = 1;
        public string language = "";          // empty = detect from OS
        public float mouseSensitivity = 1f;
        public bool invertY;
        public float fieldOfView = 75f;
        public int targetFps = 60;             // 30, 60, 120, 0 = unlimited
        public bool vsync = true;
        public int particleQuality = 2;        // 0 off, 1 low, 2 high
        public bool cameraShake = true;
        public bool flashes = true;
        public float masterVolume = 0.8f;
        public float musicVolume = 0.6f;
        public float sfxVolume = 0.8f;
        public float externalEventsVolume = 0.8f;
        public int autosaveSeconds = 120;
        public int activeSaveSlot;
        public string startMountain = "training_hill";

        // ---- Streamer: growth above the original mountain (moves to the Streamer Mode panel in Phase 3) ----
        /// <summary>Allow "add blocks" events to grow the mountain above its initial size.</summary>
        public bool allowGrowthAboveInitial;
        /// <summary>Maximum total size as a multiple of the initial mountain (e.g. 2 = up to 2 billion).</summary>
        public float maxGrowthFactor = 2f;
    }
}
