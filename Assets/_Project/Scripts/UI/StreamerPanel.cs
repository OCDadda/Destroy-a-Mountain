using System;
using System.Collections.Generic;
using System.Globalization;
using DestroyAMountain.Bootstrap;
using DestroyAMountain.Integrations;
using DestroyAMountain.Localization;
using DestroyAMountain.Streamer;
using UnityEngine;

namespace DestroyAMountain.UI
{
    /// <summary>
    /// Streamer control panel (F2): status and emergency stop, rules editor, presets, safety settings, local API and
    /// overlay, event simulator, viewer ranking and action log. IMGUI on purpose for now (functional tool; the
    /// commercial UI pass is Phase 4). Ships in release builds: it is the streamer's control room, not a debug tool.
    /// Rule edits are made on a working copy and only take effect on "Apply".
    /// </summary>
    public sealed class StreamerPanel : MonoBehaviour
    {
        private enum Tab { Status, Rules, Settings, Test, Viewers }

        private StreamerController _streamer;
        private GameSession _session;
        private bool _open;
        private Tab _tab;
        private Rect _rect = new Rect(60, 40, 720, 640);
        private Vector2 _scroll;
        private StreamerConfig _draft;
        private bool _dirty;
        private bool _showToken;
        private bool _confirmReset;
        private readonly Dictionary<string, string> _buffers = new Dictionary<string, string>();
        private GUIStyle _danger, _wrap, _title;

        public bool IsOpen => _open;

        public void Initialize(StreamerController streamer, GameSession session)
        {
            _streamer = streamer;
            _session = session;
        }

        private Localizer Loc => _session.Loc;
        private string L(string key) => Loc.Get(key);

        public void Toggle()
        {
            _open = !_open;
            if (_open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                ResetDraft();
            }
        }

        private void ResetDraft()
        {
            _draft = _streamer.Config.Clone();
            _dirty = false;
            _buffers.Clear();
        }

        private void OnGUI()
        {
            if (!_open || _streamer == null) return;
            EnsureStyles();
            _rect.width = Mathf.Min(720, Screen.width - 20);
            _rect.height = Mathf.Min(640, Screen.height - 20);
            _rect = GUILayout.Window(77311, _rect, Draw, L("streamer.title"));
        }

        private void EnsureStyles()
        {
            if (_danger != null) return;
            _danger = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, fontSize = 14 };
            _danger.normal.textColor = new Color(1f, 0.45f, 0.4f);
            _danger.hover.textColor = new Color(1f, 0.6f, 0.55f);
            _wrap = new GUIStyle(GUI.skin.label) { wordWrap = true };
            _title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        }

