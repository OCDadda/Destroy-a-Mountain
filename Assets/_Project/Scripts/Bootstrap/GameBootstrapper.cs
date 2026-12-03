using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Integrations;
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
    public enum StartGameMode
    {
        Classic = 0,
        Streamer = 1,
    }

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
    /// Command line: <c>-mountain billion_mountain</c> or <c>-mountain training_hill</c>; <c>-mode streamer</c> or <c>-mode classic</c>.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Content")]
        [Tooltip("Training Hill = follow the campaign (starts on the hill, then the player travels on). " +
                 "Billion Mountain / Custom force that mountain.")]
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
        [Tooltip("Classic: reference balance. Streamer: tuned for lives (viewers' destruction pays, auto-sell, higher income). " +
                 "Each mode has its own save slots.")]
        public StartGameMode gameMode = StartGameMode.Classic;
        /// <summary>Save slots used by Streamer mode start here, so modes never share progress.</summary>
        public const int StreamerSlotOffset = SaveFileStore.ModeSlotOffset;

        private SettingsManager _settings;
        private GameInput _input;
        private GameSession _session;
        private HudController _hud;
        private CameraDirector _cameras;
        private DevPanel _dev;
        private SaveController _saves;
        private VoxelChunkManager _chunks;
        private ShopPanel _shop;
        private StreamerController _streamer;
        private StreamerPanel _streamerPanel;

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
            bool dataUpToDate = materialDatabase != null && materialDatabase.IsUpToDate;
            if (materialDatabase != null && !dataUpToDate)
                Debug.LogWarning("[Bootstrap] Data assets are from an older balance version; using built-in defaults. " +
                                 "Run 'Destroy a Mountain > Setup Project' to refresh them.");
            var catalog = dataUpToDate ? materialDatabase.BuildCatalog() : MaterialCatalog.CreateDefault();
            var rules = ResolveMode();
            var platform = new OfflinePlatformServices(SaveController.DefaultDirectory);
            var store = new SaveFileStore(platform.SaveDirectory);
            int slot = _settings.Data.activeSaveSlot + (rules.Id == GameModeRules.StreamerId ? StreamerSlotOffset : 0);
            bool tryLoad = loadSaveOnStart;

            // ---- Heavy work off the main thread: generation + save delta decoding ----
            var build = Task.Run(() =>
            {
                var world = MountainBuilder.Build(def, catalog);
                var composition = MountainComposition.FromWorld(world, withLayers: false);
                SaveLoadResult save = null;
                bool sameMountain = false;
                if (tryLoad)
                {
                    save = store.Load(slot);
                    if (save.Data?.Mountain != null && save.Data.Mountain.MountainId == def.Id && save.Data.Mountain.Seed == def.Seed)
                    {
                        try
                        {
                            MountainSnapshotCodec.Apply(world, save.Data.Mountain);
                            sameMountain = true;
                        }
                        catch (Exception e)
                        {
                            save = new SaveLoadResult { Status = SaveLoadStatus.Corrupted, Error = e.Message };
                            world = MountainBuilder.Build(def, catalog); // start clean rather than half-applied
                        }
                    }
                    // A save from another mountain still carries the progression (coins, tools, miners): the new
                    // mountain starts untouched and the player keeps their gear.
                }
                return (world, save, sameMountain, composition);
            });
            while (!build.IsCompleted) yield return null;
            if (build.IsFaulted)
            {
                Debug.LogError("[Bootstrap] Mountain generation failed: " + build.Exception);
                _hud.SetLoading("ERROR: " + build.Exception?.GetBaseException().Message);
                yield break;
            }
            var (mountain, saveResult, sameMountain, composition) = build.Result;

            // ---- Session & services ----
            var toolData = new List<ToolDefinitionData>();
            if (dataUpToDate)
                foreach (var t in tools) if (t != null && t.data != null && !string.IsNullOrEmpty(t.data.Id)) toolData.Add(t.data);
            if (toolData.Count == 0) toolData = ToolCatalog.CreateDefault();
            _session = new GameSession(mountain, loc, toolData, def.Seed ^ (ulong)DateTime.UtcNow.Ticks, rules, composition);
            // Growth above the initial size is a Streamer-mode feature (on by default there; the Phase 3 streamer panel
            // will let the streamer turn it off). Classic never exceeds the original mountain.
            _session.Edits.Growth.AllowAboveInitial = rules.AllowGrowthByDefault;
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
                _saves.ApplyNonWorld(saveResult.Data, sameMountain);
                if (saveResult.Status == SaveLoadStatus.RecoveredFromBackup) _session.Notify(loc.Get("hud.save_recovered"), NotificationKind.Warning);
                if (sameMountain) _session.ApplyOfflineProgress(SaveController.SecondsSinceSaved(saveResult.Data));
            }
            else if (saveResult != null && saveResult.Status == SaveLoadStatus.Corrupted)
            {
                _session.Notify(loc.Format("hud.save_failed", saveResult.Error), NotificationKind.Warning);
            }

            _hud.Bind(_session, toolController, _cameras);
            UiEventSystem.Ensure();
            _shop = new GameObject("Shop").AddComponent<ShopPanel>();
            _shop.Build(_session);
            _dev = gameObject.AddComponent<DevPanel>();
            _dev.Initialize(_session, _chunks, _saves);
            if (rules.Id == GameModeRules.StreamerId)
            {
                // Streamer Mode: viewer events, rules, local API and overlay. The config lives next to the settings
                // (not in the save slot) so the streamer's rules survive new games and travelling.
                _streamer = new GameObject("Streamer").AddComponent<StreamerController>();
                _streamer.Initialize(_session, toolController, _cameras, Application.persistentDataPath);
                _streamerPanel = _streamer.gameObject.AddComponent<StreamerPanel>();
                _streamerPanel.Initialize(_streamer, _session);
                _dev.Streamer = _streamer;
            }

            while (!_chunks.IsInitialBuildComplete)
            {
                _hud.SetLoading(loc.Get("hud.loading") + " " + Mathf.RoundToInt(_chunks.InitialProgress * 100f) + "%");
                yield return null;
            }
            _chunks.Loading = false;
            _hud.SetLoading(null);
            Debug.Log("[Bootstrap] Ready: " + def.Id + " mode=" + rules.Id + " voxels=" + mountain.SolidVoxelCount + " units/voxel≈" + mountain.UnitsPerVoxel.ToString("F1") +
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
                default:
                    return _settings.Data.startMountain == MountainPresets.BillionMountain().Id
                        ? MountainPresets.BillionMountain()
                        : MountainPresets.TrainingHill();
            }
        }

        private GameModeRules ResolveMode()
        {
            string arg = CommandLineValue("-mode");
            if (!string.IsNullOrEmpty(arg)) return GameModeRules.ForId(arg);
            return gameMode == StartGameMode.Streamer ? GameModeRules.Streamer() : GameModeRules.Classic();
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

            if (_input.ShopPressed) _shop.Toggle();
            if (_input.TravelPressed) TryTravel();
            if (_input.StreamerPanelPressed)
            {
                if (_streamerPanel != null) _streamerPanel.Toggle();
                else _session.Notify(_session.Loc.Get("streamer.only_streamer_mode"), NotificationKind.Warning);
            }
            if (_input.EmergencyPressed && _streamer != null)
            {
                if (_streamer.Engine.Paused) _streamer.Resume();
                else _streamer.Emergency();
            }

            if (_input.PausePressed)
            {
                if (_shop.IsOpen) _shop.Close();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (Cursor.lockState != CursorLockMode.Locked && _input.FirePressed && !_shop.IsOpen && !IsPointerOverDevPanel() &&
                     (_streamerPanel == null || !_streamerPanel.IsOpen) &&
                     !UiEventSystem.IsPointerOverUi())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (_input.CameraPressed) _cameras.Cycle();
            if (_input.SavePressed) _saves.SaveNow();
            if (_input.LoadPressed) _saves.LoadNow();
            if (_input.DevPressed) _dev.Toggle();
        }

        /// <summary>Id of the mountain that follows the current one in the campaign, or null.</summary>
        private string NextMountainId()
        {
            var current = _session.World.Definition.Id;
            return current == MountainPresets.TrainingHill().Id ? MountainPresets.BillionMountain().Id : null;
        }

        /// <summary>
        /// After completing a mountain: saves (progression carries over), switches the campaign to the next mountain
        /// and reloads the scene. Coins, tools, upgrades and miners come along; the new mountain starts untouched.
        /// </summary>
        private void TryTravel()
        {
            string next = NextMountainId();
            if (next == null || !_session.World.State.IsCompleted) return;
            _saves.SaveBlocking();
            _settings.Data.startMountain = next;
            _settings.Save();
            if (startMountain != StartMountain.TrainingHill)
                Debug.LogWarning("[Bootstrap] The Inspector forces a mountain; set Start Mountain to Training Hill to follow the campaign.");
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex >= 0 ? gameObject.scene.buildIndex : 0);
        }

        private static bool IsPointerOverDevPanel() => GUIUtility.hotControl != 0;

        private void OnDestroy()
        {
            _input?.Dispose();
            _settings?.Save();
        }
    }
}
