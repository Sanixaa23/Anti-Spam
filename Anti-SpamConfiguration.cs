using System.Xml.Serialization;
using Rocket.API;
using Sanixaa.Anti_Spam.Core;

namespace Sanixaa.Anti_Spam
{
    // Rocket reads and writes this class as XML, so class and field names must not change: servers
    // would lose their settings. Defaults live in the field initializers because those also fill in
    // settings missing from an older file.
    public class Anti_SpamConfiguration : IRocketPluginConfiguration
    {
        // Flooding: more than MaxMessagesInWindow messages within WindowSeconds
        public float WindowSeconds = 4f;
        public int MaxMessagesInWindow = 3;

        // Repeating: the same message more than MaxDuplicates times within DuplicateWindowSeconds
        public bool BlockDuplicates = true;
        public float DuplicateWindowSeconds = 30f;
        public int MaxDuplicates = 2;

        // Links, Discord invites and server IPs, except the allowed ones
        public bool BlockAdvertising = false;
        // Arrays, not lists: XmlSerializer appends to a list's defaults on every load.
        [XmlArrayItem("Link")]
        public string[] AllowedLinks = { "youtube.com", "youtu.be", "steamcommunity.com" };

        // Punishment: warnings first, then mutes that get longer each time
        public int WarningsBeforeMute = 1;
        public int MuteSeconds = 15;
        public float MuteMultiplier = 2f;
        public int MaxMuteSeconds = 600;
        // Strikes are cleared after this long without spamming. 0 = never
        public int ForgiveAfterSeconds = 600;

        // {sec} = seconds left, {time} = same but readable (1m 30s), {reason} = why
        public string MutedMessage = "You are muted for {time}. Reason: {reason}.";
        public string WarningMessage = "Please stop: {reason}. Next time you will be muted.";

        public string BypassPermission = "antispam.bypass";

        public bool LogToConsole = true;

        public bool LogToDiscord = false;
        public string DiscordWebhookUrl = "";
        public string DiscordUsername = "Anti-Spam";
        public string DiscordMention = ""; // "<@&ROLE_ID>" or "<@USER_ID>"

        public void LoadDefaults()
        {
        }

        internal SpamSettings ToSettings()
        {
            return new SpamSettings(
                WindowSeconds, MaxMessagesInWindow,
                BlockDuplicates, DuplicateWindowSeconds, MaxDuplicates,
                BlockAdvertising, AllowedLinks,
                WarningsBeforeMute, MuteSeconds, MuteMultiplier, MaxMuteSeconds, ForgiveAfterSeconds);
        }
    }
}
