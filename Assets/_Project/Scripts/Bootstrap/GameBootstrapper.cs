using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mining;
using DestroyAMountain.Mountain;
using DestroyAMountain.Player;
using DestroyAMountain.Save;
using DestroyAMountain.Settings;
using DestroyAMountain.Steam;
using DestroyAMountain.Tools;
using DestroyAMountain.UI;
using DestroyAMountain.World;
using UnityEngine;

namespace DestroyAMountain.Bootstrap
{
    public enum StartMountain
    {
        TrainingHill = 0,
        BillionMountain = 1,
        Custom = 2,
    }

    /// <summary>
    /// Composition root. The only object a scene needs: it builds every system in code, in order,
    /// and wires dependencies explicitly. Mountain generation and save decoding run on a worker
    /// thread; meshing is spread over frames.
    /// Command line: <c>-mountain billion_mountain</c> or <c>-mountain training_hill</c>.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Content")]
        public StartMountain startMountain = StartMountain.TrainingHill;
        public MountainDefinition customMountain;
        public MaterialDatabase materialDatabase;
        public List<ToolDefinition> tools = new List<ToolDefinition>();

        [Header("Materials (created by the setup wizard; runtime fallbacks otherwise)")]
        public Material voxelMaterial;
        public Material particleMaterial;
        public Material lineMaterial;
        public Material skyboxMaterial;

        [Header("Session")]
        public bool loadSaveOnStart = true;
        public string gameMode = "classic";

        private SettingsManager _settings;
        private GameInput _input;
        private GameSession _session;
        private HudController _hud;
        private CameraDirector _cameras;
        private DevPanel _dev;
        private SaveController _saves;
        private VoxelChunkManager _chunks;

        public GameSession Session => _session;

        private IEnumerator Start()
        {
            _settings = new SettingsManager(Application.persistentDataPath);
            _settings.Load();
            _settings.Apply();
            var loc = LocalizationLoader.Load(_settings.Data.language);

            _hud = new GameObject("HUD").AddComponent<HudController>();
            _hud.Build();
            _hud.SetLoading(loc.Get("hud.loading"));

            var def = ResolveMountain();
            var catalog = materialDatabase != null ? materialDatabase.BuildCatalog() : MaterialCatalog.CreateDefault();
            var platform = new OfflinePlatformServices(SaveController.DefaultDirectory);
            var store = new SaveFileStore(platform.SaveDirectory);
            int slot = _settings.Data.activeSaveSlot;
            bool tryLoad = loadSaveOnStart;

            // ---- Heavy work off the main thread: generation + save delta decoding ----
            var build = Task.Run(() =>
            {
                var world = MountainBuilder.Build(def, catalog);
                SaveLoadResult save = null;
                if (tryLoad)
                {
                    save = store.Load(slot);
                    if (save.Data?.Mountain != null && save.Data.Mountain.MountainId == def.Id && save.Data.Mountain.Seed == def.Seed)
                    {
                        try
                        {
                            MountainSnapshotCodec.Apply(world, save.Data.Mountain);
                        }
                        catch (Exception e)
                        {
                            save = new SaveLoadResult { Status = SaveLoadStatus.Corrupted, Error = e.Message };
                            world = MountainBuilder.Build(def, catalog); // start clean rather than half-applied
                        }
                    }
                    else if (save.Data != null)
                    {
                        save = null; // save belongs to another mountain; keep it, start fresh here
                    }
                }
                return (world, save);
            });
            while (!build.IsCompleted) yield return null;
            if (build.IsFaulted)
            {
                Debug.LogError("[Bootstrap] Mountain generation failed: " + build.Exception);
                _hud.SetLoading("ERROR: " + build.Exception?.GetBaseException().Message);
                yield break;
            }
            var (mountain, saveResult) = build.Result;

            // ---- Session & services ----
            var toolData = new List<ToolDefinitionData>();
            foreach (var t in tools) if (t != null && t.data != null && !string.IsNullOrEmpty(t.data.Id)) toolData.Add(t.data);
            if (toolData.Count == 0) toolData = ToolCatalog.CreateDefault();
            _session = new GameSession(mountain, loc, toolData, def.Seed ^ (ulong)DateTime.UtcNow.Ticks) { GameMode = gameMode };
            _session.Edits.Growth.AllowAboveInitial = _settings.Data.allowGrowthAboveInitial;
            _session.Edits.Growth.MaxTotalFactor = _settings.Data.maxGrowthFactor;
            _input = new GameInput();

            // ---- Visuals ----
            var lit = voxelMaterial != null ? voxelMaterial : RuntimeMaterials.Lit();
            var voxelMat = new Material(lit) { name = "VoxelMaterial (instance)" };
            voxelMat.mainTexture = MaterialAtlas.Build(mountain.Materials, materialDatabase);
            voxelMat.color = Color.white;

            var env = new GameObject("Environment").AddComponent<EnvironmentSetup>();
            env.Build(def, lit, skyboxMaterial);

            // ---- Player & cameras ----
            var spawn = new Vector3(def.Width * 0.5f, 0.2f, -6f);
            var playerGo = new GameObject("Player", typeof(CharacterController));
            var player = playerGo.AddComponent<PlayerController>();
            player.Initialize(_input, _settings.Data, spawn, 0f);

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                cam = camGo.GetComponent<Camera>();
            }
            cam.fieldOfView = _settings.Data.fieldOfView;
            if (RenderSettings.skybox == null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = env.skyColor;
            }
            _cameras = cam.gameObject.AddComponent<CameraDirector>();
            _cameras.Initialize(cam, player, def);
            _cameras.ShakeEnabled = _settings.Data.cameraShake;

