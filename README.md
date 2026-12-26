# Anti-Spam

A chat spam filter for [Unturned](https://store.steampowered.com/app/304930/Unturned/) servers running RocketMod. It warns players who spam, then mutes them, a little longer each time.

- **Flooding:** too many messages in a few seconds.
- **Repeating:** the same message again and again, even with different capitals, accents, spacing or streeetched letters.
- **Advertising** (off by default): links, Discord invites and server IPs, except the ones you allow.
- **Staff commands** to mute, unmute and check players.
- **Discord reports** through a webhook. Player names and messages can never ping anyone.

Commands such as `/home` are never counted as chat.

## Install

1. Build `Anti-Spam.dll` ([see below](#build)), or download it from the latest successful run on the [Actions](../../actions) tab.
2. Put it in your server's `Rocket/Plugins` folder and restart the server. No other libraries are needed.
3. Edit `Rocket/Plugins/Anti-Spam/Anti-Spam.configuration.xml`, then run `/antispam reload`.

> **Testing it yourself?** Server admins bypass the filter. Use a non-admin account.

## Commands

| Command | What it does |
| --- | --- |
| `/antispam mute <player> [duration] [reason]` | Mutes a player. Durations look like `30s`, `10m`, `2h`, `1d`. Default: `10m`. |
| `/antispam unmute <player>` | Lifts a mute and clears the player's strikes. |
| `/antispam status <player>` | Shows the current mute and strikes. |
| `/antispam reload` | Applies configuration changes and keeps current mutes. |

They also work from the console. For offline players, use the SteamID64.

| Permission | Who should have it |
| --- | --- |
| `antispam.admin` | Staff who may use the commands. |
| `antispam.bypass` | Players the filter should ignore. A mute by staff still applies to them. |

`antispam.*` grants both.

## Configuration

| Setting | Default | Meaning |
| --- | --- | --- |
| `WindowSeconds`, `MaxMessagesInWindow` | `4`, `3` | Allow this many messages within this time. |
| `BlockDuplicates` | `true` | Catch repeated messages. Those under 4 letters ("yes", "gg") are ignored. |
| `DuplicateWindowSeconds`, `MaxDuplicates` | `30`, `2` | Allow the same message this many times within this time. |
| `BlockAdvertising` | `false` | Catch links, invites and IPs. |
| `AllowedLinks` | YouTube, Steam Community | A site (`example.com`, includes subdomains), one invite (`discord.gg/yourcode`) or an IP. |
| `WarningsBeforeMute` | `1` | Warnings before the first mute. |
| `MuteSeconds` | `15` | Length of the first mute. `0` means warnings only. |
| `MuteMultiplier`, `MaxMuteSeconds` | `2`, `600` | Each further mute is this many times longer, up to the maximum. `1` keeps them all equal. |
| `ForgiveAfterSeconds` | `600` | Clear strikes after this long without spamming. `0` means never. |
| `WarningMessage`, `MutedMessage` | | What players see. Supports `{reason}`; the mute message also supports `{time}` ("1m 30s") and `{sec}` ("90"). |
| `BypassPermission` | `antispam.bypass` | Permission that skips the filter. |
| `LogToConsole` | `true` | Log warnings and mutes. |
| `LogToDiscord`, `DiscordWebhookUrl` | `false` | Send them to Discord too. Keep the URL secret. |
| `DiscordUsername`, `DiscordMention` | `Anti-Spam` | Name to post as, and who to ping: `<@&ROLE_ID>` or `<@USER_ID>`. |

All other texts, including the reasons, can be translated in `Anti-Spam.en.translation.xml` in the same folder.

Mutes are kept in memory, so a server restart or a full plugin reload lifts them.

## Upgrading from version 1

Replace the DLL. Your configuration keeps working and the new settings are added to it. What changes:

- Repeated messages are now caught. Set `BlockDuplicates` to `false` if you don't want that.
- Mutes get longer for repeat offenders. Set `MuteMultiplier` to `1` for the old behaviour.
- Strikes are cleared after 10 minutes. Set `ForgiveAfterSeconds` to `0` for the old behaviour.
- `ShimmyMySherbet.DiscordWebhooks` is no longer used by this plugin.

## Build

With the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer, on any system:

```
dotnet build Anti-Spam.csproj -c Release
dotnet test tests/Anti-Spam.Tests
```

The plugin ends up in `bin/Release/net48/Anti-Spam.dll`. The detection rules are in `Core/`, which has no Unturned dependencies.

## License

[MIT](LICENSE)
