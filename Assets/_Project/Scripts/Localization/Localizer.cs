using System;
using System.Collections.Generic;
using System.Globalization;
using DestroyAMountain.Core;
using Newtonsoft.Json.Linq;

namespace DestroyAMountain.Localization
{
    /// <summary>
    /// Key-based localization. Tables are flat JSON objects ("hud.remaining": "{0} BLOCKS LEFT").
    /// Missing keys fall back to English, then to "#key" so gaps are visible in QA instead of crashing.
    /// Chosen over Unity Localization for Phase 1 to keep the core testable outside Unity; the API
    /// (keys + Format) maps 1:1 to Unity Localization string tables if we migrate later.
    /// </summary>
    public sealed class Localizer
    {
        public const string FallbackLanguage = "en";
        public static readonly string[] SupportedLanguages = { "en", "pt-BR", "es" };

        private readonly Dictionary<string, Dictionary<string, string>> _tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> _current;
        private Dictionary<string, string> _fallback;

        public string Language { get; private set; } = FallbackLanguage;
        public NumberFormatter Numbers { get; private set; } = NumberFormatter.English;

        public event Action LanguageChanged;

        public static Dictionary<string, string> ParseTable(string json)
        {
            var obj = JObject.Parse(json);
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in obj.Properties())
            {
                if (p.Name.StartsWith("_", StringComparison.Ordinal)) continue; // metadata such as "_language"
                dict[p.Name] = p.Value.Type == JTokenType.String ? (string)p.Value : p.Value.ToString();
            }
            return dict;
        }

        public void AddTable(string language, string json) => AddTable(language, ParseTable(json));

        public void AddTable(string language, Dictionary<string, string> table)
        {
            _tables[language] = table ?? throw new ArgumentNullException(nameof(table));
            if (string.Equals(language, FallbackLanguage, StringComparison.OrdinalIgnoreCase)) _fallback = table;
            if (string.Equals(language, Language, StringComparison.OrdinalIgnoreCase)) _current = table;
        }

        public bool HasLanguage(string language) => _tables.ContainsKey(language);

        public IEnumerable<string> Keys(string language) =>
            _tables.TryGetValue(language, out var t) ? (IEnumerable<string>)t.Keys : Array.Empty<string>();

        public void SetLanguage(string language)
        {
            if (string.IsNullOrEmpty(language) || !_tables.ContainsKey(language)) language = FallbackLanguage;
            Language = language;
            _tables.TryGetValue(language, out _current);
            Numbers = NumberFormatter.ForLanguage(language);
            LanguageChanged?.Invoke();
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (_current != null && _current.TryGetValue(key, out var v)) return v;
            if (_fallback != null && _fallback.TryGetValue(key, out v)) return v;
            return "#" + key;
        }

        public string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        /// <summary>Picks the best supported language for an OS culture name such as "pt-BR" or "es-MX".</summary>
        public static string MatchSystemLanguage(string cultureName)
        {
            if (string.IsNullOrEmpty(cultureName)) return FallbackLanguage;
            foreach (var l in SupportedLanguages)
                if (string.Equals(l, cultureName, StringComparison.OrdinalIgnoreCase)) return l;
            string prefix = cultureName.Split('-')[0];
            foreach (var l in SupportedLanguages)
                if (l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return l;
            return FallbackLanguage;
        }
    }
}
