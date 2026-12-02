using System.Globalization;
using DestroyAMountain.Localization;
using UnityEngine;

namespace DestroyAMountain.Bootstrap
{
    /// <summary>Loads localization tables from Resources/Localization/&lt;lang&gt;.json.</summary>
    public static class LocalizationLoader
    {
        public static Localizer Load(string preferredLanguage)
        {
            var loc = new Localizer();
            foreach (var lang in Localizer.SupportedLanguages)
            {
                var asset = Resources.Load<TextAsset>("Localization/" + lang);
                if (asset == null)
                {
                    Debug.LogWarning("[Localization] Missing table: " + lang);
                    continue;
                }
                loc.AddTable(lang, asset.text);
            }
            loc.SetLanguage(string.IsNullOrEmpty(preferredLanguage) ? DetectSystemLanguage() : preferredLanguage);
            return loc;
        }

        public static string DetectSystemLanguage()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Portuguese: return "pt-BR";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.English: return "en";
            }
            return Localizer.MatchSystemLanguage(CultureInfo.CurrentUICulture.Name);
        }
    }
}
