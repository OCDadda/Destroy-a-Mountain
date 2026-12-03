using DestroyAMountain.Bootstrap;
using DestroyAMountain.Mountain;
using DestroyAMountain.World;
using UnityEngine;

namespace DestroyAMountain.UI
{
    /// <summary>
    /// Developer panel (F1). Compiled only in the Editor and development builds, so commercial
    /// builds never ship admin tools. Uses IMGUI on purpose: zero setup, zero prefabs.
    /// </summary>
    public sealed class DevPanel : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GameSession _session;
        private VoxelChunkManager _chunks;
        private SaveController _saves;
        private bool _open;
        private string _consistency = "";
        private float _fps;
        private Rect _rect = new Rect(20, 20, 380, 660);

        /// <summary>Set in Streamer mode: the "viewer" button then goes through the real rule engine.</summary>
        public Integrations.StreamerController Streamer { get; set; }

        public void Initialize(GameSession session, VoxelChunkManager chunks, SaveController saves)
        {
            _session = session;
            _chunks = chunks;
            _saves = saves;
        }

        public void Toggle()
        {
            _open = !_open;
            if (_open) Cursor.lockState = CursorLockMode.None;
            Cursor.visible = _open || Cursor.lockState != CursorLockMode.Locked;
        }

        private void Update()
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.05f);
        }

        private void OnGUI()
        {
            if (!_open || _session == null) return;
            _rect = GUILayout.Window(91821, _rect, Draw, _session.Loc.Get("dev.title"));
        }

        private void Draw(int id)
        {
            var s = _session.World.State;
            var nf = _session.Loc.Numbers;
            GUILayout.Label("FPS: " + _fps.ToString("F0") + "   Mem: " + (System.GC.GetTotalMemory(false) / (1024 * 1024)) + " MB");
            GUILayout.Label("Remaining: " + nf.Grouped(s.RemainingUnits) + " / " + nf.Grouped(s.InitialUnits));
            GUILayout.Label("Voxels: " + nf.Grouped(_session.World.SolidVoxelCount) + "  units/voxel ≈ " + _session.World.UnitsPerVoxel.ToString("F1"));
            GUILayout.Label("Ops queued: " + _session.Scheduler.Count + "  (-" + nf.Grouped(_session.Scheduler.PendingRemoveUnits) +
                            " / +" + nf.Grouped(_session.Scheduler.PendingRestoreUnits) + ")");
            GUILayout.Label("Chunk views: " + _chunks.ViewCount + "  dirty: " + _chunks.PendingDirty);
            var prog = _session.Progression;
            GUILayout.Label("Mode: " + _session.Rules.Id + "  Coins: " + nf.Compact(prog.Coins) + "  Auto: " + nf.Compact(prog.AutomationDps) + " dps");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1K $")) prog.AddCoins(1_000);
            if (GUILayout.Button("+1M $")) prog.AddCoins(1_000_000);
            if (GUILayout.Button("+1B $")) prog.AddCoins(1_000_000_000);
            if (GUILayout.Button("Reset prog.")) { prog.ResetToStart(); _session.SelectBestTool(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Viewer destroys 10K (External source)")) Viewer(10_000);
            if (Streamer != null && GUILayout.Button("Simulated gift (rules, value 10)")) Streamer.Inject(Streamer.Simulator.Gift(10));

            GUILayout.Space(6);
            GUILayout.Label("Destroy (random surface)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1K")) Remove(1_000);
            if (GUILayout.Button("50K")) Remove(50_000);
            if (GUILayout.Button("1M")) Remove(1_000_000);
            if (GUILayout.Button("5M laser")) Remove(5_000_000, 40);
            GUILayout.EndHorizontal();

            GUILayout.Label("Rebuild");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+2K")) Restore(2_000);
            if (GUILayout.Button("+100K")) Restore(100_000);
            if (GUILayout.Button("+10%")) { _session.Edits.RestoreFraction(0.10, MiningSource.Debug); Announce("event.added_blocks", "DEV", (long)(s.InitialUnits * 0.1)); }
            if (GUILayout.Button("Reset")) { _session.Edits.ResetMountain(MiningSource.Debug); _session.Notify(_session.Loc.Get("event.mountain_reset"), NotificationKind.Event); }
            GUILayout.EndHorizontal();

            var growth = _session.Edits.Growth;
            GUILayout.BeginHorizontal();
            growth.AllowAboveInitial = GUILayout.Toggle(growth.AllowAboveInitial, "Allow growth > initial");
            GUILayout.Label("max x" + growth.MaxTotalFactor.ToString("F1"));
            if (GUILayout.Button("-", GUILayout.Width(24))) growth.MaxTotalFactor = System.Math.Max(1.0, growth.MaxTotalFactor - 0.5);
            if (GUILayout.Button("+", GUILayout.Width(24))) growth.MaxTotalFactor = System.Math.Min(100.0, growth.MaxTotalFactor + 0.5);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add 100K")) Add(100_000);
            if (GUILayout.Button("Add 10M")) Add(10_000_000);
            if (GUILayout.Button("Add 100M")) Add(100_000_000);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (GUILayout.Button("Unlock all tools")) _session.Progression.GrantAllTools();
            if (GUILayout.Button("Check consistency (slow)"))
            {
                _consistency = _session.World.ValidateConsistency(out string err, deep: true)
                    ? _session.Loc.Get("dev.consistency_ok")
                    : _session.Loc.Format("dev.consistency_fail", err);
            }
            if (!string.IsNullOrEmpty(_consistency)) GUILayout.Label(_consistency);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save now")) _saves.SaveNow();
            if (GUILayout.Button("Load")) _saves.LoadNow();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Cycle language"))
            {
                var langs = DestroyAMountain.Localization.Localizer.SupportedLanguages;
                int i = System.Array.IndexOf(langs, _session.Loc.Language);
                _session.Loc.SetLanguage(langs[(i + 1) % langs.Length]);
            }
            GUI.DragWindow();
        }

        /// <summary>Simulates a viewer gift (Phase 3 will route real events here): pays the streamer in Streamer mode.</summary>
        private void Viewer(long units)
        {
            if (_session.Edits.RemoveAnywhere(units, MiningSource.External) != null)
                Announce("event.destroyed_blocks", "Viewer", units);
        }

        private void Remove(long units, int radius = -1)
        {
            if (_session.Edits.RemoveAnywhere(units, MiningSource.Debug, radius) != null)
                Announce("event.destroyed_blocks", "DEV", units);
        }

        /// <summary>"Add blocks" as a viewer event would do it: rebuild first, then grow if allowed.</summary>
        private void Add(long units)
        {
            if (_session.Edits.AddUnits(units, MiningSource.Debug) != null)
                Announce("event.added_blocks", "DEV", units);
        }

        private void Restore(long units)
        {
            if (_session.Edits.RestoreAnywhere(units, MiningSource.Debug) != null)
                Announce("event.added_blocks", "DEV", units);
        }

        private void Announce(string key, string who, long units) =>
            _session.Notify(_session.Loc.Format(key, who, _session.Loc.Numbers.Grouped(units)), NotificationKind.Event);
#else
        public Integrations.StreamerController Streamer { get; set; }
        public void Initialize(GameSession session, VoxelChunkManager chunks, SaveController saves) { }
        public void Toggle() { }
#endif
    }
}
