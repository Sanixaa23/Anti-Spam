using System;
using System.Collections.Generic;
using System.Linq;

namespace Sanixaa.Anti_Spam.Core
{
    /// <summary>
    /// Decides what happens to each chat message. Knows nothing about Unturned: players are ids and time
    /// is a number of seconds that only goes up. Not thread safe; call it from the main thread.
    /// </summary>
    public sealed class SpamGuard
    {
        /// <summary>Shorter messages ("yes", "gg") are naturally repeated and only count towards flooding.</summary>
        public const int MinDuplicateLength = 4;

        private const double NoticeCooldownSeconds = 2;
        private const double CleanupIntervalSeconds = 60;

        private sealed class PlayerState
        {
            public readonly Queue<double> MessageTimes = new Queue<double>();
            public readonly Queue<KeyValuePair<double, string>> Fingerprints = new Queue<KeyValuePair<double, string>>();
            public int Strikes;
            public double LastOffence;
            public double MutedUntil;
            public SpamReason MuteReason;
            public string MuteNote;
            public double NextNotice;
            public double LastSeen;
        }

        private readonly Dictionary<ulong, PlayerState> _players = new Dictionary<ulong, PlayerState>();
        private SpamSettings _settings;
        private LinkDetector _links;
        private double _nextCleanup;

        public SpamGuard(SpamSettings settings)
        {
            Configure(settings);
        }

        public int TrackedPlayers => _players.Count;

        /// <summary>Applies new settings while keeping current strikes and mutes.</summary>
        public void Configure(SpamSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _links = new LinkDetector(settings.AllowedLinks);
        }

        public Verdict Check(ulong playerId, string message, double now)
        {
            Cleanup(now);

            if (string.IsNullOrWhiteSpace(message)) return Verdict.Allowed;

            PlayerState player = GetOrAdd(playerId);
            player.LastSeen = now;

            if (now < player.MutedUntil) return StillMuted(player, now);

            SpamReason reason = Detect(player, message, now);
            return reason == SpamReason.None ? Verdict.Allowed : Punish(player, reason, now);
        }

        /// <summary>
        /// Checks only for a mute set by staff. Used for players who bypass spam detection, so a
        /// deliberate mute still works on them.
        /// </summary>
        public Verdict CheckManualMute(ulong playerId, double now)
        {
            return _players.TryGetValue(playerId, out PlayerState player)
                   && now < player.MutedUntil && player.MuteReason == SpamReason.Manual
                ? StillMuted(player, now)
                : Verdict.Allowed;
        }

        public void Mute(ulong playerId, double seconds, string note, double now)
        {
            PlayerState player = GetOrAdd(playerId);
            player.LastSeen = now;
            player.MutedUntil = now + Math.Max(0, seconds);
            player.MuteReason = SpamReason.Manual;
            player.MuteNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            player.NextNotice = 0;
        }

        /// <summary>Lifts a mute and clears the player's strikes. False if they weren't muted.</summary>
        public bool Unmute(ulong playerId, double now)
        {
            if (!_players.TryGetValue(playerId, out PlayerState player) || now >= player.MutedUntil) return false;

            _players.Remove(playerId);
            return true;
        }

        public Verdict GetStatus(ulong playerId, double now)
        {
            if (!_players.TryGetValue(playerId, out PlayerState player)) return Verdict.Allowed;

            Forgive(player, now);
            return now < player.MutedUntil
                ? new Verdict(SpamAction.AlreadyMuted, player.MuteReason, player.Strikes, player.MutedUntil - now, player.MuteNote, false)
                : new Verdict(SpamAction.Allow, SpamReason.None, player.Strikes, 0, null, false);
        }

