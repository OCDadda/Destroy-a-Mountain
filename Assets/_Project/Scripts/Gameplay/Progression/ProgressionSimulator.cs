using System;
using System.Collections.Generic;
using System.Text;
using DestroyAMountain.Core;
using DestroyAMountain.Mountain;
using DestroyAMountain.Voxels;

namespace DestroyAMountain.Gameplay
{
    public sealed class SimulationSettings
    {
        /// <summary>Fraction of the time the player is actually hitting the mountain (walking, aiming, menus).</summary>
        public double ActiveFraction = 0.75;
        /// <summary>Fraction of the spill sphere that is solid when digging into a surface.</summary>
        public double SphereFill = 0.5;
        public double StepSeconds = 2;
        public double MaxSeconds = 300 * 3600;
        /// <summary>Re-plan the next purchase at least this often (composition changes while digging).</summary>
        public double ReplanSeconds = 60;
        /// <summary>Player keeps mining (false = idle: automation only).</summary>
        public bool PlayerActive = true;
    }

    public readonly struct SimulationEvent
    {
        public readonly double Seconds;
        public readonly string Text;

        public SimulationEvent(double seconds, string text)
        {
            Seconds = seconds;
            Text = text;
        }
    }

    public sealed class SimulationReport
    {
        public readonly List<SimulationEvent> Events = new List<SimulationEvent>();
        public readonly Dictionary<string, double> Milestones = new Dictionary<string, double>();
        public double StartSeconds;
        public double EndSeconds;
        public bool Completed;
        public int Purchases;
        /// <summary>Longest time without any purchase (pacing: there should always be something to buy soon).</summary>
        public double LongestGapBetweenPurchases;
        internal double LastPurchaseAt = double.NaN;

        public double Duration => EndSeconds - StartSeconds;

        public double MilestoneOrInfinity(string key) => Milestones.TryGetValue(key, out double t) ? t : double.PositiveInfinity;

        internal void Mark(string key, double t, string text = null)
        {
            if (Milestones.ContainsKey(key)) return;
            Milestones[key] = t;
            if (text != null) Events.Add(new SimulationEvent(t, text));
        }

        public string Format(bool purchases = false)
        {
            var sb = new StringBuilder();
            foreach (var e in Events)
            {
                if (!purchases && e.Text.StartsWith("buy ", StringComparison.Ordinal)) continue;
                sb.Append(NumberFormatter.Duration(e.Seconds).PadLeft(10)).Append("  ").AppendLine(e.Text);
            }
            sb.Append("purchases: ").Append(Purchases).Append("  longest gap: ").Append(NumberFormatter.Duration(LongestGapBetweenPurchases)).Append("  completed: ").Append(Completed)
              .Append(" in ").Append(NumberFormatter.Duration(Duration));
            return sb.ToString();
        }
    }

    /// <summary>
    /// Headless balancing simulator. Models a player who mines continuously (at <see cref="SimulationSettings.ActiveFraction"/>)
    /// from the surface inwards (<see cref="MountainComposition"/> layers), sells everything and always buys the
    /// purchase with the best "time to afford + payback" score. It is deliberately simple: it answers "how long until
    /// X?" well enough to tune prices, and runs in well under a second for 100+ hours of game time.
    /// </summary>
    public static class ProgressionSimulator
    {
        private enum Kind { Tool, Upgrade, Tech, Miner }

        private struct Candidate
        {
            public Kind Kind;
            public string Id;
            public double Price;
            public double Score;
        }

