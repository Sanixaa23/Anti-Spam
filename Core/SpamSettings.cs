using System;

namespace Sanixaa.Anti_Spam.Core
{
    /// <summary>Validated, immutable copy of the detection part of the configuration.</summary>
    public sealed class SpamSettings
    {
        public double WindowSeconds { get; }
        public int MaxMessagesInWindow { get; }

        public bool BlockDuplicates { get; }
        public double DuplicateWindowSeconds { get; }
        public int MaxDuplicates { get; }

        public bool BlockAdvertising { get; }
        public string[] AllowedLinks { get; }

        public int WarningsBeforeMute { get; }
        public double MuteSeconds { get; }
        public double MuteMultiplier { get; }
        public double MaxMuteSeconds { get; }
        public double ForgiveAfterSeconds { get; }

        public SpamSettings(
            double windowSeconds = 4, int maxMessagesInWindow = 3,
            bool blockDuplicates = true, double duplicateWindowSeconds = 30, int maxDuplicates = 2,
            bool blockAdvertising = false, string[] allowedLinks = null,
            int warningsBeforeMute = 1, double muteSeconds = 15, double muteMultiplier = 2,
            double maxMuteSeconds = 600, double forgiveAfterSeconds = 600)
        {
            // A typo in the XML must not be able to block all chat or crash the plugin.
            WindowSeconds = Math.Max(0, windowSeconds);
            MaxMessagesInWindow = Math.Max(1, maxMessagesInWindow);
            BlockDuplicates = blockDuplicates;
            DuplicateWindowSeconds = Math.Max(0, duplicateWindowSeconds);
            MaxDuplicates = Math.Max(1, maxDuplicates);
            BlockAdvertising = blockAdvertising;
            AllowedLinks = allowedLinks ?? new string[0];
            WarningsBeforeMute = Math.Max(0, warningsBeforeMute);
            MuteSeconds = Math.Max(0, muteSeconds);
            MuteMultiplier = Math.Max(1, muteMultiplier);
            MaxMuteSeconds = Math.Max(MuteSeconds, maxMuteSeconds);
            ForgiveAfterSeconds = Math.Max(0, forgiveAfterSeconds);
        }
    }
}
