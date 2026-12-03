using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using DestroyAMountain.Bootstrap;
using DestroyAMountain.Player;
using DestroyAMountain.Streamer;
using DestroyAMountain.Tools;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DestroyAMountain.Integrations
{
    /// <summary>
    /// Streamer Mode runtime: owns the configuration file, the event queue, the rule engine, viewer buffs, the local
    /// API and the overlay state. Events are drained on the game thread with a per-frame budget.
    /// </summary>
    public sealed class StreamerController : MonoBehaviour
    {
        public const string ConfigFileName = "streamer.json";
        public const string ExportFileName = "streamer_rules_export.json";
        public const int EventsPerFrame = 250;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static double Now => Clock.Elapsed.TotalSeconds;

        private GameSession _session;
        private string _dir;
        private readonly List<StreamerEvent> _batch = new List<StreamerEvent>(EventsPerFrame);
        private readonly List<string> _recent = new List<string>();
        private float _stateTimer;

        public ActionRegistry Registry { get; } = ActionRegistry.CreateDefault();
        public StreamerEventQueue Queue { get; } = new StreamerEventQueue(10_000);
        public EventDeduplicator Dedup { get; } = new EventDeduplicator();
        public EventSimulator Simulator { get; } = new EventSimulator((ulong)DateTime.UtcNow.Ticks);
        public StreamerRuleEngine Engine { get; private set; }
        public StreamerWorldContext Context { get; private set; }
        public LocalApiServer Api { get; private set; }
        public StreamerConfig Config => Engine.Config;
        public string ConfigPath => Path.Combine(_dir, ConfigFileName);
        public string ExportPath => Path.Combine(_dir, ExportFileName);
        public string LastMessage { get; private set; }

        public void Initialize(GameSession session, ToolController tool, CameraDirector cameras, string dataDirectory)
        {
            _session = session;
            _dir = dataDirectory;
            Context = new StreamerWorldContext(session.World, session.Edits, session.Progression, () => Now)
            {
                CoinRate = () => session.CoinRate,
                FocusPoint = () => tool != null && tool.HasTarget ? tool.Target : (Core.Int3?)null,
                Shake = a => { if (cameras != null) cameras.Shake(a); },
                Announcer = Announce,
            };
            Engine = new StreamerRuleEngine(Registry, LoadConfig(), Context);
            ApplyWorldSettings();
            if (Config.ApiEnabled) StartApi();
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            if (Engine == null) return;
            _batch.Clear();
            Queue.Drain(_batch, EventsPerFrame);
            for (int i = 0; i < _batch.Count; i++) Engine.Process(_batch[i]);
            Engine.Tick();
            Context.Tick();

            _stateTimer -= Time.unscaledDeltaTime;
            if (Api != null && Api.IsRunning && _stateTimer <= 0)
            {
                _stateTimer = 0.5f;
                Api.StateJson = StreamerJson.SerializeState(BuildState());
            }
        }

        private StreamerJson.OverlayState BuildState()
        {
            var s = _session.World.State;
            var state = new StreamerJson.OverlayState
            {
                Remaining = s.RemainingUnits,
                Initial = s.InitialUnits,
                Percent = s.InitialUnits > 0 ? 100.0 * (1.0 - (double)s.RemainingUnits / s.InitialUnits) : 0,
                DestroyedByViewers = Engine.UnitsDestroyedByViewers,
                AddedByViewers = Engine.UnitsAddedByViewers,
                Paused = Engine.Paused,
                Mountain = _session.Loc.Get(_session.World.Definition.NameKey),
                Recent = new List<string>(_recent),
            };
            if (Config.ShowLeaderboard)
                foreach (var v in Engine.Leaderboard.Top(5, LeaderboardSort.Destroyed))
                    if (v.UnitsDestroyed > 0)
                        state.Top.Add(new StreamerJson.OverlayViewer { Name = Engine.Leaderboard.DisplayName(v), Destroyed = v.UnitsDestroyed });
            return state;
        }

        private void Announce(string key, object[] args)
        {
            var loc = _session.Loc;
            var formatted = new object[args?.Length ?? 0];
            for (int i = 0; i < formatted.Length; i++)
                formatted[i] = args[i] is long l ? loc.Numbers.Grouped(l) : args[i] is int n ? loc.Numbers.Grouped(n) : args[i];
            string text = loc.Format(key, formatted);
            _session.Notify(text, NotificationKind.Event);
            _recent.Add(text);
            if (_recent.Count > 12) _recent.RemoveAt(0);
        }

        // ------------------------------------------------------------------ commands (panel)

        /// <summary>Emergency button: stop reacting, drop everything queued, remove viewer buffs, close the API.</summary>
        public void Emergency()
        {
            Engine.Panic();
            int dropped = Queue.Clear();
            Context.ClearBuffs();
            StopApi(persist: false);
            Message(_session.Loc.Format("streamer.msg.emergency", dropped));
            _session.Notify(_session.Loc.Get("streamer.msg.emergency_short"), NotificationKind.Warning);
        }

        public void Resume()
        {
            Engine.Paused = false;
            Message(_session.Loc.Get("streamer.msg.resumed"));
        }

        public void Inject(IEnumerable<StreamerEvent> events)
        {
            int n = 0, dropped = 0;
            foreach (var e in events)
            {
                if (Dedup.IsDuplicate(e.EventId, Now)) continue;
                if (Queue.TryEnqueue(e)) n++;
                else dropped++;
            }
            Message(_session.Loc.Format("streamer.msg.injected", n, dropped));
        }

        public void Inject(StreamerEvent e) => Inject(new[] { e });

        public bool StartApi()
        {
            StopApi(persist: false);
            if (string.IsNullOrEmpty(Config.ApiToken)) Config.ApiToken = StreamerJson.NewToken();
            Api = new LocalApiServer(Config.ApiPort, Config.ApiToken, Queue, Dedup, () => Now);
            bool ok = Api.Start(out string error);
            Config.ApiEnabled = ok;
            SaveConfig();
            Message(ok ? _session.Loc.Format("streamer.msg.api_on", Api.BaseUrl) : _session.Loc.Format("streamer.msg.api_failed", error));
            if (!ok)
            {
                Debug.LogWarning("[Streamer] Local API failed to start on port " + Config.ApiPort + ": " + error);
                Api = null;
            }
            return ok;
        }

        public void StopApi(bool persist = true)
        {
            Api?.Stop();
            Api = null;
            if (persist)
            {
                Config.ApiEnabled = false;
                SaveConfig();
            }
        }

        public void RegenerateToken()
        {
            bool wasRunning = Api != null && Api.IsRunning;
            Config.ApiToken = StreamerJson.NewToken();
            SaveConfig();
            if (wasRunning) StartApi();
            Message(_session.Loc.Get("streamer.msg.token_new"));
        }

        public string OverlayUrl => "http://127.0.0.1:" + Config.ApiPort + "/overlay?token=" + Uri.EscapeDataString(Config.ApiToken ?? "");

        /// <summary>Replaces the whole configuration (panel "Apply", preset, import). The config is sanitised first.</summary>
        public void ApplyConfig(StreamerConfig config)
        {
            bool apiWas = Api != null && Api.IsRunning;
            int port = Config.ApiPort;
            string token = Config.ApiToken;
            Engine.SetConfig(config);
            if (string.IsNullOrEmpty(Config.ApiToken)) Config.ApiToken = token ?? StreamerJson.NewToken();
            ApplyWorldSettings();
            SaveConfig();
            if (apiWas && (port != Config.ApiPort || token != Config.ApiToken)) StartApi();
        }

        public void ApplyPreset(string preset)
        {
            var c = Config.Clone();
            c.Preset = preset;
            c.Rules = RulePresets.Create(preset);
            ApplyConfig(c);
            Message(_session.Loc.Format("streamer.msg.preset", _session.Loc.Get("streamer.preset." + preset)));
        }

        public void ExportRules()
        {
            try
            {
                var c = Config.Clone();
                c.ApiToken = null; // never share the secret with the rules
                c.ApiEnabled = false;
                File.WriteAllText(ExportPath, StreamerJson.SerializeConfig(c));
                Message(_session.Loc.Format("streamer.msg.exported", ExportPath));
            }
            catch (Exception e)
            {
                Message(e.Message);
            }
        }

        public void ImportRules()
        {
            try
            {
                if (!File.Exists(ExportPath))
                {
                    Message(_session.Loc.Format("streamer.msg.import_missing", ExportPath));
                    return;
                }
                var c = StreamerJson.DeserializeConfig(File.ReadAllText(ExportPath), Registry, out var problems);
                if (c == null)
                {
                    Message(_session.Loc.Format("streamer.msg.import_failed", string.Join("; ", problems)));
                    return;
                }
                // Imported files never turn on the API, change its secret or allow a full reset by themselves.
                c.ApiToken = Config.ApiToken;
                c.ApiPort = Config.ApiPort;
                c.ApiEnabled = Config.ApiEnabled;
                c.AllowFullReset = Config.AllowFullReset && c.AllowFullReset;
                c.Preset = RulePresets.Custom;
                ApplyConfig(c);
                Message(_session.Loc.Format("streamer.msg.imported", c.Rules.Count, problems.Count));
            }
            catch (Exception e)
            {
                Message(e.Message);
            }
        }

        private void ApplyWorldSettings()
        {
            var g = _session.Edits.Growth;
            g.AllowAboveInitial = Config.AllowGrowth;
            g.MaxTotalFactor = Config.MaxGrowthFactor;
        }

        private void Message(string text) => LastMessage = text;

        // ------------------------------------------------------------------ persistence

        private StreamerConfig LoadConfig()
        {
            StreamerConfig c = null;
            try
            {
                if (File.Exists(ConfigPath))
                {
                    c = StreamerJson.DeserializeConfig(File.ReadAllText(ConfigPath), Registry, out var problems);
                    if (problems.Count > 0) Debug.LogWarning("[Streamer] Config problems: " + string.Join("; ", problems));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Streamer] Could not read " + ConfigPath + ": " + e.Message);
            }
            if (c == null) c = RulePresets.DefaultConfig();
            if (string.IsNullOrEmpty(c.ApiToken)) c.ApiToken = StreamerJson.NewToken();
            StreamerConfigValidator.Sanitize(c, Registry);
            WriteConfig(c);
            return c;
        }

        public void SaveConfig() => WriteConfig(Config);

        private void WriteConfig(StreamerConfig c)
        {
            try
            {
                Directory.CreateDirectory(_dir);
                string tmp = ConfigPath + ".tmp";
                File.WriteAllText(tmp, StreamerJson.SerializeConfig(c));
                if (File.Exists(ConfigPath)) File.Delete(ConfigPath);
                File.Move(tmp, ConfigPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Streamer] Could not save " + ConfigPath + ": " + e.Message);
            }
        }

        private void OnDestroy()
        {
            Api?.Stop();
            Context?.ClearBuffs();
        }
    }
}