        public static SimulationReport Run(ProgressionService prog, MountainComposition comp, SimulationSettings settings = null,
            double startSeconds = 0, string label = null)
        {
            if (prog == null) throw new ArgumentNullException(nameof(prog));
            if (comp == null) throw new ArgumentNullException(nameof(comp));
            settings = settings ?? new SimulationSettings();
            var report = new SimulationReport { StartSeconds = startSeconds };
            var sim = new State(prog, comp, settings);

            double t = startSeconds;
            double nextPlan = t;
            Candidate? target = null;
            double total = comp.TotalUnits;
            int[] percents = { 10, 25, 50, 75, 100 };
            int nextPercent = 0;
            report.Events.Add(new SimulationEvent(t, "start " + (label ?? "mountain") + " (" + NumberFormatter.English.Grouped((long)total) + " units)"));

            while (t - startSeconds < settings.MaxSeconds)
            {
                // ---- shopping ----
                if (target == null || t >= nextPlan)
                {
                    target = Plan(prog, sim);
                    nextPlan = t + settings.ReplanSeconds;
                }
                int guard = 0;
                while (target.HasValue && prog.Coins >= target.Value.Price && guard++ < 64)
                {
                    var c = target.Value;
                    if (Buy(prog, c) != PurchaseResult.Ok) { target = null; break; }
                    report.Purchases++;
                    double since = double.IsNaN(report.LastPurchaseAt) ? t - startSeconds : t - report.LastPurchaseAt;
                    if (since > report.LongestGapBetweenPurchases) report.LongestGapBetweenPurchases = since;
                    report.LastPurchaseAt = t;
                    report.Events.Add(new SimulationEvent(t, "buy " + c.Kind.ToString().ToLowerInvariant() + " " + c.Id +
                        (c.Kind == Kind.Upgrade ? " L" + prog.UpgradeLevel(c.Id) : c.Kind == Kind.Miner ? " #" + prog.MinerCount(c.Id) : "") +
                        " for " + NumberFormatter.English.Compact(c.Price)));
                    if (report.Purchases == 1) report.Mark("first_purchase", t - startSeconds, "first purchase: " + c.Id);
                    if (c.Kind == Kind.Tool) report.Mark("tool:" + c.Id, t - startSeconds, "tool " + c.Id);
                    if (c.Kind == Kind.Miner) report.Mark("first_miner", t - startSeconds, "first miner: " + c.Id);
                    if (c.Kind == Kind.Miner) report.Mark("miner:" + c.Id, t - startSeconds);
                    if (c.Kind == Kind.Tech) report.Mark("first_tech", t - startSeconds, "first research: " + c.Id);
                    target = Plan(prog, sim);
                    nextPlan = t + settings.ReplanSeconds;
                }

                // ---- mining ----
                double dt = settings.StepSeconds;
                sim.Advance(dt);
                if (!prog.AutoSell) prog.SellAll();
                t += dt;

                double done = sim.Consumed / total;
                while (nextPercent < percents.Length && done * 100 >= percents[nextPercent] - 1e-6)
                {
                    report.Mark("pct:" + percents[nextPercent], t - startSeconds, percents[nextPercent] + "% destroyed | coins/s " +
                        NumberFormatter.English.Compact(sim.Income(prog)) + " | player " + NumberFormatter.English.Compact(prog.ToolDps(prog.BestOwnedTool)) +
                        " dps | auto " + NumberFormatter.English.Compact(prog.AutomationDps) + " dps");
                    nextPercent++;
                }
                if (sim.IsEmpty)
                {
                    report.Completed = true;
                    break;
                }
            }
            report.EndSeconds = t;
            report.Events.Add(new SimulationEvent(t, (report.Completed ? "completed " : "stopped ") + (label ?? "mountain") +
                " | coins earned " + NumberFormatter.English.Compact(prog.TotalCoinsEarned) +
                " | tool " + prog.BestOwnedTool.Id + " | miners " + prog.TotalMiners +
                " | player " + NumberFormatter.English.Compact(prog.ToolDps(prog.BestOwnedTool)) + " dps" +
                " | auto " + NumberFormatter.English.Compact(prog.AutomationDps) + " dps"));
            return report;
        }

        // ------------------------------------------------------------------ planning

        private static Candidate? Plan(ProgressionService prog, State sim)
        {
            double baseIncome = Math.Max(1e-6, sim.Income(prog));
            Candidate? best = null;
            var snapshot = prog.Export();
            void Consider(Kind kind, string id, double price)
            {
                if (double.IsInfinity(price) || double.IsNaN(price)) return;
                var gain = Gain(prog, snapshot, sim, kind, id, baseIncome);
                if (gain <= 0) return;
                double wait = Math.Max(0, price - prog.Coins) / baseIncome;
                double score = wait + price / gain;
                if (best == null || score < best.Value.Score)
                    best = new Candidate { Kind = kind, Id = id, Price = price, Score = score };
            }

            var next = prog.NextTool;
            if (next != null && prog.IsToolUnlockable(next)) Consider(Kind.Tool, next.Id, prog.ToolPrice(next));
            foreach (var u in prog.Upgrades)
                if (prog.IsUpgradeVisible(u) && prog.UpgradeLevel(u.Id) < u.MaxLevel) Consider(Kind.Upgrade, u.Id, prog.UpgradePrice(u));
            foreach (var n in prog.Tech)
                if (!prog.HasTech(n.Id) && prog.PrerequisitesMet(n)) Consider(Kind.Tech, n.Id, prog.TechPrice(n));
            foreach (var m in prog.Miners)
                if (prog.IsMinerVisible(m)) Consider(Kind.Miner, m.Id, prog.MinerPrice(m));
            return best;
        }

