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
        public readonly HashSet<string> UnlockedTools = new HashSet<string>();
        public readonly Dictionary<string, long> Stats = new Dictionary<string, long>();

        public string GameMode = "classic";
        public double PlayTime;
        public string LastEventText;
        /// <summary>Max voxels visited per frame by mass operations (events, explosions, reconstruction).</summary>
        public int VoxelBudgetPerFrame = 25_000;

        private readonly float[] _rareCooldown = new float[256];

        public int ToolIndex { get; private set; }
        public ToolDefinitionData CurrentTool => Tools[ToolIndex];

        public GameSession(MountainWorld world, Localizer loc, List<ToolDefinitionData> tools, ulong seed)
        {
            World = world;
            Loc = loc;
            Tools = tools;
            Bus = new EventBus();
            Scheduler = new VoxelOperationScheduler();
            Edits = new MountainEditService(world, Scheduler, seed);
            Destruction = new DestructionService(world);
            UnlockedTools.Add(tools[0].Id);
            world.State.Changed += OnMountainChanged;
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private void OnMountainChanged(MountainChanged c)
        {
            if (c.Delta < 0)
            {
                DestroyRate.Add(-c.Delta, Now);
                if (c.Source == MiningSource.Player) PlayerRate.Add(-c.Delta, Now);
            }
            else
            {
                RestoreRate.Add(c.Delta, Now);
            }
            if (c.Remaining <= 0 && c.Delta < 0)
                Notify(Loc.Get("hud.completed"), NotificationKind.Success);
        }

        public void Tick(float dt)
        {
            PlayTime += dt;
            Scheduler.Tick(VoxelBudgetPerFrame);
            double now = Now;
            DestroyRate.Advance(now);
            RestoreRate.Advance(now);
            PlayerRate.Advance(now);
        }

        /// <summary>Net units/second (destruction minus reconstruction) for the ETA estimate.</summary>
        public double NetRate => DestroyRate.Rate - RestoreRate.Rate;

        public bool SelectTool(int index)
        {
            if (index < 0 || index >= Tools.Count || !UnlockedTools.Contains(Tools[index].Id)) return false;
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
                if (UnlockedTools.Contains(Tools[i].Id))
                {
                    SelectTool(i);
                    return;
                }
            }
        }

        public void UnlockAllTools()
        {
            foreach (var t in Tools) UnlockedTools.Add(t.Id);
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
