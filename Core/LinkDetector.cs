using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Sanixaa.Anti_Spam.Core
{
    /// <summary>Finds links, Discord invites and server addresses, minus the ones the server allows.</summary>
    public sealed class LinkDetector
    {
        private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private const string Host = @"(?:[a-z0-9-]{1,63}\.)+[a-z]{2,24}";

        // Endings that are practically never the start of the next sentence in chat.
        private const string ClearEndings = "com|net|org|ru|xyz|info|online|site|store|shop|club|pro|host|tr|de|uk|pl|fr|br|eu";

        private static readonly Regex Links = new Regex(
            // https://anything and www.anything
            @"(?:https?://|\bwww\.)(?<link>[^\s]+)"
            // discord.gg/abc. Also matches lookalikes on purpose, the allow list decides.
            + @"|(?<![a-z0-9.-])(?<link>" + Host + @"/[^\s]+)"
            // example.com
            + @"|(?<![a-z0-9.-])(?<link>(?:[a-z0-9-]{1,63}\.)+(?:" + ClearEndings + @"))(?![a-z0-9-])",
            Options);

        // 1.2.3.4 or 1.2.3.4:27015, but not version numbers such as v1.2.3.4 or 1.2.3.4.5
        private static readonly Regex Addresses = new Regex(
            @"(?<![a-z0-9.])(?<link>(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)(?::\d{1,5})?)(?![\d]|\.\d)",
            Options);

        private static readonly Regex SpelledDot = new Regex(@"\s*[\(\[\{]\s*(?:dot|nokta|\.)\s*[\)\]\}]\s*", Options);
        private static readonly Regex SpacedInvite = new Regex(@"discord\s*\.\s*(gg|com|me)\s*/\s*", Options);

        private readonly string[] _allowed;

        public LinkDetector(IEnumerable<string> allowed)
        {
            _allowed = allowed
                .Where(entry => !string.IsNullOrWhiteSpace(entry))
                .Select(Simplify)
                .Where(entry => entry.Length > 0)
                .ToArray();
        }

        public bool ContainsForbiddenLink(string message)
        {
            string text = MessageText.Normalize(message, NormalizationForm.FormKC);
            text = SpelledDot.Replace(text, ".");
            text = SpacedInvite.Replace(text, "discord.$1/");

            return HasForbidden(Links, text) || HasForbidden(Addresses, text);
        }

        private bool HasForbidden(Regex regex, string text)
        {
            for (Match match = regex.Match(text); match.Success; match = match.NextMatch())
            {
                if (!IsAllowed(Simplify(match.Groups["link"].Value))) return true;
            }

            return false;
        }

        private bool IsAllowed(string link)
        {
            string address = link.Split('/', '?', '#')[0];

            // https://trusted.com@evil.com opens evil.com. Nobody posts such links in good faith.
            if (address.IndexOf('@') >= 0) return false;

            string host = address.Split(':')[0];

            foreach (string entry in _allowed)
            {
                if (entry.IndexOf('/') >= 0)
                {
                    // "discord.gg/myserver" allows that invite only.
                    if (link == entry || link.StartsWith(entry + "/", StringComparison.Ordinal)
                                      || link.StartsWith(entry + "?", StringComparison.Ordinal)) return true;
                }
                else if (address == entry || host == entry || host.EndsWith("." + entry, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string Simplify(string link)
        {
            link = link.Trim().ToLowerInvariant();

            int scheme = link.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) link = link.Substring(scheme + 3);
            if (link.StartsWith("www.", StringComparison.Ordinal)) link = link.Substring(4);

            return link.TrimEnd('/', '.', ',', '!', '?', ')', ';', ':', '"', '\'');
        }
    }
}
