using System;
using System.Threading.Tasks;
using DestroyAMountain.Mountain;
using DestroyAMountain.Player;
using DestroyAMountain.Save;
using DestroyAMountain.World;
using UnityEngine;

namespace DestroyAMountain.Bootstrap
{
    /// <summary>
    /// Autosave + manual save/load. State is captured on the main thread (consistent snapshot),
    /// then serialized and written on a worker thread so saving never hitches the game.
    /// </summary>
    public sealed class SaveController : MonoBehaviour
    {
        private GameSession _session;
        private PlayerController _player;
        private VoxelChunkManager _chunks;
        private SaveFileStore _store;
        private int _slot;
        private float _interval;
        private float _nextAutosave;
        private Task _pending;
        private bool _pendingSilent;

        public string LastError { get; private set; }

        public static string DefaultDirectory => System.IO.Path.Combine(Application.persistentDataPath, "saves");

        public void Initialize(GameSession session, PlayerController player, VoxelChunkManager chunks, SaveFileStore store, int slot, float intervalSeconds)
        {
            _session = session;
            _player = player;
            _chunks = chunks;
            _store = store;
            _slot = slot;
            _interval = Mathf.Max(30f, intervalSeconds);
            _nextAutosave = Time.unscaledTime + _interval;
        }

        public GameSaveData Capture()
        {
            var data = new GameSaveData
            {
                GameVersion = Application.version,
                GameMode = _session.GameMode,
                PlayTimeSeconds = _session.PlayTime,
                Mountain = MountainSnapshotCodec.Capture(_session.World),
                Progression = _session.Progression.Export(),
            };
            foreach (var kv in _session.Stats) data.Stats[kv.Key] = kv.Value;
            if (_player != null)
            {
                var p = _player.transform.position;
                data.Player = new PlayerSaveData
                {
                    X = p.x, Y = p.y, Z = p.z, Yaw = _player.Yaw, Pitch = _player.Pitch,
                    ToolId = _session.CurrentTool.Id, HasPosition = true,
                };
            }
            return data;
        }

        public void SaveNow(bool silent = false)
        {
            if (_session == null || (_pending != null && !_pending.IsCompleted)) return;
            var data = Capture();
            var store = _store;
            int slot = _slot;
            _pendingSilent = silent;
            _pending = Task.Run(() => store.Save(slot, data));
        }

        /// <summary>Blocking save used when quitting.</summary>
        public void SaveBlocking()
        {
            if (_session == null) return;
            try
            {
                _pending?.Wait(5000);
                _store.Save(_slot, Capture());
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] Final save failed: " + e);
            }
        }

        public void LoadNow()
        {
            var result = _store.Load(_slot);
            if (result.Status == SaveLoadStatus.NotFound) return;
            if (result.Data == null)
            {
                _session.Notify(_session.Loc.Format("hud.save_failed", result.Error), NotificationKind.Warning);
                return;
            }
            try
            {
                _session.Scheduler.Clear();
                bool sameMountain = result.Data.Mountain != null && result.Data.Mountain.MountainId == _session.World.Definition.Id &&
                                    result.Data.Mountain.Seed == _session.World.Definition.Seed;
                if (sameMountain) MountainSnapshotCodec.Apply(_session.World, result.Data.Mountain);
                ApplyNonWorld(result.Data, sameMountain);
                _session.Bus.Publish(new MountainReloadedEvent());
                _session.Notify(_session.Loc.Get(result.Status == SaveLoadStatus.RecoveredFromBackup ? "hud.save_recovered" : "hud.loaded"), NotificationKind.Info);
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] Load failed: " + e);
                _session.Notify(_session.Loc.Format("hud.save_failed", e.Message), NotificationKind.Warning);
            }
        }

        /// <summary>
        /// Applies progression, player and stats from a save (the mountain delta is applied separately).
        /// Progression belongs to the save slot and always loads; the player position only when the save is from
        /// this same mountain.
        /// </summary>
        public void ApplyNonWorld(GameSaveData data, bool sameMountain)
        {
            _session.PlayTime = data.PlayTimeSeconds;
            _session.Stats.Clear();
            if (data.Stats != null) foreach (var kv in data.Stats) _session.Stats[kv.Key] = kv.Value;
            _session.Progression.Import(data.Progression);
            _session.SelectBestTool();
            if (data.Player != null)
            {
                if (_session.Progression.OwnsTool(data.Player.ToolId)) _session.SelectTool(data.Player.ToolId);
                if (sameMountain && data.Player.HasPosition && _player != null)
                    _player.Teleport(new Vector3(data.Player.X, data.Player.Y + 0.1f, data.Player.Z), data.Player.Yaw, data.Player.Pitch);
            }
        }

        /// <summary>Seconds since the save was written (for offline progress), or 0 when unknown.</summary>
        public static double SecondsSinceSaved(GameSaveData data)
        {
            if (data == null || string.IsNullOrEmpty(data.SavedUtc)) return 0;
            if (!DateTime.TryParse(data.SavedUtc, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var saved)) return 0;
            double s = (DateTime.UtcNow - saved.ToUniversalTime()).TotalSeconds;
            return s > 0 ? s : 0; // clock moved backwards: no offline progress, never negative
        }

        private void Update()
        {
            if (_session == null) return;
            if (_pending != null && _pending.IsCompleted)
            {
                if (_pending.IsFaulted)
                {
                    LastError = _pending.Exception?.GetBaseException().Message;
                    Debug.LogError("[Save] " + LastError);
                    _session.Notify(_session.Loc.Format("hud.save_failed", LastError), NotificationKind.Warning);
                }
                else if (!_pendingSilent)
                {
                    _session.Notify(_session.Loc.Get("hud.saved"), NotificationKind.Info);
                }
                _pending = null;
            }
            if (Time.unscaledTime >= _nextAutosave)
            {
                _nextAutosave = Time.unscaledTime + _interval;
                SaveNow(silent: true);
            }
        }

        private void OnApplicationQuit() => SaveBlocking();
    }
}
