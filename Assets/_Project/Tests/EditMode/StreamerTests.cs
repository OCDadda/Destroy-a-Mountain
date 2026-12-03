using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DestroyAMountain.Gameplay;
using DestroyAMountain.Mountain;
using DestroyAMountain.Streamer;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public sealed class StreamerTests
    {
        /// <summary>Records every call; time is set by the test.</summary>
        private sealed class FakeContext : IStreamerActionContext
        {
            public double Time;
            public long Initial = 1_000_000_000;
            public long Destroyed, Added;
            public int Resets, Shakes, Announcements, DestroyCalls;
            public readonly BuffTracker Buffs = new BuffTracker();
            public double Income;
            public long InitialUnits => Initial;
            public double Now => Time;
            public long DestroyBlocks(long units, int radius) { DestroyCalls++; Destroyed += units; return units; }
            public long DestroyNearPlayer(long units, int radius) { DestroyCalls++; Destroyed += units; return units; }
            public long Avalanche(long units, int piles) { DestroyCalls++; Destroyed += units; return units; }
            public long AddBlocks(long units) { Added += units; return units; }
            public long RestoreFraction(double fraction) { long u = (long)(Initial * fraction); Added += u; return u; }
            public bool ResetMountain() { Resets++; return true; }
            public bool AddBuff(BuffKind kind, double multiplier, double seconds) => Buffs.Add(kind, multiplier, seconds, Time);
            public double GrantIncome(double seconds) { Income += seconds; return seconds; }
            public void ShakeCamera(float intensity) => Shakes++;
            public void Announce(string key, params object[] args) => Announcements++;
        }

        private static StreamerConfig Config(params StreamerRule[] rules) => new StreamerConfig { Rules = rules.ToList(), Preset = RulePresets.Custom };

        private static StreamerRule Rule(StreamerEventType t, string action, double amount, AmountScaling s = AmountScaling.Fixed) =>
            new StreamerRule { Id = action.ToLowerInvariant(), Name = action, Trigger = t, Action = action, Amount = amount, Scaling = s };

        // ------------------------------------------------------------------ input safety

        [Test]
        public void Sanitize_StripsMarkupAndControlChars_AndClampsNumbers()
        {
            var e = new StreamerEvent
            {
                Type = StreamerEventType.Gift,
                UserName = "<color=red>Bad</color>\n\tGuy" + new string('x', 100),
                Count = -5,
                Value = double.PositiveInfinity,
                Text = "hi\u0000there",
            };
            Assert.IsTrue(e.Sanitize(out _));
            StringAssert.DoesNotContain("<", e.UserName);
            StringAssert.DoesNotContain(">", e.UserName);
            Assert.LessOrEqual(e.UserName.Length, StreamerEvent.MaxNameLength);
            Assert.AreEqual(1, e.Count);
            Assert.AreEqual(0, e.Value);
            Assert.AreEqual("hi there", e.Text);
            Assert.AreEqual(e.UserName, e.UserId, "missing user id falls back to the name");

            var bad = new StreamerEvent { Type = (StreamerEventType)99 };
            Assert.IsFalse(bad.Sanitize(out _));
        }

        [Test]
        public void Deduplicator_DropsRepeatsInsideWindow_AndForgetsAfter()
        {
            var d = new EventDeduplicator(windowSeconds: 10, maxEntries: 3);
            Assert.IsFalse(d.IsDuplicate("a", 0));
            Assert.IsTrue(d.IsDuplicate("a", 5));
            Assert.IsFalse(d.IsDuplicate("a", 11), "expired ids are forgotten");
            Assert.IsFalse(d.IsDuplicate(null, 11), "events without id are never duplicates");
            Assert.IsFalse(d.IsDuplicate(null, 11));
            d.IsDuplicate("b", 12);
            d.IsDuplicate("c", 12);
            d.IsDuplicate("e", 12);
            Assert.LessOrEqual(d.Count, 3, "memory is bounded");
            Assert.AreEqual(1, d.DuplicatesDropped);
        }

        [Test]
        public void Queue_IsBounded_AndThreadSafe()
        {
            var q = new StreamerEventQueue(capacity: 5000);
            Parallel.For(0, 8, _ =>
            {
                for (int i = 0; i < 1000; i++) q.TryEnqueue(new StreamerEvent());
            });
            Assert.AreEqual(5000, q.Count);
            Assert.AreEqual(5000, q.Accepted);
            Assert.AreEqual(3000, q.Dropped);
            var list = new List<StreamerEvent>();
            Assert.AreEqual(200, q.Drain(list, 200));
            Assert.AreEqual(4800, q.Clear());
            Assert.AreEqual(0, q.Count);
        }

        [Test]
        public void RateLimiter_AllowsBurstThenSustainedRate()
        {
            var r = new RateLimiter(perSecond: 10, burst: 5);
            int ok = 0;
            for (int i = 0; i < 20; i++) if (r.TryTake(0)) ok++;
            Assert.AreEqual(5, ok);
            Assert.IsTrue(r.TryTake(0.1));
            Assert.IsFalse(r.TryTake(0.1));
        }

        [Test]
        public void ApiParser_AcceptsObjectsAndArrays_RejectsJunk()
        {
            var list = new List<StreamerEvent>();
            Assert.IsTrue(StreamerJson.TryParseEvents("{\"type\":\"gift\",\"user\":\"Ana\",\"value\":5,\"count\":3,\"id\":\"x1\"}", list, out int invalid, out _));
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(0, invalid);
            Assert.AreEqual(15, list[0].TotalValue);
            Assert.AreEqual("x1", list[0].EventId);

            list.Clear();
            Assert.IsTrue(StreamerJson.TryParseEvents("[{\"type\":\"like\",\"count\":\"50\"},{\"type\":\"exec\",\"text\":\"rm -rf\"},42]", list, out invalid, out _));
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(50, list[0].Count);
            Assert.AreEqual(2, invalid, "unknown types and non-objects are skipped");

            Assert.IsFalse(StreamerJson.TryParseEvents("not json", list, out _, out _));
            Assert.IsFalse(StreamerJson.TryParseEvents("\"str\"", list, out _, out _));
            var tooMany = "[" + string.Join(",", Enumerable.Repeat("{\"type\":\"like\"}", StreamerJson.MaxEventsPerRequest + 1)) + "]";
            Assert.IsFalse(StreamerJson.TryParseEvents(tooMany, list, out _, out _));
            Assert.IsFalse(StreamerJson.TryParseEvents(new string(' ', 10) + new string('[', 100) + new string(']', 100), list, out _, out _), "deep nesting");
        }

        [Test]
        public void TokenCompare_And_Generation()
        {
            string t = StreamerJson.NewToken();
            Assert.GreaterOrEqual(t.Length, 30);
            Assert.AreNotEqual(t, StreamerJson.NewToken());
            Assert.IsTrue(StreamerJson.TokenEquals(t, t));
            Assert.IsFalse(StreamerJson.TokenEquals(t, t.Substring(1)));
            Assert.IsFalse(StreamerJson.TokenEquals(t, null));
            Assert.IsFalse(StreamerJson.TokenEquals("", ""));
        }

        // ------------------------------------------------------------------ config

        [Test]
        public void AllPresets_UseOnlyWhitelistedActions_AndSurviveValidation()
        {
            var registry = ActionRegistry.CreateDefault();
            Assert.GreaterOrEqual(registry.All.Count, 10);
            foreach (var preset in RulePresets.All)
            {
                var c = new StreamerConfig { Preset = preset, Rules = RulePresets.Create(preset) };
                int before = c.Rules.Count;
                var problems = StreamerConfigValidator.Sanitize(c, registry);
                Assert.IsEmpty(problems, preset + ": " + string.Join("; ", problems));
                Assert.AreEqual(before, c.Rules.Count, preset);
                Assert.IsFalse(c.Rules.Any(r => r.Action == ResetMountainAction.ActionId), preset + " must not reset the mountain");
            }
        }

        [Test]
        public void ConfigJson_RoundTrips_AndRejectsUnknownActionsAndTypeNames()
        {
            var registry = ActionRegistry.CreateDefault();
            var c = RulePresets.DefaultConfig();
            c.ApiToken = "secret";
            string json = StreamerJson.SerializeConfig(c);
            var back = StreamerJson.DeserializeConfig(json, registry, out var problems);
            Assert.IsEmpty(problems);
            Assert.AreEqual(c.Rules.Count, back.Rules.Count);
            Assert.AreEqual(c.Rules[0].Action, back.Rules[0].Action);
            Assert.AreEqual(c.Rules[0].Scaling, back.Rules[0].Scaling);

            string evil = "{\"$type\":\"System.Diagnostics.Process, System\",\"Rules\":[" +
                          "{\"Id\":\"a\",\"Trigger\":\"Gift\",\"Action\":\"System.Diagnostics.Process.Start\",\"Amount\":1}," +
                          "{\"Id\":\"b\",\"Trigger\":\"Gift\",\"Action\":\"DESTROY_BLOCKS\",\"Amount\":1e300,\"CooldownSeconds\":-5}]," +
                          "\"MaxGrowthFactor\":1e9,\"ApiPort\":80}";
            var cleaned = StreamerJson.DeserializeConfig(evil, registry, out problems);
            Assert.IsNotNull(cleaned);
            Assert.AreEqual(1, cleaned.Rules.Count, "unknown action removed");
            Assert.IsNotEmpty(problems);
            Assert.LessOrEqual(cleaned.Rules[0].Amount, 1_000_000_000);
            Assert.AreEqual(0, cleaned.Rules[0].CooldownSeconds);
            Assert.AreEqual(100, cleaned.MaxGrowthFactor);
            Assert.GreaterOrEqual(cleaned.ApiPort, 1024);

            Assert.IsNull(StreamerJson.DeserializeConfig("{broken", registry, out problems));
            Assert.IsNotEmpty(problems);
        }

        // ------------------------------------------------------------------ engine

        [Test]
        public void GiftTiers_PickTheRightRule_AndScaleWithValue()
        {
            var ctx = new FakeContext();
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), RulePresets.DefaultConfig(), ctx);
            var sim = new EventSimulator();
            engine.Process(sim.Gift(1, count: 3)); // small: 1000 per value -> 3000
            Assert.AreEqual(3000, ctx.Destroyed);
            engine.Process(sim.Gift(500)); // large: laser, 500k
            Assert.AreEqual(503_000, ctx.Destroyed);
            Assert.AreEqual(2, engine.ActionsExecuted);
            Assert.AreEqual("gift_large", engine.Log.Last().RuleId);
        }

        [Test]
        public void UnitActions_AreCappedToAFractionOfTheMountain()
        {
            var ctx = new FakeContext { Initial = 1_000_000 };
            var cfg = Config(Rule(StreamerEventType.Gift, DestroyBlocksAction.ActionId, 1000, AmountScaling.PerValue));
            cfg.MaxFractionPerAction = 0.05;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), cfg, ctx);
            engine.Process(new EventSimulator().Gift(10_000));
            Assert.AreEqual(50_000, ctx.Destroyed);
        }

        [Test]
        public void Likes_AccumulateAcrossEvents()
        {
            var ctx = new FakeContext();
            var rule = Rule(StreamerEventType.Like, DestroyBlocksAction.ActionId, 100);
            rule.Every = 100;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), Config(rule), ctx);
            var sim = new EventSimulator();
            engine.Process(sim.Likes(60));
            Assert.AreEqual(0, ctx.Destroyed);
            engine.Process(sim.Likes(60));
            Assert.AreEqual(100, ctx.Destroyed);
            engine.Process(sim.Likes(180)); // 20 + 180 = 200 -> 2 more
            Assert.AreEqual(300, ctx.Destroyed);
        }

        [Test]
        public void Comments_MatchCommandCaseInsensitively_AndRespectUserCooldown()
        {
            var ctx = new FakeContext();
            var rule = Rule(StreamerEventType.Comment, ExplosionAction.ActionId, 500);
            rule.Match = "!boom";
            rule.UserCooldownSeconds = 60;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), Config(rule), ctx);
            var sim = new EventSimulator();
            engine.Process(sim.Comment("!BOOM now", "ana"));
            engine.Process(sim.Comment("!boom", "ana"));
            engine.Process(sim.Comment("!boom", "bia"));
            engine.Process(sim.Comment("boom", "caio"));
            Assert.AreEqual(1000, ctx.Destroyed);
            Assert.AreEqual(1, engine.CooldownSkips);
            ctx.Time = 61;
            engine.Process(sim.Comment("!boom", "ana"));
            Assert.AreEqual(1500, ctx.Destroyed);
        }

        [Test]
        public void RateLimit_MergesScalableActions_WithoutLosingAmount()
        {
            var ctx = new FakeContext();
            var rule = Rule(StreamerEventType.Gift, DestroyBlocksAction.ActionId, 10, AmountScaling.PerValue);
            rule.MaxPerMinute = 2;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), Config(rule), ctx);
            var sim = new EventSimulator();
            for (int i = 0; i < 1000; i++) engine.Process(sim.Gift(1));
            Assert.AreEqual(2, ctx.DestroyCalls, "only two executions in the first minute");
            Assert.AreEqual(1, engine.PendingCount);
            ctx.Time = 61;
            engine.Tick();
            Assert.AreEqual(3, ctx.DestroyCalls, "the rest ran as ONE merged action");
            Assert.AreEqual(10_000, ctx.Destroyed, "no gift was lost");
            long credited = engine.Leaderboard.Top(10_000, LeaderboardSort.Destroyed).Sum(v => v.UnitsDestroyed);
            Assert.That(credited, Is.InRange(9_900, 10_100), "units are credited to the contributors");
        }

        [Test]
        public void RateLimit_DropsBuffs_InsteadOfStackingThem()
        {
            var ctx = new FakeContext();
            var rule = Rule(StreamerEventType.Follow, DamageBoostAction.ActionId, 2);
            rule.MaxPerMinute = 1;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), Config(rule), ctx);
            var sim = new EventSimulator();
            for (int i = 0; i < 10; i++) engine.Process(sim.Follow());
            Assert.AreEqual(1, engine.ActionsExecuted);
            Assert.AreEqual(9, engine.ActionsRejected);
            Assert.AreEqual(0, engine.PendingCount);
            Assert.AreEqual(2, ctx.Buffs.Multiplier(BuffKind.ToolDamage, 1), 1e-9);
        }

        [Test]
        public void FullReset_NeedsExplicitOptIn()
        {
            var ctx = new FakeContext();
            var cfg = Config(Rule(StreamerEventType.Raid, ResetMountainAction.ActionId, 1));
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), cfg, ctx);
            engine.Process(new EventSimulator().Raid(500));
            Assert.AreEqual(0, ctx.Resets);
            Assert.AreEqual("disabled", engine.Log.Last().Reason);
            cfg.AllowFullReset = true;
            engine.Process(new EventSimulator().Raid(500));
            Assert.AreEqual(1, ctx.Resets);
        }

        [Test]
        public void Paused_IgnoresEverything_AndPanicDropsMergedWork()
        {
            var ctx = new FakeContext();
            var rule = Rule(StreamerEventType.Gift, DestroyBlocksAction.ActionId, 10, AmountScaling.PerValue);
            rule.MaxPerMinute = 1;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), Config(rule), ctx);
            var sim = new EventSimulator();
            engine.Process(sim.Gift(1));
            engine.Process(sim.Gift(1));
            Assert.AreEqual(1, engine.PendingCount);
            engine.Panic();
            engine.Process(sim.Gift(1));
            ctx.Time = 100;
            engine.Tick();
            Assert.AreEqual(10, ctx.Destroyed);
            Assert.AreEqual(1, engine.EventsIgnored);
        }

        [Test]
        public void Buffs_AreBoundedAndExpire()
        {
            var b = new BuffTracker();
            for (int i = 0; i < 10; i++) b.Add(BuffKind.ToolDamage, 3 + i * 0.01, 30, 0);
            Assert.AreEqual(BuffTracker.MaxMultiplier, b.Multiplier(BuffKind.ToolDamage, 1));
            Assert.AreEqual(1, b.Multiplier(BuffKind.ToolDamage, 31));
            b.Add(BuffKind.Automation, 0, 10, 100);
            b.Add(BuffKind.Automation, 0, 10_000, 100);
            Assert.AreEqual(0, b.Multiplier(BuffKind.Automation, 105));
            Assert.LessOrEqual(b.Remaining(BuffKind.Automation, 100), BuffTracker.MaxSeconds);
        }

        [Test]
        public void HiddenNames_ShowAliasesOnly()
        {
            var ctx = new FakeContext();
            var cfg = RulePresets.DefaultConfig();
            cfg.HideViewerNames = true;
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), cfg, ctx);
            engine.Process(new EventSimulator().Gift(1, user: "RealName"));
            Assert.IsFalse(engine.Log.Any(l => l.Viewer.Contains("RealName")));
            var top = engine.Leaderboard.Top(1, LeaderboardSort.Destroyed)[0];
            StringAssert.StartsWith("#", engine.Leaderboard.DisplayName(top));
        }

        // ------------------------------------------------------------------ against a real mountain

        private static (MountainWorld w, VoxelOperationScheduler s, ProgressionService p, StreamerWorldContext ctx) RealWorld(GameModeRules rules)
        {
            var w = TestMountains.BuildSmall();
            var s = new VoxelOperationScheduler();
            var edits = new MountainEditService(w, s, 3);
            var p = new ProgressionService(rules, w.Materials, ToolCatalog.CreateDefault());
            w.State.Changed += c => { if (c.Delta < 0) p.Collect(c.Material, -c.Delta, c.Source); };
            double t = 0;
            var ctx = new StreamerWorldContext(w, edits, p, () => t);
            return (w, s, p, ctx);
        }

        [Test]
        public void RealMountain_ViewerGiftDestroysExactly_AndPaysOnlyInStreamerMode()
        {
            foreach (var rules in new[] { GameModeRules.Streamer(), GameModeRules.Classic() })
            {
                var (w, s, p, ctx) = RealWorld(rules);
                var cfg = Config(Rule(StreamerEventType.Gift, DestroyBlocksAction.ActionId, 1000, AmountScaling.PerValue));
                var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), cfg, ctx);
                long before = w.State.RemainingUnits;
                double coins = p.Coins + p.InventoryValue;
                engine.Process(new EventSimulator().Gift(5));
                s.Flush();
                Assert.AreEqual(before - 5000, w.State.RemainingUnits, rules.Id);
                Assert.AreEqual(5000, w.State.DestroyedBy(MiningSource.External), rules.Id);
                if (rules.Id == GameModeRules.StreamerId) Assert.Greater(p.Coins + p.InventoryValue, coins);
                else Assert.AreEqual(coins, p.Coins + p.InventoryValue, 1e-9);
                TestMountains.AssertConsistent(w);
            }
        }

        [Test]
        public void RealMountain_BoostsReachProgression_AndClear()
        {
            var (_, _, p, ctx) = RealWorld(GameModeRules.Streamer());
            var tool = ToolCatalog.CreateDefault()[0];
            double baseDamage = p.ToolDamage(tool);
            ctx.AddBuff(BuffKind.ToolDamage, 2, 30);
            ctx.AddBuff(BuffKind.Automation, 0, 30);
            Assert.AreEqual(baseDamage * 2, p.ToolDamage(tool), 1e-9);
            Assert.AreEqual(0, p.AutomationBoost);
            ctx.ClearBuffs();
            Assert.AreEqual(baseDamage, p.ToolDamage(tool), 1e-9);
        }

        [Test]
        public void RealMountain_TenThousandEventFlood_StaysConsistentAndBounded()
        {
            var (w, s, _, ctx) = RealWorld(GameModeRules.Streamer());
            var cfg = RulePresets.DefaultConfig();
            var engine = new StreamerRuleEngine(ActionRegistry.CreateDefault(), cfg, ctx);
            var queue = new StreamerEventQueue();
            var dedup = new EventDeduplicator();
            var sim = new EventSimulator(99);
            var flood = sim.Flood(10_000);
            flood.Add(flood[0].Clone()); // duplicate delivery
            foreach (var e in flood) if (!dedup.IsDuplicate(e.EventId, 0)) queue.TryEnqueue(e);
            Assert.AreEqual(10_000, queue.Count);

            var batch = new List<StreamerEvent>();
            int frames = 0;
            while ((queue.Count > 0 || s.Count > 0 || engine.PendingCount > 0) && frames < 20_000)
            {
                batch.Clear();
                queue.Drain(batch, 200);
                foreach (var e in batch) engine.Process(e);
                engine.Tick();
                s.Tick(25_000);
                frames++;
                if (frames % 60 == 0) ctx.Tick();
            }
            Assert.AreEqual(10_000, engine.EventsProcessed);
            Assert.LessOrEqual(s.Count, s.Capacity);
            Assert.Greater(engine.ActionsExecuted, 0);
            Assert.Greater(w.State.DestroyedBy(MiningSource.External), 0);
            TestMountains.AssertConsistent(w);
        }
    }
}
