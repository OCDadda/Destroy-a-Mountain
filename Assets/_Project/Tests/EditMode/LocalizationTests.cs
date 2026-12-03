using System.IO;
using System.Linq;
using DestroyAMountain.Localization;
using DestroyAMountain.Mountain;
using DestroyAMountain.Gameplay;
using NUnit.Framework;

namespace DestroyAMountain.Tests
{
    public class LocalizationTests
    {
        private static string TablePath(string lang)
        {
            // Works both in Unity (project root = cwd) and in tools/CoreTests (walk up to the repo root).
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets", "_Project")))
                dir = dir.Parent;
            string root = dir != null ? dir.FullName : Directory.GetCurrentDirectory();
            return Path.Combine(root, "Assets", "_Project", "Resources", "Localization", lang + ".json");
        }

        private static Localizer LoadAll()
        {
            var loc = new Localizer();
            foreach (var lang in Localizer.SupportedLanguages)
                loc.AddTable(lang, File.ReadAllText(TablePath(lang)));
            return loc;
        }

        [Test]
        public void AllLanguagesHaveTheSameKeys()
        {
            var loc = LoadAll();
            var en = loc.Keys("en").OrderBy(k => k).ToList();
            Assert.Greater(en.Count, 10);
            foreach (var lang in Localizer.SupportedLanguages)
                CollectionAssert.AreEquivalent(en, loc.Keys(lang).ToList(), "language " + lang);
        }

        [Test]
        public void EveryMaterialAndToolIsTranslated()
        {
            var loc = LoadAll();
            foreach (var lang in Localizer.SupportedLanguages)
            {
                loc.SetLanguage(lang);
                foreach (var m in MaterialCatalog.CreateDefault().All)
                    Assert.IsFalse(loc.Get(m.LocalizationKey).StartsWith("#"), lang + " " + m.Key);
                foreach (var t in ToolCatalog.CreateDefault())
                    Assert.IsFalse(loc.Get(t.NameKey).StartsWith("#"), lang + " " + t.Id);
                Assert.IsFalse(loc.Get(MountainPresets.BillionMountain().NameKey).StartsWith("#"));
            }
        }

        [Test]
        public void EveryProgressionItemIsTranslated()
        {
            var loc = LoadAll();
            foreach (var lang in Localizer.SupportedLanguages)
            {
                loc.SetLanguage(lang);
                foreach (var u in ProgressionCatalog.DefaultUpgrades()) AssertKey(loc, u.NameKey, lang);
                foreach (var t in ProgressionCatalog.DefaultTech()) AssertKey(loc, t.NameKey, lang);
                foreach (var m in ProgressionCatalog.DefaultMiners()) AssertKey(loc, m.NameKey, lang);
                foreach (TechCategory c in System.Enum.GetValues(typeof(TechCategory)))
                    AssertKey(loc, "tech.category." + c.ToString().ToLowerInvariant(), lang);
                AssertKey(loc, GameModeRules.Classic().NameKey, lang);
                AssertKey(loc, GameModeRules.Streamer().NameKey, lang);
            }
        }

        [Test]
        public void EveryStreamerActionPresetAndTriggerIsTranslated()
        {
            var loc = LoadAll();
            var registry = DestroyAMountain.Streamer.ActionRegistry.CreateDefault();
            foreach (var lang in Localizer.SupportedLanguages)
            {
                loc.SetLanguage(lang);
                foreach (var a in registry.All)
                {
                    AssertKey(loc, a.NameKey, lang);
                    AssertKey(loc, a.AmountUnitKey, lang);
                }
                foreach (var p in DestroyAMountain.Streamer.RulePresets.All) AssertKey(loc, "streamer.preset." + p, lang);
                AssertKey(loc, "streamer.preset." + DestroyAMountain.Streamer.RulePresets.Custom, lang);
                foreach (var t in System.Enum.GetNames(typeof(DestroyAMountain.Streamer.StreamerEventType)))
                    AssertKey(loc, "streamer.trigger." + t.ToLowerInvariant(), lang);
                foreach (var t in System.Enum.GetNames(typeof(DestroyAMountain.Streamer.AmountScaling)))
                    AssertKey(loc, "streamer.scaling." + t.ToLowerInvariant(), lang);
            }
        }

        private static void AssertKey(Localizer loc, string key, string lang) =>
            Assert.IsFalse(loc.Get(key).StartsWith("#"), lang + ": missing " + key);

        [Test]
        public void FallbackAndFormatting()
        {
            var loc = LoadAll();
            loc.SetLanguage("pt-BR");
            Assert.AreEqual("873.450.291 BLOCOS RESTANTES", loc.Format("hud.remaining", loc.Numbers.Grouped(873_450_291)));
            Assert.AreEqual("#does.not.exist", loc.Get("does.not.exist"));
            loc.SetLanguage("xx");
            Assert.AreEqual("en", loc.Language);
            Assert.AreEqual("pt-BR", Localizer.MatchSystemLanguage("pt-BR"));
            Assert.AreEqual("es", Localizer.MatchSystemLanguage("es-MX"));
            Assert.AreEqual("en", Localizer.MatchSystemLanguage("de-DE"));
        }
    }
}
