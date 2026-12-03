using System;
using System.IO;
using UnityEngine;

namespace DestroyAMountain.Settings
{
    /// <summary>Loads, validates, applies and saves <see cref="SettingsData"/>.</summary>
    public sealed class SettingsManager
    {
        private readonly string _path;

        public SettingsData Data { get; private set; } = new SettingsData();

        public SettingsManager(string directory)
        {
            _path = Path.Combine(directory, "settings.json");
        }

        public void Load()
        {
            try
            {
                if (File.Exists(_path)) Data = JsonUtility.FromJson<SettingsData>(File.ReadAllText(_path)) ?? new SettingsData();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Settings] Could not read settings, using defaults: " + e.Message);
                Data = new SettingsData();
            }
            Sanitize();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Settings] Could not save settings: " + e.Message);
            }
        }

        public void Apply()
        {
            QualitySettings.vSyncCount = Data.vsync ? 1 : 0;
            Application.targetFrameRate = Data.vsync ? -1 : (Data.targetFps <= 0 ? -1 : Data.targetFps);
        }

        private void Sanitize()
        {
            var d = Data;
            d.mouseSensitivity = Mathf.Clamp(d.mouseSensitivity, 0.05f, 10f);
            d.fieldOfView = Mathf.Clamp(d.fieldOfView, 50f, 110f);
            if (d.targetFps != 0) d.targetFps = Mathf.Clamp(d.targetFps, 20, 360);
            d.particleQuality = Mathf.Clamp(d.particleQuality, 0, 2);
            d.autosaveSeconds = Mathf.Clamp(d.autosaveSeconds, 30, 3600);
            d.activeSaveSlot = Mathf.Clamp(d.activeSaveSlot, 0, 9);
            d.maxGrowthFactor = float.IsNaN(d.maxGrowthFactor) ? 2f : Mathf.Clamp(d.maxGrowthFactor, 1f, 100f);
            d.masterVolume = Mathf.Clamp01(d.masterVolume);
            d.musicVolume = Mathf.Clamp01(d.musicVolume);
            d.sfxVolume = Mathf.Clamp01(d.sfxVolume);
            d.externalEventsVolume = Mathf.Clamp01(d.externalEventsVolume);
        }
    }
}
