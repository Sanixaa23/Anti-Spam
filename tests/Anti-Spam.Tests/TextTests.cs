using System.Diagnostics;
using Sanixaa.Anti_Spam.Core;
using Xunit;

namespace Sanixaa.Anti_Spam.Tests
{
    public class TextTests
    {
        private static readonly LinkDetector Links = new LinkDetector(new[]
            { "youtube.com", "https://www.MySite.com/", "discord.gg/MyServer", "5.6.7.8", " ", null });

        [Theory]
        [InlineData("BUY  now!!", "buyyy nów")]
        [InlineData("SATILIK EV İSTANBUL", "satılık ev istanbul")]
        [InlineData("ｈｅｌｌｏ world", "hello world")]
        [InlineData("he\u200Bllo", "hello")]
        [InlineData("ПРИВЕТ всем", "привет всем")]
        public void Same_message(string a, string b) => Assert.Equal(MessageText.Fingerprint(a), MessageText.Fingerprint(b));

        [Theory]
        [InlineData("selling 100 metal", "selling 1000 metal")]
        [InlineData("go north", "go south")]
        public void Different_message(string a, string b) => Assert.NotEqual(MessageText.Fingerprint(a), MessageText.Fingerprint(b));

        [Fact]
        public void Broken_unicode_does_not_throw()
        {
            foreach (string text in new[] { "\uD800", "a\uDC00b", "\uD83D\uDE00 ok", "\uFFFF\uFFFE", "x\uD83D" })
            {
                MessageText.Fingerprint(text);
                Links.ContainsForbiddenLink(text);
            }
            Assert.Equal("ab", MessageText.Fingerprint("a\uD800b"));
        }

        [Theory]
        [InlineData("join discord.gg/abc123")]
        [InlineData("DISCORD . GG / abc123")]
        [InlineData("discord(dot)gg/abc")]
        [InlineData("discord.com/invite/abc")]
        [InlineData("discord.gg/MyServerFake")]
        [InlineData("connect 1.2.3.4:27015")]
        [InlineData("better server 1.2.3.4")]
        [InlineData("https://bit.ly/x")]
        [InlineData("http://пример.рф/x")]
        [InlineData("www.shop.gg")]
        [InlineData("free skins at best-skins.com!")]
        [InlineData("ｄｉｓｃｏｒｄ．ｇｇ/abc")]
        [InlineData("https://youtube.com@evil.gg/x")]
        [InlineData("https://youtube.com:x@evil.gg")]
        [InlineData("notyoutube.com")]
        [InlineData("youtube.com.evil.com")]
        [InlineData("youtube.com and also evil.com")]
        public void Advertising(string message) => Assert.True(Links.ContainsForbiddenLink(message));

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=abc")]
        [InlineData("m.youtube.com/x")]
        [InlineData("mysite.com, add me @bob")]
        [InlineData("see mysite.com: great")]
        [InlineData("discord.gg/myserver")]
        [InlineData("https://discord.gg/MyServer?event=1")]
        [InlineData("5.6.7.8:27015")]
        [InlineData("nice.gg well played")]
        [InlineData("ok... wait. me too")]
        [InlineData("i have 2.5 metal and 3.75 wood/stone")]
        [InlineData("plugin v1.2.3.4")]
        [InlineData("999.999.999.999")]
        [InlineData("and/or w/e 24/7")]
        public void Not_advertising(string message) => Assert.False(Links.ContainsForbiddenLink(message));

        [Theory]
        [InlineData('a')]
        [InlineData('.')]
        [InlineData('1')]
        [InlineData('(')]
        [InlineData(' ')]
        public void Hostile_messages_are_checked_quickly(char c)
        {
            foreach (string text in new[] { new string(c, 512), "discord" + new string(c, 505), string.Concat(System.Linq.Enumerable.Repeat("a" + c, 256)) })
            {
                Links.ContainsForbiddenLink(text);
                var time = Stopwatch.StartNew();
                Links.ContainsForbiddenLink(text);
                Assert.True(time.ElapsedMilliseconds < 100, time.ElapsedMilliseconds + " ms");
            }
        }

        [Theory]
        [InlineData("90", 90)]
        [InlineData("30s", 30)]
        [InlineData("10M", 600)]
        [InlineData("2h", 7200)]
        [InlineData("1d", 86400)]
        public void Duration_parses(string text, double expected)
        {
            Assert.True(Duration.TryParse(text, out double seconds));
            Assert.Equal(expected, seconds);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("m")]
        [InlineData("0")]
        [InlineData("-5m")]
        [InlineData("1.5h")]
        [InlineData("99999999d")]
        [InlineData("soon")]
        public void Duration_rejects(string text) => Assert.False(Duration.TryParse(text, out _));

        [Theory]
        [InlineData(0.2, "1s")]
        [InlineData(59.5, "1m")]
        [InlineData(125, "2m 5s")]
        [InlineData(5400, "1h 30m")]
        [InlineData(90000, "1d 1h")]
        public void Duration_formats(double seconds, string expected) => Assert.Equal(expected, Duration.Format(seconds));
    }
}
