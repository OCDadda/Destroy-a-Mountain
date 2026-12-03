using System;
using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    /// <summary>Whether an action helps the streamer, gets in the way, or is only cosmetic (rankings, presets).</summary>
    public enum ActionCategory
    {
        Help = 0,
        Sabotage = 1,
        Neutral = 2,
    }

    /// <summary>
    /// What a viewer action may do to the game. This narrow surface is the ONLY way external events reach the
    /// game: there is no reflection, scripting or command execution behind it.
    /// </summary>
    public interface IStreamerActionContext
    {
        long InitialUnits { get; }
        double Now { get; }
        /// <summary>Removes units at a random surface spot (radius in voxels, -1 = default). Returns units queued.</summary>
        long DestroyBlocks(long units, int radius);
        /// <summary>Removes units around the spot the camera/player is looking at (falls back to a random spot).</summary>
        long DestroyNearPlayer(long units, int radius);
        /// <summary>Several simultaneous piles of destruction across the surface.</summary>
        long Avalanche(long units, int piles);
        /// <summary>Rebuilds destroyed material first, then grows the mountain if the streamer allows it.</summary>
        long AddBlocks(long units);
        long RestoreFraction(double fraction);
        bool ResetMountain();
        bool AddBuff(BuffKind kind, double multiplier, double seconds);
        /// <summary>Gives the streamer coins worth <paramref name="seconds"/> of their current income. Returns coins.</summary>
        double GrantIncome(double seconds);
        void ShakeCamera(float intensity);
        void Announce(string localizationKey, params object[] args);
    }

    /// <summary>One request to run an action, already sized by the rule engine.</summary>
    public readonly struct ActionInvocation
    {
        public readonly string ActionId;
        public readonly double Amount;
        public readonly double DurationSeconds;
        public readonly string ViewerName;
        public readonly StreamerEvent Event;

        public ActionInvocation(string actionId, double amount, double durationSeconds, string viewerName, StreamerEvent e)
        {
            ActionId = actionId;
            Amount = amount;
            DurationSeconds = durationSeconds;
            ViewerName = viewerName;
            Event = e;
        }
    }

    public readonly struct ActionOutcome
    {
        public readonly bool Executed;
        /// <summary>Mountain units affected (destroyed or added), 0 for buffs and cosmetic actions.</summary>
        public readonly long Units;
        public readonly string Reason;

        private ActionOutcome(bool ok, long units, string reason)
        {
            Executed = ok;
            Units = units;
            Reason = reason;
        }

        public static ActionOutcome Ok(long units = 0) => new ActionOutcome(true, units, null);
        public static ActionOutcome Fail(string reason) => new ActionOutcome(false, 0, reason);
    }

    /// <summary>Command pattern: one whitelisted action. Amount semantics and limits are declared up front.</summary>
    public abstract class StreamerAction
    {
        public abstract string Id { get; }
        public abstract ActionCategory Category { get; }
        /// <summary>Localization key of the action's display name.</summary>
        public string NameKey => "action." + Id.ToLowerInvariant();
        /// <summary>Unit of <see cref="ActionInvocation.Amount"/>: localization key ("blocks", "percent", "multiplier"...).</summary>
        public virtual string AmountUnitKey => "streamer.unit.blocks";
        public virtual double MinAmount => 1;
        public virtual double MaxAmount => 1_000_000_000;
        public virtual double DefaultAmount => 1000;
        public virtual bool UsesDuration => false;
        public virtual double DefaultDuration => 0;
        /// <summary>Destructive enough that the streamer must opt in explicitly (config flag).</summary>
        public virtual bool RequiresConfirmation => false;
        /// <summary>False when the amount is a multiplier or a switch: rules cannot scale it with count/value.</summary>
        public virtual bool Scalable => true;
        /// <summary>True when the amount is mountain units (capped per action by the streamer config).</summary>
        public bool AffectsUnits => AmountUnitKey == "streamer.unit.blocks";

        public double ClampAmount(double amount) =>
            double.IsNaN(amount) ? MinAmount : Math.Max(MinAmount, Math.Min(MaxAmount, amount));

        public abstract ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv);

        protected static long Units(double amount) => amount >= long.MaxValue ? long.MaxValue : (long)Math.Floor(amount);
    }

    /// <summary>The whitelist. Rules can only name actions registered here; unknown ids are rejected.</summary>
    public sealed class ActionRegistry
    {
        private readonly Dictionary<string, StreamerAction> _actions = new Dictionary<string, StreamerAction>(StringComparer.OrdinalIgnoreCase);
        private readonly List<StreamerAction> _ordered = new List<StreamerAction>();

        public IReadOnlyList<StreamerAction> All => _ordered;

        public void Register(StreamerAction action)
        {
            if (action == null || _actions.ContainsKey(action.Id)) throw new ArgumentException("Invalid or duplicate action");
            _actions[action.Id] = action;
            _ordered.Add(action);
        }

        public bool TryGet(string id, out StreamerAction action)
        {
            action = null;
            return !string.IsNullOrEmpty(id) && _actions.TryGetValue(id, out action);
        }

        public bool Contains(string id) => TryGet(id, out _);

        public static ActionRegistry CreateDefault()
        {
            var r = new ActionRegistry();
            r.Register(new DestroyBlocksAction());
            r.Register(new ExplosionAction());
            r.Register(new LaserAction());
            r.Register(new AvalancheAction());
            r.Register(new DamageBoostAction());
            r.Register(new AutomationBoostAction());
            r.Register(new IncomeBonusAction());
            r.Register(new AddBlocksAction());
            r.Register(new RestorePercentAction());
            r.Register(new SlowToolsAction());
            r.Register(new FreezeMinersAction());
            r.Register(new ResetMountainAction());
            r.Register(new ShakeCameraAction());
            r.Register(new ShowMessageAction());
            return r;
        }
    }

    // ------------------------------------------------------------------ help

    public sealed class DestroyBlocksAction : StreamerAction
    {
        public const string ActionId = "DESTROY_BLOCKS";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.DestroyBlocks(Units(inv.Amount), -1);
            if (u <= 0) return ActionOutcome.Fail("busy");
            ctx.Announce("event.destroyed_blocks", inv.ViewerName, u);
            return ActionOutcome.Ok(u);
        }
    }

    /// <summary>Crater where the player is looking: viewers "throw a bomb" at the streamer's spot.</summary>
    public sealed class ExplosionAction : StreamerAction
    {
        public const string ActionId = "EXPLOSION";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override double MaxAmount => 50_000_000;
        public override double DefaultAmount => 5000;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.DestroyNearPlayer(Units(inv.Amount), 10);
            if (u <= 0) return ActionOutcome.Fail("busy");
            ctx.ShakeCamera(0.35f);
            ctx.Announce("event.explosion", inv.ViewerName, u);
            return ActionOutcome.Ok(u);
        }
    }

    public sealed class LaserAction : StreamerAction
    {
        public const string ActionId = "ACTIVATE_LASER";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override double DefaultAmount => 1_000_000;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.DestroyBlocks(Units(inv.Amount), 40);
            if (u <= 0) return ActionOutcome.Fail("busy");
            ctx.ShakeCamera(0.6f);
            ctx.Announce("event.laser", inv.ViewerName, u);
            return ActionOutcome.Ok(u);
        }
    }

    public sealed class AvalancheAction : StreamerAction
    {
        public const string ActionId = "TRIGGER_AVALANCHE";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override double DefaultAmount => 250_000;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.Avalanche(Units(inv.Amount), 6);
            if (u <= 0) return ActionOutcome.Fail("busy");
            ctx.ShakeCamera(0.8f);
            ctx.Announce("event.avalanche", inv.ViewerName, u);
            return ActionOutcome.Ok(u);
        }
    }

    public sealed class DamageBoostAction : StreamerAction
    {
        public const string ActionId = "DAMAGE_BOOST";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.multiplier";
        public override double MinAmount => 1.1;
        public override double MaxAmount => 5;
        public override double DefaultAmount => 2;
        public override bool UsesDuration => true;
        public override double DefaultDuration => 30;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            if (!ctx.AddBuff(BuffKind.ToolDamage, inv.Amount, inv.DurationSeconds)) return ActionOutcome.Fail("limit");
            ctx.Announce("event.damage_boost", inv.ViewerName, inv.Amount.ToString("0.#"), (int)inv.DurationSeconds);
            return ActionOutcome.Ok();
        }
    }

    public sealed class AutomationBoostAction : StreamerAction
    {
        public const string ActionId = "AUTOMATION_BOOST";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.multiplier";
        public override double MinAmount => 1.1;
        public override double MaxAmount => 5;
        public override double DefaultAmount => 2;
        public override bool UsesDuration => true;
        public override double DefaultDuration => 60;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            if (!ctx.AddBuff(BuffKind.Automation, inv.Amount, inv.DurationSeconds)) return ActionOutcome.Fail("limit");
            ctx.Announce("event.automation_boost", inv.ViewerName, inv.Amount.ToString("0.#"), (int)inv.DurationSeconds);
            return ActionOutcome.Ok();
        }
    }

    /// <summary>In-game coins worth N seconds of the streamer's current income. Virtual currency only.</summary>
    public sealed class IncomeBonusAction : StreamerAction
    {
        public const string ActionId = "INCOME_BONUS";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Help;
        public override string AmountUnitKey => "streamer.unit.seconds_income";
        public override double MaxAmount => 3600;
        public override double DefaultAmount => 30;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            double coins = ctx.GrantIncome(inv.Amount);
            if (coins <= 0) return ActionOutcome.Fail("no income yet");
            ctx.Announce("event.income_bonus", inv.ViewerName, (long)coins);
            return ActionOutcome.Ok();
        }
    }

    // ------------------------------------------------------------------ sabotage

    public sealed class AddBlocksAction : StreamerAction
    {
        public const string ActionId = "ADD_BLOCKS";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Sabotage;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.AddBlocks(Units(inv.Amount));
            if (u <= 0) return ActionOutcome.Fail("busy");
            ctx.Announce("event.added_blocks", inv.ViewerName, u);
            return ActionOutcome.Ok(u);
        }
    }

    /// <summary>Restores a percentage (0.1–25) of the ORIGINAL mountain. Never grows it.</summary>
    public sealed class RestorePercentAction : StreamerAction
    {
        public const string ActionId = "RESTORE_PERCENT";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Sabotage;
        public override string AmountUnitKey => "streamer.unit.percent";
        public override double MinAmount => 0.1;
        public override double MaxAmount => 25;
        public override double DefaultAmount => 1;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            long u = ctx.RestoreFraction(inv.Amount / 100.0);
            if (u <= 0) return ActionOutcome.Fail("nothing to restore");
            ctx.Announce("event.restored_percent", inv.ViewerName, inv.Amount.ToString("0.#"));
            return ActionOutcome.Ok(u);
        }
    }

    public sealed class SlowToolsAction : StreamerAction
    {
        public const string ActionId = "SLOW_TOOLS";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Sabotage;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.multiplier";
        public override double MinAmount => 0.25;
        public override double MaxAmount => 0.9;
        public override double DefaultAmount => 0.5;
        public override bool UsesDuration => true;
        public override double DefaultDuration => 20;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            if (!ctx.AddBuff(BuffKind.ToolDamage, inv.Amount, inv.DurationSeconds)) return ActionOutcome.Fail("limit");
            ctx.Announce("event.slow_tools", inv.ViewerName, (int)inv.DurationSeconds);
            return ActionOutcome.Ok();
        }
    }

    public sealed class FreezeMinersAction : StreamerAction
    {
        public const string ActionId = "FREEZE_MINERS";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Sabotage;
        public override string AmountUnitKey => "streamer.unit.seconds";
        public override double MinAmount => 5;
        public override double MaxAmount => 120;
        public override double DefaultAmount => 15;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            if (!ctx.AddBuff(BuffKind.Automation, 0, inv.Amount)) return ActionOutcome.Fail("limit");
            ctx.Announce("event.freeze_miners", inv.ViewerName, (int)inv.Amount);
            return ActionOutcome.Ok();
        }
    }

    /// <summary>Full reset. Only runs when the streamer explicitly enabled it in the configuration.</summary>
    public sealed class ResetMountainAction : StreamerAction
    {
        public const string ActionId = "RESET_MOUNTAIN";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Sabotage;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.none";
        public override double MinAmount => 1;
        public override double MaxAmount => 1;
        public override double DefaultAmount => 1;
        public override bool RequiresConfirmation => true;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            if (!ctx.ResetMountain()) return ActionOutcome.Fail("busy");
            ctx.ShakeCamera(1f);
            ctx.Announce("event.viewer_reset", inv.ViewerName);
            return ActionOutcome.Ok();
        }
    }

    // ------------------------------------------------------------------ neutral

    public sealed class ShakeCameraAction : StreamerAction
    {
        public const string ActionId = "SHAKE_CAMERA";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Neutral;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.intensity";
        public override double MinAmount => 0.1;
        public override double MaxAmount => 1;
        public override double DefaultAmount => 0.5;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            ctx.ShakeCamera((float)inv.Amount);
            return ActionOutcome.Ok();
        }
    }

    /// <summary>Shows the viewer's (sanitised) message or a thank-you in the event feed.</summary>
    public sealed class ShowMessageAction : StreamerAction
    {
        public const string ActionId = "SHOW_MESSAGE";
        public override string Id => ActionId;
        public override ActionCategory Category => ActionCategory.Neutral;
        public override bool Scalable => false;
        public override string AmountUnitKey => "streamer.unit.none";
        public override double MinAmount => 1;
        public override double MaxAmount => 1;
        public override double DefaultAmount => 1;
        public override ActionOutcome Execute(IStreamerActionContext ctx, in ActionInvocation inv)
        {
            var e = inv.Event;
            if (e != null && e.Type == StreamerEventType.Comment && !string.IsNullOrEmpty(e.Text))
                ctx.Announce("event.viewer_message", inv.ViewerName, e.Text);
            else
                ctx.Announce("event.viewer_thanks", inv.ViewerName);
            return ActionOutcome.Ok();
        }
    }
}
