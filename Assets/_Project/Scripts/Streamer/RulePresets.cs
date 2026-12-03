using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// Ready-made rule sets. Gift tiers use the platform's virtual value of ONE gift (demo sizing, never official prices):
    /// small &lt; 10, medium 10–99, large 100–999, huge 1,000–9,999, mega ≥ 10,000.
    /// </summary>
    public static class RulePresets
    {
        public const string Balanced = "balanced";
        public const string Destruction = "destruction";
        public const string Sabotage = "sabotage";
        public const string Chaos = "chaos";
        public const string Cooperative = "cooperative";
        public const string Custom = "custom";

        public static readonly string[] All = { Balanced, Destruction, Sabotage, Chaos, Cooperative };

        private static readonly ActionRegistry Actions = ActionRegistry.CreateDefault();

        public static List<StreamerRule> Create(string preset)
        {
            switch (preset)
            {
                case Destruction: return DestructionRules();
                case Sabotage: return SabotageRules();
                case Chaos: return ChaosRules();
                case Cooperative: return CooperativeRules();
                default: return BalancedRules();
            }
        }

        /// <summary>Default config: balanced preset, API off, random token to be filled by the caller.</summary>
        public static StreamerConfig DefaultConfig()
        {
            var c = new StreamerConfig { Preset = Balanced, Rules = BalancedRules() };
            return c;
        }

        // ------------------------------------------------------------------ presets

        private static List<StreamerRule> BalancedRules()
        {
            var r = new List<StreamerRule>();
            GiftTiers(r, DestroyBlocksAction.ActionId, ExplosionAction.ActionId, LaserAction.ActionId, AvalancheAction.ActionId, AvalancheAction.ActionId, 1000);
            r.Add(Likes("likes", DestroyBlocksAction.ActionId, 100, 1000));
            r.Add(Rule("follow", StreamerEventType.Follow, DamageBoostAction.ActionId, 2, duration: 30, userCooldown: 3600));
            r.Add(Rule("subscribe", StreamerEventType.Subscribe, AutomationBoostAction.ActionId, 2, duration: 120));
            r.Add(Rule("share", StreamerEventType.Share, IncomeBonusAction.ActionId, 15, userCooldown: 300));
            r.Add(Rule("raid", StreamerEventType.Raid, AvalancheAction.ActionId, 1000, AmountScaling.PerCount));
            r.Add(Command("cmd_boom", "!boom", ExplosionAction.ActionId, 500, userCooldown: 60));
            r.Add(Command("cmd_build", "!build", AddBlocksAction.ActionId, 300, userCooldown: 30));
            r.Add(Command("cmd_hi", "!hi", ShowMessageAction.ActionId, 1, userCooldown: 120));
            return r;
        }

        private static List<StreamerRule> DestructionRules()
        {
            var r = new List<StreamerRule>();
            GiftTiers(r, DestroyBlocksAction.ActionId, ExplosionAction.ActionId, LaserAction.ActionId, LaserAction.ActionId, AvalancheAction.ActionId, 2500);
            r.Add(Likes("likes", DestroyBlocksAction.ActionId, 50, 1500));
            r.Add(Rule("follow", StreamerEventType.Follow, ExplosionAction.ActionId, 5000, userCooldown: 3600));
            r.Add(Rule("subscribe", StreamerEventType.Subscribe, DamageBoostAction.ActionId, 3, duration: 60));
            r.Add(Rule("share", StreamerEventType.Share, DestroyBlocksAction.ActionId, 10_000, userCooldown: 300));
            r.Add(Rule("raid", StreamerEventType.Raid, AvalancheAction.ActionId, 3000, AmountScaling.PerCount));
            r.Add(Command("cmd_boom", "!boom", ExplosionAction.ActionId, 1500, userCooldown: 30));
            return r;
        }

        private static List<StreamerRule> SabotageRules()
        {
            var r = new List<StreamerRule>();
            r.Add(Gift("gift_small", 0, 10, AddBlocksAction.ActionId, 1000));
            r.Add(Gift("gift_medium", 10, 100, SlowToolsAction.ActionId, 0.5, AmountScaling.Fixed, duration: 20));
            r.Add(Gift("gift_large", 100, 1000, FreezeMinersAction.ActionId, 30, AmountScaling.Fixed));
            r.Add(Gift("gift_huge", 1000, 10000, RestorePercentAction.ActionId, 0.001, AmountScaling.PerValue, max: 5));
            r.Add(Gift("gift_mega", 10000, 0, RestorePercentAction.ActionId, 0.0005, AmountScaling.PerValue, max: 15));
            r.Add(Likes("likes", AddBlocksAction.ActionId, 100, 1000));
            r.Add(Rule("follow", StreamerEventType.Follow, ShakeCameraAction.ActionId, 0.4, userCooldown: 3600));
            r.Add(Rule("subscribe", StreamerEventType.Subscribe, AddBlocksAction.ActionId, 50_000));
            r.Add(Rule("share", StreamerEventType.Share, AddBlocksAction.ActionId, 5000, userCooldown: 300));
            r.Add(Command("cmd_build", "!build", AddBlocksAction.ActionId, 500, userCooldown: 30));
            r.Add(Command("cmd_freeze", "!freeze", FreezeMinersAction.ActionId, 5, cooldown: 60));
            return r;
        }

        private static List<StreamerRule> ChaosRules()
        {
            var r = new List<StreamerRule>();
            r.Add(Gift("gift_small", 0, 10, DestroyBlocksAction.ActionId, 1500));
            r.Add(Gift("gift_medium", 10, 100, AddBlocksAction.ActionId, 1500));
            r.Add(Gift("gift_large", 100, 1000, LaserAction.ActionId, 2000));
            r.Add(Gift("gift_huge", 1000, 10000, FreezeMinersAction.ActionId, 60, AmountScaling.Fixed));
            r.Add(Gift("gift_mega", 10000, 0, AvalancheAction.ActionId, 3000));
            r.Add(Likes("likes", ShakeCameraAction.ActionId, 200, 0.3));
            r.Add(Rule("follow", StreamerEventType.Follow, SlowToolsAction.ActionId, 0.5, duration: 10, userCooldown: 3600));
            r.Add(Rule("subscribe", StreamerEventType.Subscribe, DamageBoostAction.ActionId, 4, duration: 30));
            r.Add(Rule("share", StreamerEventType.Share, ExplosionAction.ActionId, 8000, userCooldown: 300));
            r.Add(Rule("raid", StreamerEventType.Raid, AvalancheAction.ActionId, 2000, AmountScaling.PerCount));
            r.Add(Command("cmd_boom", "!boom", ExplosionAction.ActionId, 800, userCooldown: 20));
            r.Add(Command("cmd_build", "!build", AddBlocksAction.ActionId, 800, userCooldown: 20));
            return r;
        }

        private static List<StreamerRule> CooperativeRules()
        {
            var r = new List<StreamerRule>();
            GiftTiers(r, DestroyBlocksAction.ActionId, AutomationBoostAction.ActionId, LaserAction.ActionId, AvalancheAction.ActionId, AvalancheAction.ActionId, 1500);
            r.Add(Likes("likes", DestroyBlocksAction.ActionId, 100, 1500));
            r.Add(Rule("follow", StreamerEventType.Follow, IncomeBonusAction.ActionId, 30, userCooldown: 3600));
            r.Add(Rule("subscribe", StreamerEventType.Subscribe, AutomationBoostAction.ActionId, 3, duration: 180));
            r.Add(Rule("share", StreamerEventType.Share, DamageBoostAction.ActionId, 2, duration: 30, userCooldown: 300));
            r.Add(Rule("raid", StreamerEventType.Raid, AvalancheAction.ActionId, 2000, AmountScaling.PerCount));
            r.Add(Command("cmd_boom", "!boom", ExplosionAction.ActionId, 800, userCooldown: 45));
            return r;
        }

        // ------------------------------------------------------------------ helpers

        private static void GiftTiers(List<StreamerRule> r, string small, string medium, string large, string huge, string mega, double perValue)
        {
            r.Add(Gift("gift_small", 0, 10, small, perValue));
            r.Add(Gift("gift_medium", 10, 100, medium, perValue));
            r.Add(Gift("gift_large", 100, 1000, large, perValue));
            r.Add(Gift("gift_huge", 1000, 10000, huge, perValue));
            r.Add(Gift("gift_mega", 10000, 0, mega, perValue));
        }

        private static StreamerRule Gift(string id, double minValue, double maxValue, string action, double amount,
            AmountScaling scaling = AmountScaling.PerValue, double duration = 0, double max = 0)
        {
            if (Actions.TryGet(action, out var a) && !a.Scalable) scaling = AmountScaling.Fixed;
            var rule = Rule(id, StreamerEventType.Gift, action, amount, scaling, duration);
            rule.MinValue = minValue;
            rule.MaxValue = maxValue;
            rule.MaxAmount = max;
            rule.Priority = 10;
            return rule;
        }

        private static StreamerRule Likes(string id, string action, int every, double amount)
        {
            var rule = Rule(id, StreamerEventType.Like, action, amount);
            rule.Every = every;
            rule.MaxPerMinute = 30;
            return rule;
        }

        private static StreamerRule Command(string id, string command, string action, double amount, double userCooldown = 0, double cooldown = 0)
        {
            var rule = Rule(id, StreamerEventType.Comment, action, amount, userCooldown: userCooldown, cooldown: cooldown);
            rule.Match = command;
            rule.Priority = 5;
            return rule;
        }

        private static StreamerRule Rule(string id, StreamerEventType trigger, string action, double amount,
            AmountScaling scaling = AmountScaling.Fixed, double duration = 0, double userCooldown = 0, double cooldown = 0) =>
            new StreamerRule
            {
                Id = id,
                Name = id,
                Trigger = trigger,
                Action = action,
                Amount = amount,
                Scaling = scaling,
                DurationSeconds = duration,
                UserCooldownSeconds = userCooldown,
                CooldownSeconds = cooldown,
            };
    }
}
