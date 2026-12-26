using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Sanixaa.Anti_Spam.Discord
{
    /// <summary>Builds the JSON for a webhook message about one player.</summary>
    public sealed class DiscordReport
    {
        public const int Yellow = 0xF1C40F;
        public const int Red = 0xE74C3C;
        public const int Green = 0x2ECC71;

        private const int MaxValueLength = 400;

        private static readonly Regex RoleMention = new Regex(@"<@&(\d+)>");
        private static readonly Regex UserMention = new Regex(@"<@!?(\d+)>");

        public string Title { get; set; }
        public int Color { get; set; }
        public string PlayerName { get; set; }
        public ulong PlayerId { get; set; }

        private readonly List<KeyValuePair<string, string>> _fields = new List<KeyValuePair<string, string>>();

        /// <summary>Adds a line to the report. The value may come from a player; it is escaped.</summary>
        public DiscordReport With(string name, string value)
        {
            if (!string.IsNullOrWhiteSpace(value)) _fields.Add(new KeyValuePair<string, string>(name, value));
            return this;
        }

        public string ToJson(string username, string mention, DateTime utcNow)
        {
            var fields = new List<object>
            {
                Field("Player", Escape(PlayerName), true),
                Field("Steam", "[" + PlayerId + "](https://steamcommunity.com/profiles/" + PlayerId + ")", true)
            };
            foreach (KeyValuePair<string, string> field in _fields)
                fields.Add(Field(field.Key, Escape(field.Value), false));

            mention = mention?.Trim() ?? "";
            var payload = new Dictionary<string, object>
            {
                ["username"] = string.IsNullOrWhiteSpace(username) ? "Anti-Spam" : username.Trim(),
                // Only the configured mention may ping, never something in a player's name or message.
                ["allowed_mentions"] = new
                {
                    parse = mention.Contains("@everyone") || mention.Contains("@here") ? new[] { "everyone" } : new string[0],
                    roles = Ids(RoleMention, mention),
                    users = Ids(UserMention, mention)
                },
                ["embeds"] = new[]
                {
                    new
                    {
                        title = Title,
                        color = Color,
                        timestamp = utcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                        fields
                    }
                }
            };
            if (mention.Length > 0) payload["content"] = mention;

            return JsonConvert.SerializeObject(payload);
        }

        private static object Field(string name, string value, bool inline)
        {
            return new { name, value, inline };
        }

        private static string[] Ids(Regex regex, string mention)
        {
            var ids = new HashSet<string>();
            foreach (Match match in regex.Matches(mention)) ids.Add(match.Groups[1].Value);

            var result = new string[ids.Count];
            ids.CopyTo(result);
            return result;
        }

        /// <summary>Shows text literally: no formatting, no disguised links.</summary>
        private static string Escape(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "-"; // Discord rejects empty values

            if (text.Length > MaxValueLength) text = text.Substring(0, MaxValueLength) + "…";

            var result = new StringBuilder(text.Length + 16);
            foreach (char c in text)
            {
                if ("\\*_~`|[]()<>#-:".IndexOf(c) >= 0) result.Append('\\');
                result.Append(c);
            }
            return result.ToString();
        }
    }
}