            // ---- Mining ----
            var effects = new GameObject("ImpactEffects").AddComponent<ImpactEffects>();
            effects.Build(particleMaterial != null ? particleMaterial : RuntimeMaterials.Particles());
            effects.Quality = _settings.Data.particleQuality;
            var highlighter = new GameObject("TargetHighlighter").AddComponent<TargetHighlighter>();
            highlighter.Build(lineMaterial != null ? lineMaterial : RuntimeMaterials.Lines());
            var viewModel = new GameObject("ToolViewModel").AddComponent<ToolViewModel>();
            viewModel.Build(cam.transform, lit);
            var toolController = playerGo.AddComponent<ToolController>();
            toolController.Initialize(_session, _input, _cameras, highlighter, effects, viewModel);

            // ---- Chunks ----
            _chunks = new GameObject("Mountain").AddComponent<VoxelChunkManager>();
            _chunks.Initialize(mountain, voxelMat, player.transform, spawn);
            _chunks.Loading = true;

            // ---- Saves, HUD, dev tools ----
            _saves = gameObject.AddComponent<SaveController>();
            _saves.Initialize(_session, player, _chunks, store, slot, _settings.Data.autosaveSeconds);
            if (saveResult?.Data != null)
            {
                _saves.ApplyNonWorld(saveResult.Data);
                if (saveResult.Status == SaveLoadStatus.RecoveredFromBackup) _session.Notify(loc.Get("hud.save_recovered"), NotificationKind.Warning);
            }
            else if (saveResult != null && saveResult.Status == SaveLoadStatus.Corrupted)
            {
                _session.Notify(loc.Format("hud.save_failed", saveResult.Error), NotificationKind.Warning);
            }

            _hud.Bind(_session, toolController, _cameras);
            _dev = gameObject.AddComponent<DevPanel>();
            _dev.Initialize(_session, _chunks, _saves);

            while (!_chunks.IsInitialBuildComplete)
            {
                _hud.SetLoading(loc.Get("hud.loading") + " " + Mathf.RoundToInt(_chunks.InitialProgress * 100f) + "%");
                yield return null;
            }
            _chunks.Loading = false;
            _hud.SetLoading(null);
            Debug.Log("[Bootstrap] Ready: " + def.Id + " voxels=" + mountain.SolidVoxelCount + " units/voxel≈" + mountain.UnitsPerVoxel.ToString("F1") +
                      " chunkViews=" + _chunks.ViewCount);
        }

        private MountainDefinitionData ResolveMountain()
        {
            string arg = CommandLineValue("-mountain");
            if (arg == "billion_mountain") return MountainPresets.BillionMountain();
            if (arg == "training_hill") return MountainPresets.TrainingHill();
            switch (startMountain)
            {
                case StartMountain.BillionMountain: return MountainPresets.BillionMountain();
                case StartMountain.Custom when customMountain != null: return customMountain.data.Clone();
                default: return MountainPresets.TrainingHill();
            }
        }

        private static string CommandLineValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        private void Update()
        {
            if (_session == null || _input == null) return;
            _session.Tick(Time.deltaTime);

            if (_input.PausePressed)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (Cursor.lockState != CursorLockMode.Locked && _input.FirePressed && !IsPointerOverDevPanel())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (_input.CameraPressed) _cameras.Cycle();
            if (_input.SavePressed) _saves.SaveNow();
            if (_input.LoadPressed) _saves.LoadNow();
            if (_input.DevPressed) _dev.Toggle();
        }

        private static bool IsPointerOverDevPanel() => GUIUtility.hotControl != 0;

        private void OnDestroy()
        {
            _input?.Dispose();
            _settings?.Save();
        }
    }
}