        /// <summary>Income gained by a purchase, measured on a throwaway copy (prices don't matter there).</summary>
        private static double Gain(ProgressionService prog, ProgressionSaveData snapshot, State sim, Kind kind, string id, double baseIncome)
        {
            var copy = new ProgressionService(prog.Rules, prog.Materials, prog.Tools, prog.Upgrades, prog.Tech, prog.Miners);
            copy.Import(snapshot);
            copy.AddCoins(1e300); // afford anything
            if (Buy(copy, new Candidate { Kind = kind, Id = id }) != PurchaseResult.Ok) return 0;
            double gain = sim.Income(copy) - baseIncome;
            // Research and upgrades that unlock nothing measurable now (auto-sell, offline) are not worth it to the sim.
            return gain;
        }

        private static PurchaseResult Buy(ProgressionService prog, Candidate c)
        {
            switch (c.Kind)
            {
                case Kind.Tool: return prog.BuyTool(c.Id);
                case Kind.Upgrade: return prog.BuyUpgrade(c.Id);
                case Kind.Tech: return prog.BuyTech(c.Id);
                default: return prog.BuyMiner(c.Id);
            }
        }

        // ------------------------------------------------------------------ mountain model

        private sealed class State
        {
            private readonly ProgressionService _prog;
            private readonly MountainComposition _comp;
            private readonly SimulationSettings _s;
            private readonly List<byte> _ids = new List<byte>();
            private readonly double[] _layer = new double[256];
            private readonly double[] _locked = new double[256];
            private int _layerIndex = -1;

            public double Consumed;
            public bool IsEmpty { get; private set; }

            public State(ProgressionService prog, MountainComposition comp, SimulationSettings s)
            {
                _prog = prog;
                _comp = comp;
                _s = s;
                foreach (var m in prog.Materials.All) _ids.Add(m.Id);
                NextLayer();
            }

            private bool NextLayer()
            {
                while (++_layerIndex < _comp.Layers.Count)
                {
                    var l = _comp.Layers[_layerIndex];
                    if (l.Total <= 0) continue;
                    foreach (var id in _ids) _layer[id] += l.Units[id];
                    return true;
                }
                return false;
            }

            private double Sum(double[] a)
            {
                double s = 0;
                foreach (var id in _ids) s += a[id];
                return s;
            }

            /// <summary>Damage per second the player really applies (area limits big hits on low-density mountains).</summary>
            public double PlayerDps(ProgressionService p)
            {
                if (!_s.PlayerActive) return 0;
                var tool = p.BestOwnedTool;
                double dps = p.ToolDps(tool);
                if (tool.Mode == ToolUseMode.Swing)
                {
                    double avgRes = MineableAverage(p, tool, true);
                    double hitCap = SphereOffsets.Get(p.ToolSpillRadius(tool)).Length * _s.SphereFill * _comp.UnitsPerVoxel * avgRes;
                    double perHit = p.ToolDamage(tool) * p.ExpectedCritFactor;
                    if (perHit > hitCap) dps *= hitCap / perHit;
                }
                return dps * _s.ActiveFraction;
            }

            /// <summary>Average resistance (or coins per damage when !resistance) of what the player can mine now.</summary>
            private double MineableAverage(ProgressionService p, ToolDefinitionData tool, bool resistance)
            {
                double units = 0, res = 0;
                foreach (var id in _ids)
                {
                    if (!p.CanMine(tool, id)) continue;
                    double u = _layer[id] + _locked[id];
                    units += u;
                    res += u * p.Materials.ResistanceOf(id);
                }
                if (units <= 0) return 1;
                return res / units;
            }

