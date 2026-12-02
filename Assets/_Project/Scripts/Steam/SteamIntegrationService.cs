using UnityEngine;

namespace DestroyAMountain.Steam
{
    /// <summary>
    /// Platform services boundary. The game talks only to this interface, so it runs without Steam
    /// during development. A Steamworks.NET implementation is added in Phase 6
    /// (see STEAM_RELEASE_CHECKLIST.md). No AppID or credentials live in this repository.
    /// </summary>
    public interface IPlatformServices
    {
        bool IsAvailable { get; }
        string PlayerName { get; }
        void UnlockAchievement(string id);
        void SetStat(string id, long value);
        void SetRichPresence(string key, string value);
        /// <summary>Directory used for save files (Steam Cloud syncs it via Auto-Cloud configuration).</summary>
        string SaveDirectory { get; }
    }

    /// <summary>Default implementation used when Steam is not present (editor, DRM-free builds, tests).</summary>
    public sealed class OfflinePlatformServices : IPlatformServices
    {
        private readonly string _saveDirectory;

        public OfflinePlatformServices(string saveDirectory)
        {
            _saveDirectory = saveDirectory;
        }

        public bool IsAvailable => false;
        public string PlayerName => "Player";
        public string SaveDirectory => _saveDirectory;

        public void UnlockAchievement(string id)
        {
            if (Debug.isDebugBuild) Debug.Log("[Platform] (offline) achievement " + id);
        }

        public void SetStat(string id, long value) { }
        public void SetRichPresence(string key, string value) { }
    }
}
