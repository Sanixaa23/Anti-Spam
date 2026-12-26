using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using Rocket.API;
using Rocket.Core.Logging;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Events;
using Rocket.Unturned.Player;
using Sanixaa.Anti_Spam.Commands;
using Xunit;

// The plugin and the fakes use static state, like the game.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Sanixaa.Anti_Spam.Tests
{
    public sealed class PluginTests : IDisposable
    {
        // Exactly what version 1.0 wrote.
        private const string Version1Config = @"<?xml version=""1.0"" encoding=""utf-8""?>
<Anti_SpamConfiguration xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"" xmlns:xsd=""http://www.w3.org/2001/XMLSchema"">
  <WindowSeconds>6</WindowSeconds>
  <MaxMessagesInWindow>2</MaxMessagesInWindow>
  <MuteSeconds>25</MuteSeconds>
  <MutedMessage>Dont Spam! {sec} seconds</MutedMessage>
  <WarningMessage>Spam detected</WarningMessage>
  <BypassPermission>vip.chat</BypassPermission>
  <LogToConsole>true</LogToConsole>
  <LogToDiscord>false</LogToDiscord>
  <DiscordWebhookUrl />
  <DiscordUsername>Anti-Spam</DiscordUsername>
  <DiscordMention />
</Anti_SpamConfiguration>";

        private readonly AntiSpamPlugin _plugin = new AntiSpamPlugin();
        private readonly UnturnedPlayer _bob = NewPlayer("Bob", 76561198000000001);
        private readonly UnturnedPlayer _staff = NewPlayer("Staff", 76561198000000002);

        public PluginTests()
        {
            UnturnedPlayer.Online.Clear();
            UnturnedPlayer.Online.AddRange(new[] { _bob, _staff });
            Logger.Lines.Clear();
            UnturnedChat.Console.Clear();
        }

        public void Dispose()
        {
            if (AntiSpamPlugin.Instance != null) _plugin.Stop();
        }

        private static UnturnedPlayer NewPlayer(string name, ulong id)
            => new UnturnedPlayer { CharacterName = name, CSteamID = new CSteamID { m_SteamID = id } };

        private static bool Say(UnturnedPlayer player, string message) => UnturnedPlayerEvents.Fire(player, message);
        private static void Command(IRocketPlayer caller, params string[] args) => new CommandAntiSpam().Execute(caller, args);

        [Fact]
        public void Spammer_is_warned_then_muted_and_told_why()
        {
            _plugin.Start();
            Assert.Equal(new[] { false, false, false, true, true }, new[] { "a", "b", "c", "d", "e" }.Select(m => Say(_bob, m)));
            Assert.Equal(new[]
            {
                "Please stop: sending messages too fast. Next time you will be muted.",
                "You are muted for 15s. Reason: sending messages too fast."
            }, _bob.Inbox);
            Assert.Contains(Logger.Lines, line => line.Contains("Muted Bob (76561198000000001) for 15s"));
        }

        [Fact]
        public void Commands_are_not_chat()
        {
            _plugin.Start();
            for (int i = 0; i < 20; i++) Assert.False(Say(_bob, "/home"));
            Assert.Empty(_bob.Inbox);

            // Rocket shows these to everyone, so they must count.
            for (int i = 0; i < 3; i++) Say(_bob, "@spam" + i);
            Assert.True(Say(_bob, "@spam"));
        }

        [Fact]
        public void Messages_blocked_by_other_plugins_are_left_alone()
        {
            _plugin.Start();
            for (int i = 0; i < 20; i++) Assert.True(UnturnedPlayerEvents.Fire(_bob, "x", cancel: true));
            Assert.Empty(_bob.Inbox);
        }

        [Fact]
        public void Bypass_skips_detection_but_not_a_staff_mute()
        {
            _plugin.Start();
            _bob.Permissions.Add("antispam.bypass");
            for (int i = 0; i < 20; i++) Assert.False(Say(_bob, "same message"));

            Command(_staff, "mute", "Bob", "10m", "being", "rude");
            Assert.True(Say(_bob, "hey"));
            Assert.Equal("You are muted for 10m. Reason: being rude.", _bob.Inbox[0]);

            Command(_staff, "unmute", "Bob");
            Assert.False(Say(_bob, "hey"));
        }

        [Fact]
        public void Version_1_configuration_keeps_working_and_gains_new_settings()
        {
            _plugin.Start(Version1Config);
            Anti_SpamConfiguration cfg = _plugin.Configuration.Instance;
            Assert.Equal((6f, 2, 25, "vip.chat"), (cfg.WindowSeconds, cfg.MaxMessagesInWindow, cfg.MuteSeconds, cfg.BypassPermission));
            Assert.True(cfg.BlockDuplicates);

            for (int i = 0; i < 4; i++) Say(_bob, "m" + i);
            Assert.Equal(new[] { "Spam detected", "Dont Spam! 25 seconds" }, _bob.Inbox);
            Assert.Contains("<BlockAdvertising>", _plugin.Configuration.Xml);
        }

        [Fact]
        public void Allowed_links_do_not_multiply_when_reloading()
        {
            _plugin.Start();
            for (int i = 0; i < 3; i++) Command(_staff, "reload");
            Assert.Equal(3, _plugin.Configuration.Instance.AllowedLinks.Length);
        }

        [Fact]
        public void Reload_applies_changes_and_keeps_mutes()
        {
            _plugin.Start();
            Command(_staff, "mute", "Bob");
            _plugin.Configuration.Xml = _plugin.Configuration.Xml.Replace("<BlockAdvertising>false", "<BlockAdvertising>true");
            Command(_staff, "reload");
            Assert.True(Say(_bob, "hello"));
            Assert.True(Say(_staff, "evil.com"));
        }

        [Fact]
        public void Commands_work_from_the_console_and_on_offline_players()
        {
            _plugin.Start();
            var console = new ConsolePlayer();
            Command(console, "mute", "76561198000000099", "1h");
            Command(console, "status", "76561198000000099");
            Command(console, "unmute", "76561198000000099");
            Command(console, "unmute", "76561198000000099");
            Command(console, "status", "Bob");
            Assert.Equal(new[]
            {
                "76561198000000099 is now muted for 1h.",
                "76561198000000099: muted for 1h (muted by staff), 0 strike(s).",
                "76561198000000099 is no longer muted.",
                "76561198000000099 is not muted.",
                "Bob: not muted, 0 strike(s)."
            }, UnturnedChat.Console);
        }

        [Fact]
        public void Wrong_input_gets_a_helpful_answer()
        {
            _plugin.Start();
            Command(_staff);
            Command(_staff, "explode", "Bob");
            Command(_staff, "mute");
            Command(_staff, "mute", "Nobody");
            Command(_staff, "mute", "Bob", "rude");
            Assert.All(_staff.Inbox.Take(3), line => Assert.StartsWith("Usage: /antispam", line));
            Assert.StartsWith("Player \"Nobody\" not found", _staff.Inbox[3]);
            Assert.StartsWith("\"rude\" is not a valid duration", _staff.Inbox[4]);
            Assert.False(Say(_bob, "still free"));
        }

        [Fact]
        public void Discord_receives_a_report()
        {
            using var server = new FakeDiscord();
            _plugin.Start(Version1Config
                .Replace("<LogToDiscord>false", "<LogToDiscord>true")
                .Replace("<DiscordWebhookUrl />", "<DiscordWebhookUrl>" + server.Url + "</DiscordWebhookUrl>"));

            for (int i = 0; i < 3; i++) Say(_bob, "msg " + i);
            server.WaitFor(1);

            JToken embed = JObject.Parse(server.Bodies.Single())["embeds"][0];
            Assert.Equal("⚠️ Spam warning", (string)embed["title"]);
            Assert.Equal("msg 2", (string)embed["fields"].Last["value"]);
        }

        [Fact]
        public void Bad_webhook_url_is_reported_once_and_chat_still_works()
        {
            _plugin.Start(Version1Config.Replace("<LogToDiscord>false", "<LogToDiscord>true"));
            for (int i = 0; i < 4; i++) Say(_bob, "m" + i);
            Assert.Single(Logger.Lines, line => line.StartsWith("WARN"));
        }

        [Fact]
        public void Nothing_happens_after_unloading()
        {
            _plugin.Start();
            _plugin.Stop();
            for (int i = 0; i < 20; i++) Assert.False(Say(_bob, "x"));
        }
    }
}