        private void Draw(int id)
        {
            var engine = _streamer.Engine;
            GUILayout.BeginHorizontal();
            if (!engine.Paused)
            {
                if (GUILayout.Button(L("streamer.emergency"), _danger, GUILayout.Height(30))) _streamer.Emergency();
            }
            else if (GUILayout.Button(L("streamer.resume"), GUILayout.Height(30))) _streamer.Resume();
            if (GUILayout.Button(L("streamer.close"), GUILayout.Width(90), GUILayout.Height(30))) _open = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(engine.Paused ? L("streamer.state.paused") : L("streamer.state.live"), _title);

            GUILayout.BeginHorizontal();
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
                if (GUILayout.Toggle(_tab == t, L("streamer.tab." + t.ToString().ToLowerInvariant()), GUI.skin.button)) _tab = t;
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case Tab.Status: DrawStatus(); break;
                case Tab.Rules: DrawRules(); break;
                case Tab.Settings: DrawSettings(); break;
                case Tab.Test: DrawTest(); break;
                case Tab.Viewers: DrawViewers(); break;
            }
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(_streamer.LastMessage)) GUILayout.Label(_streamer.LastMessage, _wrap);
            GUI.DragWindow();
        }

        // ------------------------------------------------------------------ status

        private void DrawStatus()
        {
            var e = _streamer.Engine;
            var nf = Loc.Numbers;
            GUILayout.Label(Loc.Format("streamer.status.events", nf.Grouped(e.EventsProcessed), nf.Grouped(_streamer.Queue.Count),
                nf.Grouped(_streamer.Queue.Dropped), nf.Grouped(_streamer.Dedup.DuplicatesDropped)));
            GUILayout.Label(Loc.Format("streamer.status.actions", nf.Grouped(e.ActionsExecuted), nf.Grouped(e.ActionsRejected),
                nf.Grouped(e.Merged), nf.Grouped(e.CooldownSkips)));
            GUILayout.Label(Loc.Format("streamer.status.units", nf.Grouped(e.UnitsDestroyedByViewers), nf.Grouped(e.UnitsAddedByViewers)));
            double now = StreamerController.Now;
            var buffs = _streamer.Context.Buffs;
            GUILayout.Label(Loc.Format("streamer.status.buffs",
                _session.Progression.ToolDamageBoost.ToString("0.##"), (int)buffs.Remaining(BuffKind.ToolDamage, now),
                _session.Progression.AutomationBoost.ToString("0.##"), (int)buffs.Remaining(BuffKind.Automation, now)));

            GUILayout.Space(8);
            GUILayout.Label(L("streamer.api.title"), _title);
            var api = _streamer.Api;
            bool running = api != null && api.IsRunning;
            GUILayout.Label(running ? Loc.Format("streamer.api.running", api.BaseUrl, nf.Grouped(api.Requests), nf.Grouped(api.Rejected))
                : L("streamer.api.stopped"));
            GUILayout.BeginHorizontal();
            if (!running && GUILayout.Button(L("streamer.api.start"))) _streamer.StartApi();
            if (running && GUILayout.Button(L("streamer.api.stop"))) _streamer.StopApi();
            if (GUILayout.Button(L("streamer.api.new_token"))) _streamer.RegenerateToken();
            GUILayout.EndHorizontal();
            string token = _streamer.Config.ApiToken ?? "";
            GUILayout.BeginHorizontal();
            GUILayout.Label(L("streamer.api.token") + " " + (_showToken ? token : new string('•', Math.Min(12, token.Length))));
            if (GUILayout.Button(_showToken ? L("streamer.hide") : L("streamer.show"), GUILayout.Width(80))) _showToken = !_showToken;
            if (GUILayout.Button(L("streamer.copy"), GUILayout.Width(80))) GUIUtility.systemCopyBuffer = token;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(L("streamer.api.overlay"));
            if (GUILayout.Button(L("streamer.copy_overlay"), GUILayout.Width(200))) GUIUtility.systemCopyBuffer = _streamer.OverlayUrl;
            GUILayout.EndHorizontal();
            GUILayout.Label(L("streamer.api.help"), _wrap);

            GUILayout.Space(8);
            GUILayout.Label(L("streamer.log.title"), _title);
            var log = _streamer.Engine.Log;
            for (int i = log.Count - 1; i >= Math.Max(0, log.Count - 15); i--)
            {
                var l = log[i];
                string what = L("action." + l.ActionId.ToLowerInvariant());
                GUILayout.Label((l.Executed ? "✔ " : "✖ ") + l.Viewer + " → " + what + " " + FormatAmount(l.Amount) +
                                (l.Units > 0 ? " (" + nf.Grouped(l.Units) + ")" : "") + (l.Executed ? "" : " — " + l.Reason));
            }
        }

        // ------------------------------------------------------------------ rules

        private void DrawRules()
        {
            GUILayout.Label(L("streamer.presets"), _title);
            GUILayout.BeginHorizontal();
            foreach (var p in RulePresets.All)
            {
                if (GUILayout.Button(L("streamer.preset." + p)))
                {
                    _streamer.ApplyPreset(p);
                    ResetDraft();
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(Loc.Format("streamer.preset.current", L("streamer.preset." + _streamer.Config.Preset)));
            GUILayout.Label(L("streamer.rules.help"), _wrap);

            GUILayout.BeginHorizontal();
            GUI.enabled = _dirty;
            if (GUILayout.Button(L("streamer.apply"), GUILayout.Height(26)))
            {
                _draft.Preset = RulePresets.Custom;
                _streamer.ApplyConfig(_draft.Clone());
                ResetDraft();
            }
            if (GUILayout.Button(L("streamer.discard"), GUILayout.Height(26))) ResetDraft();
            GUI.enabled = true;
            if (GUILayout.Button(L("streamer.rules.add"), GUILayout.Height(26)))
            {
                var ids = new HashSet<string>();
                foreach (var r in _draft.Rules) ids.Add(r.Id);
                _draft.Rules.Add(new StreamerRule
                {
                    Id = StreamerConfigValidator.NewRuleId(ids),
                    Name = "new",
                    Trigger = StreamerEventType.Gift,
                    Action = DestroyBlocksAction.ActionId,
                    Amount = 1000,
                });
                _dirty = true;
            }
            GUILayout.EndHorizontal();
            if (_dirty) GUILayout.Label(L("streamer.rules.unsaved"), _title);

            for (int i = 0; i < _draft.Rules.Count; i++)
            {
                if (DrawRule(_draft.Rules[i], i)) break; // list changed
            }
        }

        /// <summary>Returns true when the rule list was modified (delete/duplicate/move).</summary>
        private bool DrawRule(StreamerRule r, int index)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.BeginHorizontal();
            bool en = GUILayout.Toggle(r.Enabled, "", GUILayout.Width(20));
            if (en != r.Enabled) { r.Enabled = en; _dirty = true; }
            GUILayout.Label(L("streamer.when"), GUILayout.Width(50));
            if (GUILayout.Button(L("streamer.trigger." + r.Trigger.ToString().ToLowerInvariant()), GUILayout.Width(110)))
            {
                r.Trigger = (StreamerEventType)(((int)r.Trigger + 1) % Enum.GetValues(typeof(StreamerEventType)).Length);
                _dirty = true;
            }
            GUILayout.Label(L("streamer.do"), GUILayout.Width(40));
            if (GUILayout.Button("◀", GUILayout.Width(26))) CycleAction(r, -1);
            _streamer.Registry.TryGet(r.Action, out var action);
            GUILayout.Label(action != null ? L(action.NameKey) : r.Action, _title, GUILayout.Width(170));
            if (GUILayout.Button("▶", GUILayout.Width(26))) CycleAction(r, 1);
            GUILayout.FlexibleSpace();
            bool changed = false;
            if (GUILayout.Button("▲", GUILayout.Width(26)) && index > 0) { Swap(index, index - 1); changed = true; }
            if (GUILayout.Button("▼", GUILayout.Width(26)) && index < _draft.Rules.Count - 1) { Swap(index, index + 1); changed = true; }
            if (GUILayout.Button(L("streamer.duplicate"), GUILayout.Width(80)))
            {
                var copy = r.Clone();
                var ids = new HashSet<string>();
                foreach (var x in _draft.Rules) ids.Add(x.Id);
                copy.Id = StreamerConfigValidator.NewRuleId(ids);
                _draft.Rules.Insert(index + 1, copy);
                changed = true;
            }
            if (GUILayout.Button("✖", _danger, GUILayout.Width(28))) { _draft.Rules.RemoveAt(index); changed = true; }
            GUILayout.EndHorizontal();
            if (changed)
            {
                _dirty = true;
                GUILayout.EndVertical();
                return true;
            }

            GUILayout.BeginHorizontal();
            if (r.Trigger == StreamerEventType.Comment || r.Trigger == StreamerEventType.Gift)
                r.Match = TextField(r.Id + ".match", L(r.Trigger == StreamerEventType.Comment ? "streamer.field.command" : "streamer.field.gift"), r.Match, 90);
            if (r.Trigger == StreamerEventType.Gift)
            {
                r.MinValue = NumberField(r.Id + ".min", L("streamer.field.min_value"), r.MinValue, 60);
                r.MaxValue = NumberField(r.Id + ".max", L("streamer.field.max_value"), r.MaxValue, 60);
            }
            if (r.Trigger == StreamerEventType.Like) r.Every = (int)NumberField(r.Id + ".every", L("streamer.field.every"), r.Every, 60);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string unit = action != null ? L(action.AmountUnitKey) : "";
            r.Amount = NumberField(r.Id + ".amount", L("streamer.field.amount") + " (" + unit + ")", r.Amount, 90);
            if (action != null && action.Scalable)
            {
                if (GUILayout.Button(L("streamer.scaling." + r.Scaling.ToString().ToLowerInvariant()), GUILayout.Width(150)))
                {
                    r.Scaling = (AmountScaling)(((int)r.Scaling + 1) % 3);
                    _dirty = true;
                }
                r.MaxAmount = NumberField(r.Id + ".maxamt", L("streamer.field.max_amount"), r.MaxAmount, 90);
            }
            if (action != null && action.UsesDuration)
                r.DurationSeconds = NumberField(r.Id + ".dur", L("streamer.field.duration"), r.DurationSeconds, 50);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            r.CooldownSeconds = NumberField(r.Id + ".cd", L("streamer.field.cooldown"), r.CooldownSeconds, 50);
            r.UserCooldownSeconds = NumberField(r.Id + ".ucd", L("streamer.field.user_cooldown"), r.UserCooldownSeconds, 50);
            r.MaxPerMinute = (int)NumberField(r.Id + ".pm", L("streamer.field.per_minute"), r.MaxPerMinute, 50);
            r.Priority = (int)NumberField(r.Id + ".prio", L("streamer.field.priority"), r.Priority, 40);
            GUILayout.EndHorizontal();
            if (action != null && action.RequiresConfirmation && !_draft.AllowFullReset)
                GUILayout.Label(L("streamer.rules.reset_disabled"), _wrap);
            GUILayout.EndVertical();
            return false;
        }

        private void Swap(int a, int b)
        {
            var t = _draft.Rules[a];
            _draft.Rules[a] = _draft.Rules[b];
            _draft.Rules[b] = t;
        }

        private void CycleAction(StreamerRule r, int dir)
        {
            var all = _streamer.Registry.All;
            int i = 0;
            for (int k = 0; k < all.Count; k++) if (string.Equals(all[k].Id, r.Action, StringComparison.OrdinalIgnoreCase)) i = k;
            var next = all[((i + dir) % all.Count + all.Count) % all.Count];
            r.Action = next.Id;
            r.Amount = next.DefaultAmount;
            if (!next.Scalable) r.Scaling = AmountScaling.Fixed;
            r.DurationSeconds = next.UsesDuration ? next.DefaultDuration : 0;
            _buffers.Remove(r.Id + ".amount");
            _buffers.Remove(r.Id + ".dur");
            _dirty = true;
        }

        // ------------------------------------------------------------------ settings

        private void DrawSettings()
        {
            GUILayout.Label(L("streamer.settings.help"), _wrap);
            bool growth = GUILayout.Toggle(_draft.AllowGrowth, L("streamer.settings.growth"));
            if (growth != _draft.AllowGrowth) { _draft.AllowGrowth = growth; _dirty = true; }
            _draft.MaxGrowthFactor = NumberField("cfg.growth", L("streamer.settings.growth_factor"), _draft.MaxGrowthFactor, 60);
            _draft.MaxFractionPerAction = NumberField("cfg.fraction", L("streamer.settings.max_fraction"), _draft.MaxFractionPerAction * 100, 60) / 100.0;
            _draft.MaxActionsPerMinute = (int)NumberField("cfg.apm", L("streamer.settings.actions_per_minute"), _draft.MaxActionsPerMinute, 60);
            bool hide = GUILayout.Toggle(_draft.HideViewerNames, L("streamer.settings.hide_names"));
            if (hide != _draft.HideViewerNames) { _draft.HideViewerNames = hide; _dirty = true; }
            bool board = GUILayout.Toggle(_draft.ShowLeaderboard, L("streamer.settings.show_board"));
            if (board != _draft.ShowLeaderboard) { _draft.ShowLeaderboard = board; _dirty = true; }
            _draft.ApiPort = (int)NumberField("cfg.port", L("streamer.settings.port"), _draft.ApiPort, 70);

            GUILayout.Space(6);
            GUILayout.Label(L("streamer.settings.reset_title"), _title);
            if (_draft.AllowFullReset)
            {
                GUILayout.Label(L("streamer.settings.reset_on"), _wrap);
                if (GUILayout.Button(L("streamer.settings.reset_disable"))) { _draft.AllowFullReset = false; _dirty = true; }
            }
            else if (!_confirmReset)
            {
                if (GUILayout.Button(L("streamer.settings.reset_enable"))) _confirmReset = true;
            }
            else
            {
                GUILayout.Label(L("streamer.settings.reset_warning"), _wrap);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(L("streamer.settings.reset_confirm"), _danger)) { _draft.AllowFullReset = true; _confirmReset = false; _dirty = true; }
                if (GUILayout.Button(L("streamer.cancel"))) _confirmReset = false;
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUI.enabled = _dirty;
            if (GUILayout.Button(L("streamer.apply"), GUILayout.Height(26))) { _streamer.ApplyConfig(_draft.Clone()); ResetDraft(); }
            if (GUILayout.Button(L("streamer.discard"), GUILayout.Height(26))) ResetDraft();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label(L("streamer.files.title"), _title);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("streamer.files.export"))) _streamer.ExportRules();
            if (GUILayout.Button(L("streamer.files.import"))) { _streamer.ImportRules(); ResetDraft(); }
            GUILayout.EndHorizontal();
            GUILayout.Label(Loc.Format("streamer.files.path", _streamer.ExportPath), _wrap);
        }

        // ------------------------------------------------------------------ test

        private void DrawTest()
        {
            var sim = _streamer.Simulator;
            GUILayout.Label(L("streamer.test.help"), _wrap);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("streamer.test.gift_small"))) _streamer.Inject(sim.Gift(1));
            if (GUILayout.Button(L("streamer.test.gift_100"))) _streamer.Inject(Repeat(() => sim.Gift(1), 100));
            if (GUILayout.Button(L("streamer.test.gift_medium"))) _streamer.Inject(sim.Gift(50));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("streamer.test.gift_large"))) _streamer.Inject(sim.Gift(500));
            if (GUILayout.Button(L("streamer.test.gift_huge"))) _streamer.Inject(sim.Gift(5000));
            if (GUILayout.Button(L("streamer.test.gift_mega"))) _streamer.Inject(sim.Gift(30000));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("streamer.test.likes"))) _streamer.Inject(sim.Likes(500));
            if (GUILayout.Button(L("streamer.test.follow"))) _streamer.Inject(sim.Follow());
            if (GUILayout.Button(L("streamer.test.subscribe"))) _streamer.Inject(sim.Subscribe());
            if (GUILayout.Button(L("streamer.test.share"))) _streamer.Inject(sim.Share());
            if (GUILayout.Button(L("streamer.test.raid"))) _streamer.Inject(sim.Raid(200));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("!boom")) _streamer.Inject(sim.Comment("!boom"));
            if (GUILayout.Button("!build")) _streamer.Inject(sim.Comment("!build"));
            if (GUILayout.Button("!freeze")) _streamer.Inject(sim.Comment("!freeze"));
            if (GUILayout.Button("!hi")) _streamer.Inject(sim.Comment("!hi"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("streamer.test.duplicate")))
            {
                var e = sim.Gift(1);
                _streamer.Inject(new[] { e, e.Clone() });
            }
            if (GUILayout.Button(L("streamer.test.flood"))) _streamer.Inject(sim.Flood(10_000));
            GUILayout.EndHorizontal();
        }

        private static IEnumerable<StreamerEvent> Repeat(Func<StreamerEvent> make, int n)
        {
            for (int i = 0; i < n; i++) yield return make();
        }

        // ------------------------------------------------------------------ viewers

        private void DrawViewers()
        {
            var board = _streamer.Engine.Leaderboard;
            var nf = Loc.Numbers;
            GUILayout.Label(Loc.Format("streamer.viewers.count", nf.Grouped(board.Count)));
            GUILayout.Label(L("streamer.viewers.privacy"), _wrap);
            GUILayout.Label(L("streamer.viewers.top_destroyed"), _title);
            int i = 1;
            foreach (var v in board.Top(10, LeaderboardSort.Destroyed))
                if (v.UnitsDestroyed > 0) GUILayout.Label(i++ + ". " + board.DisplayName(v) + " — " + nf.Grouped(v.UnitsDestroyed));
            GUILayout.Label(L("streamer.viewers.top_added"), _title);
            i = 1;
            foreach (var v in board.Top(10, LeaderboardSort.Added))
                if (v.UnitsAdded > 0) GUILayout.Label(i++ + ". " + board.DisplayName(v) + " — " + nf.Grouped(v.UnitsAdded));
            if (GUILayout.Button(L("streamer.viewers.clear"))) board.Clear();
        }

        // ------------------------------------------------------------------ widgets

        private double NumberField(string key, string label, double value, float width)
        {
            GUILayout.Label(label, GUILayout.ExpandWidth(false));
            if (!_buffers.TryGetValue(key, out string text)) text = value.ToString("0.####", CultureInfo.InvariantCulture);
            string edited = GUILayout.TextField(text, 16, GUILayout.Width(width));
            if (edited != text)
            {
                _buffers[key] = edited;
                _dirty = true;
            }
            if (double.TryParse(edited.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) &&
                !double.IsNaN(v) && !double.IsInfinity(v))
                return v;
            return value;
        }

        private string TextField(string key, string label, string value, float width)
        {
            GUILayout.Label(label, GUILayout.ExpandWidth(false));
            string edited = GUILayout.TextField(value ?? "", 48, GUILayout.Width(width));
            if (edited != (value ?? "")) _dirty = true;
            return string.IsNullOrEmpty(edited) ? null : edited;
        }

        private string FormatAmount(double a) => a >= 1000 ? Loc.Numbers.Grouped((long)a) : a.ToString("0.##");
    }
}
