using System;
using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    public sealed class ActionLogEntry
    {
        public double Time;
        public string Viewer;
        public string RuleId;
        public string ActionId;
        public double Amount;
        public long Units;
        public bool Executed;
        public string Reason;
    }

    /// <summary>
    /// Turns viewer events into whitelisted actions according to the streamer's rules. Runs on the game thread.
    /// Guarantees: unknown actions never run (registry + validator); cooldowns drop events on purpose; per-rule and
    /// global per-minute limits MERGE the excess of scalable actions into the next execution (no paid gift is lost,
    /// a flood becomes a few big operations); every unit-based action is capped to a fraction of the mountain;
    /// a full reset needs the explicit config flag; <see cref="Paused"/> ignores everything (emergency button).
    /// </summary>
    public sealed class StreamerRuleEngine
    {
        public const int LogSize = 60;
        private const int MaxContributors = ViewerLeaderboard.MaxViewers;
        private const int MaxUserCooldownEntries = 50_000;

        private sealed class Pending
        {
            public StreamerRule Rule;
            public StreamerAction Action;
            public double Amount;
            public StreamerEvent LastEvent;
            public readonly List<(ViewerStats viewer, double amount)> Contributors = new List<(ViewerStats, double)>();
        }

        private readonly ActionRegistry _registry;
        private readonly IStreamerActionContext _ctx;
        private readonly List<StreamerRule> _sorted = new List<StreamerRule>();
        private readonly Dictionary<string, double> _ruleReadyAt = new Dictionary<string, double>();
        private readonly Dictionary<string, double> _userReadyAt = new Dictionary<string, double>();
        private readonly Dictionary<string, Queue<double>> _ruleWindow = new Dictionary<string, Queue<double>>();
        private readonly Queue<double> _globalWindow = new Queue<double>();
        private readonly Dictionary<string, long> _accumulated = new Dictionary<string, long>();
        private readonly Dictionary<string, Pending> _pending = new Dictionary<string, Pending>();
        private readonly List<ActionLogEntry> _log = new List<ActionLogEntry>();

        public StreamerConfig Config { get; private set; }
        public ViewerLeaderboard Leaderboard { get; } = new ViewerLeaderboard();
        public bool Paused { get; set; }

        public long EventsProcessed { get; private set; }
        public long EventsIgnored { get; private set; }
        public long ActionsExecuted { get; private set; }
        public long ActionsRejected { get; private set; }
        public long CooldownSkips { get; private set; }
        public long Merged { get; private set; }
        public long UnitsDestroyedByViewers { get; private set; }
        public long UnitsAddedByViewers { get; private set; }

        /// <summary>Newest last.</summary>
        public IReadOnlyList<ActionLogEntry> Log => _log;
        public int PendingCount => _pending.Count;
        public event Action<ActionLogEntry> ActionLogged;

        public StreamerRuleEngine(ActionRegistry registry, StreamerConfig config, IStreamerActionContext ctx)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _ctx = ctx ?? throw new ArgumentNullException(nameof(ctx));
            SetConfig(config ?? RulePresets.DefaultConfig());
        }

        /// <summary>Applies a (sanitised) configuration. Rules keep their cooldowns when their id survives.</summary>
        public void SetConfig(StreamerConfig config)
        {
            Config = config;
            StreamerConfigValidator.Sanitize(config, _registry);
            Leaderboard.HideNames = config.HideViewerNames;
            _sorted.Clear();
            foreach (var r in config.Rules) if (r.Enabled) _sorted.Add(r);
            // Stable sort by priority (descending), keeping the configured order inside a priority.
            var order = new Dictionary<StreamerRule, int>();
            for (int i = 0; i < _sorted.Count; i++) order[_sorted[i]] = i;
            _sorted.Sort((a, b) => a.Priority != b.Priority ? b.Priority.CompareTo(a.Priority) : order[a].CompareTo(order[b]));
            var live = new HashSet<string>();
            foreach (var r in _sorted) live.Add(r.Id);
            foreach (var id in new List<string>(_pending.Keys)) if (!live.Contains(id)) _pending.Remove(id);
            foreach (var id in new List<string>(_accumulated.Keys)) if (!live.Contains(id)) _accumulated.Remove(id);
            // Pending entries keep a reference to the rule object: refresh it.
            foreach (var r in _sorted)
                if (_pending.TryGetValue(r.Id, out var p))
                {
                    p.Rule = r;
                    _registry.TryGet(r.Action, out p.Action);
                }
        }

        /// <summary>Emergency stop: ignore new events and forget merged actions waiting to run.</summary>
        public void Panic()
        {
            Paused = true;
            _pending.Clear();
        }

        public void ClearLog() => _log.Clear();

        // ------------------------------------------------------------------ processing

        public void Process(StreamerEvent e)
        {
            if (e == null) return;
            EventsProcessed++;
            if (Paused)
            {
                EventsIgnored++;
                return;
            }
            double now = _ctx.Now;
            var viewer = Leaderboard.Touch(e, now);
            foreach (var rule in _sorted)
            {
                if (!Matches(rule, e)) continue;
                if (!_registry.TryGet(rule.Action, out var action)) continue;

                long times = 1;
                if (rule.Every > 1)
                {
                    _accumulated.TryGetValue(rule.Id, out long acc);
                    acc += e.Count;
                    times = acc / rule.Every;
                    _accumulated[rule.Id] = acc % rule.Every;
                    if (times == 0)
                    {
                        if (rule.StopOnMatch) break;
                        continue;
                    }
                }

                if (OnCooldown(rule, e, now))
                {
                    CooldownSkips++;
                    if (rule.StopOnMatch) break;
                    continue;
                }

                double amount = ComputeAmount(rule, action, e, times);
                Submit(rule, action, amount, viewer, e, now);
                if (rule.StopOnMatch) break;
            }
        }

        /// <summary>Runs merged actions whose rate limit has room again. Call once per frame.</summary>
        public void Tick()
        {
            if (_pending.Count == 0 || Paused) return;
            double now = _ctx.Now;
            List<string> done = null;
            foreach (var kv in _pending)
            {
                var p = kv.Value;
                if (!HasRoom(p.Rule, now)) continue;
                Execute(p.Rule, p.Action, p.Amount, p.Contributors, p.LastEvent, now);
                (done ??= new List<string>()).Add(kv.Key);
            }
            if (done != null) foreach (var id in done) _pending.Remove(id);
        }

        public static bool Matches(StreamerRule rule, StreamerEvent e)
        {
            if (rule.Trigger != e.Type) return false;
            if (e.Count < rule.MinCount && rule.Every <= 1) return false;
            if (rule.MinValue > 0 && e.Value < rule.MinValue) return false;
            if (rule.MaxValue > 0 && e.Value >= rule.MaxValue) return false;
            if (string.IsNullOrEmpty(rule.Match)) return true;
            if (e.Type == StreamerEventType.Comment)
            {
                string text = e.Text ?? e.GiftName;
                if (string.IsNullOrEmpty(text)) return false;
                int space = text.IndexOf(' ');
                string first = space < 0 ? text : text.Substring(0, space);
                return string.Equals(first, rule.Match, StringComparison.OrdinalIgnoreCase);
            }
            return string.Equals(e.GiftName, rule.Match, StringComparison.OrdinalIgnoreCase);
        }

        public double ComputeAmount(StreamerRule rule, StreamerAction action, StreamerEvent e, long times)
        {
            double amount = rule.Amount;
            switch (action.Scalable ? rule.Scaling : AmountScaling.Fixed)
            {
                case AmountScaling.PerCount:
                    amount *= rule.Every > 1 ? times : e.Count;
                    break;
                case AmountScaling.PerValue:
                    amount *= e.TotalValue > 0 ? e.TotalValue : e.Count;
                    break;
                default:
                    if (action.Scalable) amount *= times;
                    break;
            }
            if (rule.MaxAmount > 0) amount = Math.Min(amount, rule.MaxAmount);
            return CapAmount(action, amount);
        }

        private double CapAmount(StreamerAction action, double amount)
        {
            amount = action.ClampAmount(amount);
            if (action.AffectsUnits)
            {
                double cap = Math.Max(1, Math.Floor(_ctx.InitialUnits * Config.MaxFractionPerAction));
                amount = Math.Min(amount, cap);
            }
            return amount;
        }

        private bool OnCooldown(StreamerRule rule, StreamerEvent e, double now)
        {
            if (rule.CooldownSeconds > 0 && _ruleReadyAt.TryGetValue(rule.Id, out double ready) && ready > now) return true;
            string key = null;
            if (rule.UserCooldownSeconds > 0)
            {
                key = rule.Id + "\n" + e.UserId;
                if (_userReadyAt.TryGetValue(key, out double userReady) && userReady > now) return true;
            }
            if (rule.CooldownSeconds > 0) _ruleReadyAt[rule.Id] = now + rule.CooldownSeconds;
            if (key != null)
            {
                if (_userReadyAt.Count >= MaxUserCooldownEntries) PruneUserCooldowns(now);
                _userReadyAt[key] = now + rule.UserCooldownSeconds;
            }
            return false;
        }

        private void PruneUserCooldowns(double now)
        {
            var expired = new List<string>();
            foreach (var kv in _userReadyAt) if (kv.Value <= now) expired.Add(kv.Key);
            foreach (var k in expired) _userReadyAt.Remove(k);
            if (_userReadyAt.Count >= MaxUserCooldownEntries) _userReadyAt.Clear(); // still full: forget rather than grow
        }

        private void Submit(StreamerRule rule, StreamerAction action, double amount, ViewerStats viewer, StreamerEvent e, double now)
        {
            if (_pending.TryGetValue(rule.Id, out var waiting) || !HasRoom(rule, now))
            {
                if (!action.Scalable)
                {
                    ActionsRejected++;
                    AddLog(now, Leaderboard.DisplayName(e, viewer), rule, action, amount, 0, false, "rate limit");
                    return;
                }
                if (waiting == null)
                {
                    waiting = new Pending { Rule = rule, Action = action };
                    _pending[rule.Id] = waiting;
                }
                waiting.Amount = CapAmount(action, waiting.Amount + amount);
                waiting.LastEvent = e;
                AddContributor(waiting.Contributors, viewer, amount);
                Merged++;
                return;
            }
            var single = new List<(ViewerStats, double)>(1) { (viewer, amount) };
            Execute(rule, action, amount, single, e, now);
        }

        private static void AddContributor(List<(ViewerStats viewer, double amount)> list, ViewerStats v, double amount)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].viewer == v)
                {
                    list[i] = (v, list[i].amount + amount);
                    return;
                }
            if (list.Count < MaxContributors) list.Add((v, amount));
        }

        private bool HasRoom(StreamerRule rule, double now)
        {
            Trim(_globalWindow, now);
            if (_globalWindow.Count >= Config.MaxActionsPerMinute) return false;
            if (rule.MaxPerMinute <= 0) return true;
            if (!_ruleWindow.TryGetValue(rule.Id, out var q)) return true;
            Trim(q, now);
            return q.Count < rule.MaxPerMinute;
        }

        private static void Trim(Queue<double> q, double now)
        {
            while (q.Count > 0 && now - q.Peek() >= 60.0) q.Dequeue();
        }

        private void Execute(StreamerRule rule, StreamerAction action, double amount, List<(ViewerStats viewer, double amount)> contributors,
            StreamerEvent e, double now)
        {
            string name = ContributorsLabel(contributors);
            if (action.RequiresConfirmation && !Config.AllowFullReset)
            {
                ActionsRejected++;
                AddLog(now, name, rule, action, amount, 0, false, "disabled");
                return;
            }
            double duration = action.UsesDuration ? (rule.DurationSeconds > 0 ? rule.DurationSeconds : action.DefaultDuration) : 0;
            var outcome = action.Execute(_ctx, new ActionInvocation(action.Id, amount, duration, name, e));

            _globalWindow.Enqueue(now);
            if (rule.MaxPerMinute > 0)
            {
                if (!_ruleWindow.TryGetValue(rule.Id, out var q)) _ruleWindow[rule.Id] = q = new Queue<double>();
                q.Enqueue(now);
            }

            if (!outcome.Executed)
            {
                ActionsRejected++;
                AddLog(now, name, rule, action, amount, 0, false, outcome.Reason);
                return;
            }
            ActionsExecuted++;
            if (outcome.Units > 0)
            {
                if (action.Category == ActionCategory.Sabotage) UnitsAddedByViewers += outcome.Units;
                else UnitsDestroyedByViewers += outcome.Units;
                double total = 0;
                foreach (var c in contributors) total += c.amount;
                foreach (var c in contributors)
                {
                    long share = total > 0 ? (long)Math.Round(outcome.Units * (c.amount / total)) : outcome.Units / Math.Max(1, contributors.Count);
                    Leaderboard.Credit(c.viewer, action.Category, share);
                }
            }
            AddLog(now, name, rule, action, amount, outcome.Units, true, null);
        }

        private string ContributorsLabel(List<(ViewerStats viewer, double amount)> contributors)
        {
            if (contributors == null || contributors.Count == 0) return "?";
            int best = 0;
            for (int i = 1; i < contributors.Count; i++) if (contributors[i].amount > contributors[best].amount) best = i;
            string name = Leaderboard.DisplayName(contributors[best].viewer);
            return contributors.Count > 1 ? name + " +" + (contributors.Count - 1) : name;
        }

        private void AddLog(double now, string viewer, StreamerRule rule, StreamerAction action, double amount, long units, bool ok, string reason)
        {
            var entry = new ActionLogEntry
            {
                Time = now,
                Viewer = viewer,
                RuleId = rule.Id,
                ActionId = action.Id,
                Amount = amount,
                Units = units,
                Executed = ok,
                Reason = reason,
            };
            _log.Add(entry);
            if (_log.Count > LogSize) _log.RemoveAt(0);
            ActionLogged?.Invoke(entry);
        }
    }
}
