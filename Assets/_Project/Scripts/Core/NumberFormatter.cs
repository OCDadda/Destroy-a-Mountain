using System;
using System.Globalization;
using System.Text;

namespace DestroyAMountain.Core
{
    /// <summary>
    /// Culture-aware but allocation-light number formatting for large counters
    /// ("873.450.291" in pt-BR, "873,450,291" in English).
    /// </summary>
    public sealed class NumberFormatter
    {
        public char GroupSeparator { get; }
        public char DecimalSeparator { get; }

        public NumberFormatter(char groupSeparator, char decimalSeparator)
        {
            GroupSeparator = groupSeparator;
            DecimalSeparator = decimalSeparator;
        }

        public static readonly NumberFormatter English = new NumberFormatter(',', '.');
        public static readonly NumberFormatter European = new NumberFormatter('.', ',');

        public static NumberFormatter ForLanguage(string code)
        {
            if (string.IsNullOrEmpty(code)) return English;
            return code.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? English : European;
        }

        public string Grouped(long value)
        {
            if (value == long.MinValue) return "-9" + GroupSeparator + "223" + GroupSeparator + "372" + GroupSeparator + "036" + GroupSeparator + "854" + GroupSeparator + "775" + GroupSeparator + "808";
            var digits = Math.Abs(value).ToString(CultureInfo.InvariantCulture);
            var sb = new StringBuilder(digits.Length + digits.Length / 3 + 1);
            if (value < 0) sb.Append('-');
            int first = digits.Length % 3;
            if (first == 0) first = 3;
            sb.Append(digits, 0, first);
            for (int i = first; i < digits.Length; i += 3)
            {
                sb.Append(GroupSeparator);
                sb.Append(digits, i, 3);
            }
            return sb.ToString();
        }

        public string Decimal(double value, int decimals)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
            string s = value.ToString("F" + SafeMath.Clamp(decimals, 0, 6), CultureInfo.InvariantCulture);
            int dot = s.IndexOf('.');
            string intPart = dot >= 0 ? s.Substring(0, dot) : s;
            string frac = dot >= 0 ? s.Substring(dot + 1) : null;
            long iv = long.Parse(intPart, CultureInfo.InvariantCulture);
            string grouped = Grouped(iv);
            if (iv == 0 && value < 0 && !grouped.StartsWith("-", StringComparison.Ordinal)) grouped = "-" + grouped;
            return frac == null ? grouped : grouped + DecimalSeparator + frac;
        }

        public string Percent(double fraction01, int decimals = 2) => Decimal(fraction01 * 100.0, decimals) + "%";

        /// <summary>Compact suffix format (1.2K, 3.4M, 1.0B, 2.5T) for small HUD widgets.</summary>
        public string Compact(double value)
        {
            double a = Math.Abs(value);
            if (a < 1_000) return Decimal(value, 0);
            if (a < 1_000_000) return Decimal(value / 1_000, 1) + "K";
            if (a < 1_000_000_000) return Decimal(value / 1_000_000, 1) + "M";
            if (a < 1_000_000_000_000) return Decimal(value / 1_000_000_000, 2) + "B";
            return Decimal(value / 1_000_000_000_000, 2) + "T";
        }

        /// <summary>Duration as "2d 03h", "4h 05m", "12m 30s" or "45s".</summary>
        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) return "--";
            if (seconds > 999 * 86400.0) return "999d+";
            long s = (long)seconds;
            long d = s / 86400; s %= 86400;
            long h = s / 3600; s %= 3600;
            long m = s / 60; s %= 60;
            if (d > 0) return d + "d " + h.ToString("00", CultureInfo.InvariantCulture) + "h";
            if (h > 0) return h + "h " + m.ToString("00", CultureInfo.InvariantCulture) + "m";
            if (m > 0) return m + "m " + s.ToString("00", CultureInfo.InvariantCulture) + "s";
            return s + "s";
        }
    }
}