        private SpamReason Detect(PlayerState player, string message, double now)
        {
            // Every check records the message, so evaluate all of them before choosing a reason.
            bool advertising = _settings.BlockAdvertising && _links.ContainsForbiddenLink(message);
            bool flood = IsFlood(player, now);
            bool duplicate = _settings.BlockDuplicates && IsDuplicate(player, message, now);

            if (advertising) return SpamReason.Advertising;
            if (flood) return SpamReason.Flood;
            return duplicate ? SpamReason.Duplicate : SpamReason.None;
        }

        private bool IsFlood(PlayerState player, double now)
        {
            Queue<double> times = player.MessageTimes;
            while (times.Count > 0 && now - times.Peek() > _settings.WindowSeconds) times.Dequeue();

            times.Enqueue(now);
            return times.Count > _settings.MaxMessagesInWindow;
        }

        private bool IsDuplicate(PlayerState player, string message, double now)
        {
            Queue<KeyValuePair<double, string>> seen = player.Fingerprints;
            while (seen.Count > 0 && now - seen.Peek().Key > _settings.DuplicateWindowSeconds) seen.Dequeue();

            string fingerprint = MessageText.Fingerprint(message);
            if (fingerprint.Length < MinDuplicateLength) return false;

            seen.Enqueue(new KeyValuePair<double, string>(now, fingerprint));
            return seen.Count(entry => entry.Value == fingerprint) > _settings.MaxDuplicates;
        }

        private Verdict Punish(PlayerState player, SpamReason reason, double now)
        {
            Forgive(player, now);
            player.Strikes++;
            player.LastOffence = now;

            int muteNumber = player.Strikes - _settings.WarningsBeforeMute;
            if (muteNumber <= 0 || _settings.MuteSeconds <= 0)
                return new Verdict(SpamAction.Warn, reason, player.Strikes, 0, null, ShouldNotify(player, now));

            double seconds = Math.Min(
                _settings.MuteSeconds * Math.Pow(_settings.MuteMultiplier, muteNumber - 1),
                _settings.MaxMuteSeconds);

            player.MutedUntil = now + seconds;
            player.MuteReason = reason;
            player.MuteNote = null;
            player.MessageTimes.Clear();
            player.Fingerprints.Clear();
            player.NextNotice = now + NoticeCooldownSeconds;

            return new Verdict(SpamAction.Mute, reason, player.Strikes, seconds, null, true);
        }

        private Verdict StillMuted(PlayerState player, double now)
        {
            return new Verdict(SpamAction.AlreadyMuted, player.MuteReason, player.Strikes,
                player.MutedUntil - now, player.MuteNote, ShouldNotify(player, now));
        }

        private static bool ShouldNotify(PlayerState player, double now)
        {
            if (now < player.NextNotice) return false;

            player.NextNotice = now + NoticeCooldownSeconds;
            return true;
        }

        /// <summary>Clears strikes after enough good behaviour. Time spent muted doesn't count.</summary>
        private void Forgive(PlayerState player, double now)
        {
            if (_settings.ForgiveAfterSeconds <= 0) return; // never

            if (now - Math.Max(player.LastOffence, player.MutedUntil) >= _settings.ForgiveAfterSeconds) player.Strikes = 0;
        }

        private PlayerState GetOrAdd(ulong playerId)
        {
            if (!_players.TryGetValue(playerId, out PlayerState player))
                _players[playerId] = player = new PlayerState();

            return player;
        }

        /// <summary>Forgets players with nothing left to remember, so long uptimes don't leak memory.</summary>
        private void Cleanup(double now)
        {
            if (now < _nextCleanup) return;
            _nextCleanup = now + CleanupIntervalSeconds;

            double memory = Math.Max(_settings.WindowSeconds, _settings.DuplicateWindowSeconds);

            foreach (KeyValuePair<ulong, PlayerState> entry in _players.ToList())
            {
                PlayerState player = entry.Value;
                Forgive(player, now);

                if (player.Strikes == 0 && now >= player.MutedUntil && now - player.LastSeen > memory)
                    _players.Remove(entry.Key);
            }
        }
    }
}
