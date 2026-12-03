using System;
using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    /// <summary>How a rule's amount grows with the event.</summary>
    public enum AmountScaling
    {
        /// <summary>Always <see cref="StreamerRule.Amount"/>.</summary>
        Fixed = 0,
        /// <summary>Amount × event count (gift combos, like batches).</summary>
        PerCount = 1,
        /// <summary>Amount × total gift value (value × count). Bigger gifts, bigger effects.</summary>
        PerValue = 2,
    }

    /// <summary>
    /// "When this happens, do that". Matching: event type, optional gift name / comment command, minimum count and
    /// minimum value of one gift. Limits: global cooldown, per-viewer cooldown and max executions per minute
    /// (excess is merged into the next execution, so paid gifts are never silently lost).
    /// </summary>
    public sealed class StreamerRule
    {
        public string Id;
        public string Name;
        public bool Enabled = true;
        public StreamerEventType Trigger;
        /// <summary>Gift name or comment command (case-insensitive, e.g. "!boom"). Empty = any.</summary>
        public string Match;
        public int MinCount = 1;
        /// <summary>Minimum value of ONE gift (platform coins). 0 = any.</summary>
        public double MinValue;
        /// <summary>Exclusive upper bound for the value of one gift. 0 = none. Lets presets define value tiers.</summary>
        public double MaxValue;
        /// <summary>Only every N counts trigger (likes: every 100). Counts accumulate across events. 0/1 = every event.</summary>
        public int Every;
        public string Action;
        public double Amount;
        public AmountScaling Scaling = AmountScaling.Fixed;
        /// <summary>Cap for the scaled amount. 0 = the action's own maximum.</summary>
        public double MaxAmount;
        /// <summary>Buff duration, for actions that use one. 0 = the action default.</summary>
        public double DurationSeconds;
        public double CooldownSeconds;
        public double UserCooldownSeconds;
        /// <summary>0 = unlimited.</summary>
        public int MaxPerMinute;
        /// <summary>Higher runs first.</summary>
        public int Priority;
        /// <summary>When true (default), lower-priority rules are not evaluated after this one matched.</summary>
        public bool StopOnMatch = true;

        public StreamerRule Clone() => (StreamerRule)MemberwiseClone();
    }

    /// <summary>Everything the streamer configures. Saved as JSON next to the settings (never in the save slot).</summary>
    public sealed class StreamerConfig
    {
        public const int CurrentVersion = 1;
        public const int MaxRules = 200;

        public int Version = CurrentVersion;
        public string Preset = RulePresets.Balanced;
        public List<StreamerRule> Rules = new List<StreamerRule>();

        /// <summary>RESET_MOUNTAIN only runs when this is explicitly on.</summary>
        public bool AllowFullReset;
        /// <summary>"Add blocks" may grow the mountain above its original size.</summary>
        public bool AllowGrowth = true;
        public double MaxGrowthFactor = 2.0;
        /// <summary>Largest single destructive/additive action, as a fraction of the initial mountain.</summary>
        public double MaxFractionPerAction = 0.05;
        public int MaxActionsPerMinute = 240;

        public bool HideViewerNames;
        public bool ShowLeaderboard = true;

        public bool ApiEnabled;
        public int ApiPort = 8787;
        /// <summary>Random local secret generated on first run. Never committed; lives in the user's data folder.</summary>
        public string ApiToken;

        public StreamerConfig Clone()
        {
            var c = (StreamerConfig)MemberwiseClone();
            c.Rules = new List<StreamerRule>();
            foreach (var r in Rules) if (r != null) c.Rules.Add(r.Clone());
            return c;
        }
    }

    public static class StreamerConfigValidator
    {
        /// <summary>
        /// Makes any config safe to run: drops rules that name unknown actions or are malformed, clamps every number,
        /// fixes ids. Returns the list of problems found (empty when the config was already clean).
        /// </summary>
        public static List<string> Sanitize(StreamerConfig c, ActionRegistry registry)
        {
            var problems = new List<string>();
            if (c.Rules == null) c.Rules = new List<StreamerRule>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = c.Rules.Count - 1; i >= 0; i--)
            {
                var r = c.Rules[i];
                if (r == null)
                {
                    c.Rules.RemoveAt(i);
                    continue;
                }
                if (!registry.TryGet(r.Action, out var action))
                {
                    problems.Add("Rule '" + r.Name + "': unknown action '" + r.Action + "' removed");
                    c.Rules.RemoveAt(i);
                    continue;
                }
                if (!Enum.IsDefined(typeof(StreamerEventType), r.Trigger))
                {
                    problems.Add("Rule '" + r.Name + "': unknown trigger removed");
                    c.Rules.RemoveAt(i);
                    continue;
                }
                if (!Enum.IsDefined(typeof(AmountScaling), r.Scaling)) r.Scaling = AmountScaling.Fixed;
                r.Action = action.Id;
                r.Name = StreamerEvent.Clean(r.Name, 48) ?? action.Id;
                r.Match = StreamerEvent.Clean(r.Match, 48);
                r.MinCount = Clamp(r.MinCount, 1, StreamerEvent.MaxCount);
                r.Every = Clamp(r.Every, 0, 1_000_000);
                r.MinValue = Clamp(r.MinValue, 0, StreamerEvent.MaxValue);
                r.MaxValue = Clamp(r.MaxValue, 0, StreamerEvent.MaxValue);
                if (!action.Scalable) r.Scaling = AmountScaling.Fixed;
                r.Amount = r.Scaling != AmountScaling.Fixed ? Clamp(r.Amount, 0, action.MaxAmount) : action.ClampAmount(r.Amount);
                if (r.Amount <= 0) r.Amount = action.DefaultAmount;
                r.MaxAmount = Clamp(r.MaxAmount, 0, action.MaxAmount);
                r.DurationSeconds = Clamp(r.DurationSeconds, 0, BuffTracker.MaxSeconds);
                r.CooldownSeconds = Clamp(r.CooldownSeconds, 0, 86_400);
                r.UserCooldownSeconds = Clamp(r.UserCooldownSeconds, 0, 86_400);
                r.MaxPerMinute = Clamp(r.MaxPerMinute, 0, 6000);
                r.Priority = Clamp(r.Priority, -1000, 1000);
            }
            if (c.Rules.Count > StreamerConfig.MaxRules)
            {
                problems.Add("Too many rules; kept the first " + StreamerConfig.MaxRules);
                c.Rules.RemoveRange(StreamerConfig.MaxRules, c.Rules.Count - StreamerConfig.MaxRules);
            }
            foreach (var r in c.Rules)
            {
                r.Id = StreamerEvent.Clean(r.Id, 48);
                if (string.IsNullOrEmpty(r.Id) || !ids.Add(r.Id))
                {
                    r.Id = NewRuleId(ids);
                    ids.Add(r.Id);
                }
            }
            c.Preset = StreamerEvent.Clean(c.Preset, 32) ?? RulePresets.Custom;
            c.MaxGrowthFactor = Clamp(c.MaxGrowthFactor, 1.0, 100.0);
            c.MaxFractionPerAction = Clamp(c.MaxFractionPerAction, 0.0001, 1.0);
            c.MaxActionsPerMinute = Clamp(c.MaxActionsPerMinute, 1, 6000);
            c.ApiPort = Clamp(c.ApiPort, 1024, 65535);
            c.ApiToken = StreamerEvent.Clean(c.ApiToken, 128);
            c.Version = StreamerConfig.CurrentVersion;
            return problems;
        }

        public static string NewRuleId(HashSet<string> taken)
        {
            for (int i = 1; ; i++)
            {
                string id = "rule_" + i;
                if (taken == null || !taken.Contains(id)) return id;
            }
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        private static double Clamp(double v, double lo, double hi) =>
            double.IsNaN(v) || double.IsInfinity(v) ? lo : v < lo ? lo : v > hi ? hi : v;
    }
}
