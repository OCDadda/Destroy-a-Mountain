using System.Collections.Generic;
using DestroyAMountain.Core;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Localization;
using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.Bootstrap
{
    public enum NotificationKind
    {
        Info,
        Success,
        Rare,
        Warning,
        Event,
    }

    public readonly struct NotificationEvent
    {
        public readonly string Text;
        public readonly NotificationKind Kind;

        public NotificationEvent(string text, NotificationKind kind)
        {
            Text = text;
            Kind = kind;
        }
    }

    public readonly struct ToolChangedEvent
    {
        public readonly ToolDefinitionData Tool;
        public ToolChangedEvent(ToolDefinitionData tool) { Tool = tool; }
    }

    public readonly struct MountainReloadedEvent { }

    /// <summary>A hit on a material the equipped tool cannot damage.</summary>
    public readonly struct TooHardEvent
    {
        public readonly byte Material;
        public TooHardEvent(byte material) { Material = material; }
    }

    /// <summary>
    /// Runtime state of one play session (plain C#, no MonoBehaviour): world, services, tools,
    /// rate meters and statistics. Created by <see cref="GameBootstrapper"/> and passed explicitly
    /// to the components that need it (no global singletons).
    /// </summary>
    public sealed class GameSession
    {
        public readonly MountainWorld World;
        public readonly VoxelOperationScheduler Scheduler;
        public readonly MountainEditService Edits;
        public readonly DestructionService Destruction;
        public readonly Localizer Loc;
        public readonly EventBus Bus;
        public readonly RateTracker DestroyRate = new RateTracker(10);
        public readonly RateTracker RestoreRate = new RateTracker(10);
        public readonly RateTracker PlayerRate = new RateTracker(5);
        public readonly List<ToolDefinitionData> Tools;
        public readonly Dictionary<string, long> Stats = new Dictionary<string, long>();
        public readonly GameModeRules Rules;
        public readonly ProgressionService Progression;
        public readonly AutomationDriver Automation;

        public string GameMode => Rules.Id;
        /// <summary>Smoothed coins earned per second (HUD).</summary>
        public double CoinRate { get; private set; }
        public double PlayTime;
        public string LastEventText;
        /// <summary>Max voxels visited per frame by mass operations (events, explosions, reconstruction).</summary>
        public int VoxelBudgetPerFrame = 25_000;

        private readonly float[] _rareCooldown = new float[256];
        private float _tooHardCooldown;
        private double _coinSampleTime;
        private double _coinSampleTotal;

        public int ToolIndex { get; private set; }
        public ToolDefinitionData CurrentTool => Tools[ToolIndex];

        public GameSession(MountainWorld world, Localizer loc, List<ToolDefinitionData> tools, ulong seed, GameModeRules rules,
            MountainComposition composition)
        {
            World = world;
            Loc = loc;
            Tools = tools;
            Rules = rules ?? GameModeRules.Classic();
            Bus = new EventBus();
            Scheduler = new VoxelOperationScheduler();
            Edits = new MountainEditService(world, Scheduler, seed);
            Destruction = new DestructionService(world);
            Progression = new ProgressionService(Rules, world.Materials, tools);
            Automation = new AutomationDriver(world, Edits, composition != null ? composition.AverageResistance : 1.0, seed ^ 0xA5A5UL);
            Edits.Growth.AllowAboveInitial = Rules.AllowGrowthByDefault;
            Progression.ToolBought += OnToolBought;
            world.State.Changed += OnMountainChanged;
        }

        private void OnToolBought(ToolDefinitionData tool)
        {
            Notify(Loc.Format("event.tool_bought", Loc.Get(tool.NameKey)), NotificationKind.Success);
            SelectTool(tool.Id);
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private void OnMountainChanged(MountainChanged c)
        {
            if (c.Delta < 0)
            {
                Progression.Collect(c.Material, -c.Delta, c.Source);
                DestroyRate.Add(-c.Delta, Now);
                if (c.Source == MiningSource.Player) PlayerRate.Add(-c.Delta, Now);
            }
            else
            {
                RestoreRate.Add(c.Delta, Now);
            }
            if (c.Remaining <= 0 && c.Delta < 0)
            {
                Notify(Loc.Get("hud.completed"), NotificationKind.Success);
                if (World.Definition.Id == MountainPresets.TrainingHill().Id)
                    Notify(Loc.Format("event.travel_hint", Loc.Get(MountainPresets.BillionMountain().NameKey)), NotificationKind.Event);
            }
        }

        public void Tick(float dt)
        {
            PlayTime += dt;
            Automation.Tick(dt, Progression.AutomationDps);
            Scheduler.Tick(VoxelBudgetPerFrame);
            double now = Now;
            DestroyRate.Advance(now);
            RestoreRate.Advance(now);
            PlayerRate.Advance(now);
            if (now - _coinSampleTime >= 1.0)
            {
                double earned = Progression.TotalCoinsEarned;
                double rate = _coinSampleTime > 0 ? (earned - _coinSampleTotal) / (now - _coinSampleTime) : 0;
                CoinRate = CoinRate <= 0 ? rate : CoinRate + (rate - CoinRate) * 0.3;
                _coinSampleTime = now;
                _coinSampleTotal = earned;
            }
        }

        /// <summary>
        /// Credits automation for time spent with the game closed (needs research). Returns the units queued; the
        /// removal itself runs over the next frames through the scheduler, like any other mass operation.
        /// </summary>
        public long ApplyOfflineProgress(double elapsedSeconds)
        {
            double seconds = Progression.OfflineSeconds(elapsedSeconds);
            double dps = Progression.AutomationDps;
            if (seconds < 60 || dps <= 0) return 0;
            long units = Automation.AddLump(Automation.UnitsPerSecond(dps) * seconds);
            if (units > 0)
                Notify(Loc.Format("event.offline_progress", NumberFormatter.Duration(seconds), Loc.Numbers.Grouped(units)), NotificationKind.Success);
            return units;
        }

        /// <summary>Tells the player (at most every few seconds) that the target needs a better tool.</summary>
        public void ReportTooHard(byte material)
        {
            Bus.Publish(new TooHardEvent(material));
            float now = Time.unscaledTime;
            if (now < _tooHardCooldown) return;
            _tooHardCooldown = now + 3f;
            var def = World.Materials.Get(material);
            var tool = Progression.FirstToolAbleToMine(material);
            Notify(Loc.Format("hud.too_hard", def != null ? Loc.Get(def.LocalizationKey) : "?",
                tool != null ? Loc.Get(tool.NameKey) : "?"), NotificationKind.Warning);
        }

        /// <summary>Net units/second (destruction minus reconstruction) for the ETA estimate.</summary>
        public double NetRate => DestroyRate.Rate - RestoreRate.Rate;

        public bool SelectTool(int index)
        {
            if (index < 0 || index >= Tools.Count || !Progression.OwnsTool(Tools[index].Id)) return false;
            if (index == ToolIndex) return true;
            ToolIndex = index;
            Destruction.ResetCarry();
            Bus.Publish(new ToolChangedEvent(CurrentTool));
            return true;
        }

        public bool SelectTool(string id)
        {
            for (int i = 0; i < Tools.Count; i++) if (Tools[i].Id == id) return SelectTool(i);
            return false;
        }

        public void CycleTool(int direction)
        {
            for (int k = 1; k <= Tools.Count; k++)
            {
                int i = ((ToolIndex + direction * k) % Tools.Count + Tools.Count) % Tools.Count;
                if (Progression.OwnsTool(Tools[i].Id))
                {
                    SelectTool(i);
                    return;
                }
            }
        }

        /// <summary>Equips the best tool the player owns (after loading a save or buying).</summary>
        public void SelectBestTool()
        {
            var best = Progression.BestOwnedTool;
            if (best != null) SelectTool(best.Id);
        }

        public void Notify(string text, NotificationKind kind)
        {
            if (kind == NotificationKind.Event) LastEventText = text;
            Bus.Publish(new NotificationEvent(text, kind));
        }

        /// <summary>Announces rare materials at most once every few seconds per material.</summary>
        public bool TryAnnounceRare(byte materialId)
        {
            var def = World.Materials.Get(materialId);
            if (def == null || !def.AnnounceOnDiscovery) return false;
            float now = Time.unscaledTime;
            if (now < _rareCooldown[materialId]) return false;
            _rareCooldown[materialId] = now + 4f;
            AddStat("rare." + def.Key, 1);
            Notify(Loc.Format("event.rare_found", Loc.Get(def.LocalizationKey)), NotificationKind.Rare);
            return true;
        }

        public void AddStat(string key, long amount)
        {
            Stats.TryGetValue(key, out long v);
            Stats[key] = SafeMath.SaturatingAdd(v, amount);
        }
    }
}
