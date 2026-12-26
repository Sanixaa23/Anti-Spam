using System.Globalization;
using System.Text;

namespace Sanixaa.Anti_Spam.Core
{
    public static class MessageText
    {
        /// <summary>
        /// Reduces a message to what a reader would call "the same message": case, accents, spacing,
        /// punctuation and stretched letters are ignored, so "BUY  now!!" equals "buyyy nów".
        /// </summary>
        public static string Fingerprint(string message)
        {
            string text = Normalize(message, NormalizationForm.FormKD);
            var result = new StringBuilder(text.Length);

            foreach (char raw in text)
            {
                if (!char.IsLetterOrDigit(raw)) continue;

                char c = char.ToLowerInvariant(raw);
                if (c == 'ı') c = 'i'; // Turkish dotless i

                // Collapse stretched letters, but not digits: "100" and "1000" differ.
                if (char.IsLetter(c) && result.Length > 0 && result[result.Length - 1] == c) continue;

                result.Append(c);
            }

            return result.ToString();
        }

        /// <summary>
        /// Unicode normalization that accepts anything a client can send. string.Normalize throws on
        /// broken surrogate pairs, which would otherwise let a crafted message skip every check.
        /// Invisible formatting characters are dropped too.
        /// </summary>
        public static string Normalize(string message, NormalizationForm form)
        {
            var clean = new StringBuilder(message.Length);

            for (int i = 0; i < message.Length; i++)
            {
                char c = message[i];

                if (char.IsHighSurrogate(c) && i + 1 < message.Length && char.IsLowSurrogate(message[i + 1]))
                {
                    clean.Append(c).Append(message[++i]);
                    continue;
                }

                // U+FFFE and U+FFFF are rejected by Normalize as well.
                if (char.IsSurrogate(c) || c >= '\uFFFE') continue;
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;

                clean.Append(c);
            }

            return clean.ToString().Normalize(form);
        }
    }
}
