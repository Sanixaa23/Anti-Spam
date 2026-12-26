using System;
using System.Globalization;

namespace Sanixaa.Anti_Spam.Core
{
    public static class Duration
    {
        /// <summary>Parses "90", "30s", "10m", "2h" or "1d" into seconds. Must be positive, at most a year.</summary>
        public static bool TryParse(string text, out double seconds)
        {
            seconds = 0;
            if (string.IsNullOrEmpty(text)) return false;

            int unit;
            switch (char.ToLowerInvariant(text[text.Length - 1]))
            {
                case 's': unit = 1; break;
                case 'm': unit = 60; break;
                case 'h': unit = 3600; break;
                case 'd': unit = 86400; break;
                default: unit = 0; break;
            }

            string number = unit == 0 ? text : text.Substring(0, text.Length - 1);
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int value)) return false;

            double total = (double)value * Math.Max(1, unit);
            if (total <= 0 || total > 365d * 86400) return false;

            seconds = total;
            return true;
        }

        /// <summary>Formats seconds as "45s", "2m 5s" or "1h 30m". Rounds up, so it never shows 0s early.</summary>
        public static string Format(double seconds)
        {
            var time = TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0, seconds)));

            if (time.TotalMinutes < 1) return time.Seconds + "s";
            if (time.TotalHours < 1) return Join(time.Minutes, "m", time.Seconds, "s");
            if (time.TotalDays < 1) return Join(time.Hours, "h", time.Minutes, "m");
            return Join((int)time.TotalDays, "d", time.Hours, "h");
        }

        private static string Join(int big, string bigUnit, int small, string smallUnit)
        {
            return small == 0 ? big + bigUnit : big + bigUnit + " " + small + smallUnit;
        }
    }
}
