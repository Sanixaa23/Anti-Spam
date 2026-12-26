using System;
using System.Diagnostics;
using Rocket.API;
using Rocket.API.Collections;
using Rocket.Core.Plugins;
using Rocket.Core.Utils;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Events;
using Rocket.Unturned.Player;
using Sanixaa.Anti_Spam.Core;
using Sanixaa.Anti_Spam.Discord;
using SDG.Unturned;
using UnityEngine;
using RocketLogger = Rocket.Core.Logging.Logger;

namespace Sanixaa.Anti_Spam
{
    public class AntiSpamPlugin : RocketPlugin<Anti_SpamConfiguration>
    {
        private const string LogPrefix = "[Sanixaa Anti-Spam] ";

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private SpamGuard _guard;
        private DiscordWebhook _discord;

        public static AntiSpamPlugin Instance { get; private set; }

        internal SpamGuard Guard => _guard;
        internal double Now => _clock.Elapsed.TotalSeconds;

        public override TranslationList DefaultTranslations => new TranslationList
        {
            { "reason_flood", "sending messages too fast" },
            { "reason_duplicate", "repeating the same message" },
            { "reason_advertising", "advertising" },
            { "reason_manual", "muted by staff" },
            { "usage", "Usage: {0}" },
            { "player_not_found", "Player \"{0}\" not found. Use a SteamID64 for offline players." },
            { "bad_duration", "\"{0}\" is not a valid duration. Examples: 30s, 10m, 2h, 1d." },
            { "muted", "{0} is now muted for {1}." },
            { "unmuted", "{0} is no longer muted." },
            { "you_were_unmuted", "You can chat again." },
            { "not_muted", "{0} is not muted." },
            { "status_muted", "{0}: muted for {1} ({2}), {3} strike(s)." },
            { "status_clear", "{0}: not muted, {1} strike(s)." },
            { "reloaded", "Anti-Spam configuration reloaded." }
        };

        protected override void Load()
        {
            Instance = this;
            _guard = new SpamGuard(Configuration.Instance.ToSettings());
            StartDiscord();

            UnturnedPlayerEvents.OnPlayerChatted += OnPlayerChatted;

            Anti_SpamConfiguration cfg = Configuration.Instance;
            RocketLogger.Log(LogPrefix + $"Loaded. Window={cfg.WindowSeconds}s Max={cfg.MaxMessagesInWindow} Mute={cfg.MuteSeconds}s");
        }

        protected override void Unload()
        {
            UnturnedPlayerEvents.OnPlayerChatted -= OnPlayerChatted;
            StopDiscord();
            Instance = null;

            RocketLogger.Log(LogPrefix + "Unloaded.");
        }

        /// <summary>Re-reads the configuration file without lifting current mutes.</summary>
        internal void ReloadConfiguration()
        {
            Configuration.Load();
            _guard.Configure(Configuration.Instance.ToSettings());
            StopDiscord();
            StartDiscord();
        }

        private void OnPlayerChatted(UnturnedPlayer player, ref Color color, string message, EChatMode chatMode, ref bool cancel)
        {
            if (player == null || cancel || string.IsNullOrWhiteSpace(message)) return;

            // Commands run and stay hidden whatever we do here. This must be the very same test Rocket
            // uses to hide them (culture-sensitive), or a message could count as a command here and
            // still be shown to everyone.
            if (message.StartsWith("/")) return;

            Anti_SpamConfiguration cfg = Configuration.Instance;
            ulong id = player.CSteamID.m_SteamID;

            bool bypass = !string.IsNullOrEmpty(cfg.BypassPermission) && player.HasPermission(cfg.BypassPermission);
            Verdict verdict = bypass ? _guard.CheckManualMute(id, Now) : _guard.Check(id, message, Now);
            if (!verdict.Blocked) return;

            cancel = true;

            if (verdict.NotifyPlayer)
                UnturnedChat.Say(player, FormatNotice(verdict.Action == SpamAction.Warn ? cfg.WarningMessage : cfg.MutedMessage, verdict));

            if (verdict.Action != SpamAction.AlreadyMuted) Report(player, message, verdict);
        }

        internal string Describe(Verdict verdict)
        {
            if (verdict.Reason == SpamReason.Manual && verdict.Note != null) return verdict.Note;
            return Translate("reason_" + verdict.Reason.ToString().ToLowerInvariant());
        }

        internal string FormatNotice(string template, Verdict verdict)
        {
            return (template ?? "")
                .Replace("{sec}", Math.Ceiling(verdict.MuteSecondsLeft).ToString("0"))
                .Replace("{time}", Duration.Format(verdict.MuteSecondsLeft))
                .Replace("{reason}", Describe(verdict));
        }

        private void Report(UnturnedPlayer player, string message, Verdict verdict)
        {
            bool muted = verdict.Action == SpamAction.Mute;
            string reason = Describe(verdict);
            string time = Duration.Format(verdict.MuteSecondsLeft);

            LogConsole(muted
                ? $"Muted {player.CharacterName} ({player.CSteamID}) for {time}: {reason}"
                : $"Warned {player.CharacterName} ({player.CSteamID}): {reason}");

            SendDiscord(new DiscordReport
                {
                    Title = muted ? "🔇 Player muted" : "⚠️ Spam warning",
                    Color = muted ? DiscordReport.Red : DiscordReport.Yellow,
                    PlayerName = player.CharacterName,
                    PlayerId = player.CSteamID.m_SteamID
                }
                .With("Reason", reason)
                .With("Duration", muted ? time : null)
                .With("Strikes", verdict.Strikes.ToString())
                .With("Message", message));
        }

        internal void LogConsole(string text)
        {
            if (Configuration.Instance.LogToConsole) RocketLogger.Log(LogPrefix + text);
        }

        internal void SendDiscord(DiscordReport report)
        {
            if (_discord == null) return;

            Anti_SpamConfiguration cfg = Configuration.Instance;
            _discord.Send(report.ToJson(cfg.DiscordUsername, cfg.DiscordMention, DateTime.UtcNow));
        }

        private void StartDiscord()
        {
            Anti_SpamConfiguration cfg = Configuration.Instance;
            if (!cfg.LogToDiscord) return;

            if (!DiscordWebhook.TryParseUrl(cfg.DiscordWebhookUrl, out Uri url))
            {
                RocketLogger.LogWarning(LogPrefix + "LogToDiscord is on, but DiscordWebhookUrl is not a valid URL.");
                return;
            }

            _discord = new DiscordWebhook(url, error => TaskDispatcher.QueueOnMainThread(
                () => RocketLogger.LogWarning(LogPrefix + "Discord webhook error: " + error)));
        }

        private void StopDiscord()
        {
            _discord?.Dispose();
            _discord = null;
        }
    }
}
