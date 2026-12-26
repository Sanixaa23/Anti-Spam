using System.Collections.Generic;
using System.Linq;
using Rocket.API;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Player;
using Sanixaa.Anti_Spam.Core;
using Sanixaa.Anti_Spam.Discord;

namespace Sanixaa.Anti_Spam.Commands
{
    // Rocket creates this class by itself when the plugin loads.
    public class CommandAntiSpam : IRocketCommand
    {
        private const double DefaultMuteSeconds = 600;

        public AllowedCaller AllowedCaller => AllowedCaller.Both;
        public string Name => "antispam";
        public string Help => "Mute, unmute and inspect players, or reload the Anti-Spam configuration.";
        public string Syntax => "<mute|unmute|status|reload> [player] [duration] [reason]";
        public List<string> Aliases => new List<string>();
        public List<string> Permissions => new List<string> { "antispam.admin" };

        private static AntiSpamPlugin Plugin => AntiSpamPlugin.Instance;

        public void Execute(IRocketPlayer caller, string[] command)
        {
            string action = command.Length > 0 ? command[0].ToLowerInvariant() : "";

            if (action == "reload")
            {
                Plugin.ReloadConfiguration();
                Reply(caller, "reloaded");
                return;
            }

            if (command.Length < 2 || action != "mute" && action != "unmute" && action != "status")
            {
                Reply(caller, "usage", "/" + Name + " " + Syntax);
                return;
            }

            if (!TryFindPlayer(command[1], out ulong id, out string name, out UnturnedPlayer player))
            {
                Reply(caller, "player_not_found", command[1]);
                return;
            }

            switch (action)
            {
                case "mute": Mute(caller, id, name, player, command.Skip(2).ToArray()); break;
                case "unmute": Unmute(caller, id, name, player); break;
                case "status": Status(caller, id, name); break;
            }
        }

        private static void Mute(IRocketPlayer caller, ulong id, string name, UnturnedPlayer player, string[] args)
        {
            double seconds = DefaultMuteSeconds;
            if (args.Length > 0 && !Duration.TryParse(args[0], out seconds))
            {
                Reply(caller, "bad_duration", args[0]);
                return;
            }

            Plugin.Guard.Mute(id, seconds, string.Join(" ", args.Skip(1)), Plugin.Now);

            Verdict status = Plugin.Guard.GetStatus(id, Plugin.Now);
            string time = Duration.Format(seconds);

            if (player != null)
                UnturnedChat.Say(player, Plugin.FormatNotice(Plugin.Configuration.Instance.MutedMessage, status));

            Reply(caller, "muted", name, time);
            Plugin.LogConsole($"{caller.DisplayName} muted {name} ({id}) for {time}: {Plugin.Describe(status)}");
            Plugin.SendDiscord(Report("🔇 Player muted by staff", DiscordReport.Red, id, name)
                .With("By", caller.DisplayName)
                .With("Reason", Plugin.Describe(status))
                .With("Duration", time));
        }

        private static void Unmute(IRocketPlayer caller, ulong id, string name, UnturnedPlayer player)
        {
            if (!Plugin.Guard.Unmute(id, Plugin.Now))
            {
                Reply(caller, "not_muted", name);
                return;
            }

            if (player != null) UnturnedChat.Say(player, Plugin.Translate("you_were_unmuted"));

            Reply(caller, "unmuted", name);
            Plugin.LogConsole($"{caller.DisplayName} unmuted {name} ({id})");
            Plugin.SendDiscord(Report("🔊 Player unmuted", DiscordReport.Green, id, name).With("By", caller.DisplayName));
        }

        private static void Status(IRocketPlayer caller, ulong id, string name)
        {
            Verdict status = Plugin.Guard.GetStatus(id, Plugin.Now);

            if (status.Blocked)
                Reply(caller, "status_muted", name, Duration.Format(status.MuteSecondsLeft), Plugin.Describe(status), status.Strikes);
            else
                Reply(caller, "status_clear", name, status.Strikes);
        }

        private static DiscordReport Report(string title, int color, ulong id, string name)
        {
            return new DiscordReport { Title = title, Color = color, PlayerId = id, PlayerName = name };
        }

        private static bool TryFindPlayer(string text, out ulong id, out string name, out UnturnedPlayer player)
        {
            player = UnturnedPlayer.FromName(text);
            if (player != null)
            {
                id = player.CSteamID.m_SteamID;
                name = player.CharacterName;
                return true;
            }

            // Offline players: individual SteamID64s start here.
            name = text;
            return ulong.TryParse(text, out id) && id > 76561197960265728UL;
        }

        private static void Reply(IRocketPlayer caller, string key, params object[] args)
        {
            UnturnedChat.Say(caller, Plugin.Translate(key, args));
        }
    }
}