            /// <summary>Coins per second with the current composition (player + automation).</summary>
            public double Income(ProgressionService p)
            {
                var tool = p.BestOwnedTool;
                double pUnits = 0, pRes = 0, pCoins = 0, aUnits = 0, aRes = 0, aCoins = 0;
                foreach (var id in _ids)
                {
                    double res = p.Materials.ResistanceOf(id);
                    double coins = p.YieldOf(id, MiningSource.Player) * p.SellValueOf(id);
                    double layerUnits = _layer[id];
                    double all = layerUnits + _locked[id];
                    aUnits += all;
                    aRes += all * res;
                    aCoins += all * p.YieldOf(id, MiningSource.Automation) * p.SellValueOf(id);
                    if (!p.CanMine(tool, id)) continue;
                    pUnits += all;
                    pRes += all * res;
                    pCoins += all * coins;
                }
                double income = 0;
                if (pRes > 0) income += PlayerDps(p) * pCoins / pRes;
                if (aRes > 0) income += p.AutomationDps * aCoins / aRes;
                return income;
            }

            public void Advance(double dt)
            {
                var p = _prog;
                var tool = p.BestOwnedTool;
                double playerDamage = PlayerDps(p) * dt;
                double autoDamage = p.AutomationDps * dt;
                int guard = 0;
                while ((playerDamage > 1e-9 || autoDamage > 1e-9) && guard++ < 1000)
                {
                    // Locked ores become mineable once the tool tier allows: the player takes them first.
                    double lockedMineable = 0;
                    foreach (var id in _ids) if (p.CanMine(tool, id)) lockedMineable += _locked[id];
                    if (playerDamage > 1e-9 && lockedMineable > 0)
                        playerDamage = Consume(_locked, playerDamage, id => p.CanMine(tool, id), MiningSource.Player);
                    if (autoDamage > 1e-9)
                    {
                        if (Sum(_locked) > 0) autoDamage = Consume(_locked, autoDamage, id => true, MiningSource.Automation);
                        if (autoDamage > 1e-9) autoDamage = Consume(_layer, autoDamage, id => true, MiningSource.Automation);
                    }
                    if (playerDamage > 1e-9) playerDamage = Consume(_layer, playerDamage, id => p.CanMine(tool, id), MiningSource.Player);

                    // Layer done for the player? Leave what it cannot mine behind and dig deeper.
                    double mineableLeft = 0;
                    foreach (var id in _ids) if (p.CanMine(tool, id)) mineableLeft += _layer[id];
                    if (mineableLeft <= 1e-9)
                    {
                        foreach (var id in _ids)
                        {
                            _locked[id] += _layer[id];
                            _layer[id] = 0;
                        }
                        if (!NextLayer())
                        {
                            if (Sum(_locked) <= 1e-6)
                            {
                                IsEmpty = true;
                                return;
                            }
                            if (autoDamage <= 1e-9) break; // waiting for a better tool or automation
                        }
                    }
                    else if (playerDamage <= 1e-9 && autoDamage <= 1e-9)
                    {
                        break;
                    }
                }
                if (Sum(_layer) <= 1e-6 && Sum(_locked) <= 1e-6 && _layerIndex >= _comp.Layers.Count) IsEmpty = true;
            }

            /// <summary>Spends damage on a pool proportionally to its composition. Returns unspent damage.</summary>
            private double Consume(double[] pool, double damage, Func<byte, bool> allowed, MiningSource source)
            {
                double units = 0, res = 0;
                foreach (var id in _ids)
                {
                    if (!allowed(id) || pool[id] <= 0) continue;
                    units += pool[id];
                    res += pool[id] * _prog.Materials.ResistanceOf(id);
                }
                if (units <= 0 || res <= 0) return damage;
                double avgRes = res / units;
                double take = Math.Min(units, damage / avgRes);
                double fraction = take / units;
                foreach (var id in _ids)
                {
                    if (!allowed(id) || pool[id] <= 0) continue;
                    double u = pool[id] * fraction;
                    pool[id] -= u;
                    if (pool[id] < 1e-9) pool[id] = 0;
                    Consumed += u;
                    _prog.Collect(id, u, source);
                }
                return damage - take * avgRes;
            }
        }
    }
}
