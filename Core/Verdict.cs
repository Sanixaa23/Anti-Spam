namespace Sanixaa.Anti_Spam.Core
{
    public enum SpamReason
    {
        None,
        Flood,
        Duplicate,
        Advertising,
        Manual
    }

    public enum SpamAction
    {
        /// <summary>Let the message through.</summary>
        Allow,
        /// <summary>Block the message and warn the player.</summary>
        Warn,
        /// <summary>Block the message; the player has just been muted.</summary>
        Mute,
        /// <summary>Block the message; the player was already muted.</summary>
        AlreadyMuted
    }

    public readonly struct Verdict
    {
        public static readonly Verdict Allowed = new Verdict(SpamAction.Allow, SpamReason.None, 0, 0, null, false);

        public SpamAction Action { get; }
        public SpamReason Reason { get; }
        public int Strikes { get; }
        /// <summary>Seconds of mute left. Zero unless the player is muted.</summary>
        public double MuteSecondsLeft { get; }
        /// <summary>Text staff gave for a manual mute, if any.</summary>
        public string Note { get; }
        /// <summary>False when the player was told very recently, so replies can't be used to flood.</summary>
        public bool NotifyPlayer { get; }

        public bool Blocked => Action != SpamAction.Allow;

        public Verdict(SpamAction action, SpamReason reason, int strikes, double muteSecondsLeft, string note, bool notifyPlayer)
        {
            Action = action;
            Reason = reason;
            Strikes = strikes;
            MuteSecondsLeft = muteSecondsLeft;
            Note = note;
            NotifyPlayer = notifyPlayer;
        }
    }
}
