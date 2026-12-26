using System.Collections.Generic;
using System.Linq;
using Sanixaa.Anti_Spam.Core;
using Xunit;

namespace Sanixaa.Anti_Spam.Tests
{
    public class SpamGuardTests
    {
        private const ulong Alice = 1, Bob = 2;

        private static int _unique;
        private static string Unique() => "message " + ++_unique;

        /// <summary>Sends enough different messages at once to commit exactly one flood offence.</summary>
        private static Verdict Flood(SpamGuard guard, ulong id, double now)
        {
            Verdict verdict = Verdict.Allowed;
            for (int i = 0; i < 4 && !verdict.Blocked; i++) verdict = guard.Check(id, Unique(), now);
            return verdict;
        }

        [Fact]
        public void Normal_conversation_is_never_touched()
        {
            var guard = new SpamGuard(new SpamSettings());
            for (int i = 0; i < 500; i++)
                Assert.False(guard.Check(Alice, Unique(), i * 1.5).Blocked);
        }

        [Fact]
        public void Fourth_message_in_the_window_warns_then_mutes()
        {
            var guard = new SpamGuard(new SpamSettings());
            Assert.False(guard.Check(Alice, "one", 0).Blocked);
            Assert.False(guard.Check(Alice, "two", 0.5).Blocked);
            Assert.False(guard.Check(Alice, "three", 1).Blocked);

            Verdict warning = guard.Check(Alice, "four", 1.5);
            Assert.Equal(SpamAction.Warn, warning.Action);
            Assert.Equal(SpamReason.Flood, warning.Reason);

            Verdict mute = guard.Check(Alice, "five", 2);
            Assert.Equal(SpamAction.Mute, mute.Action);
            Assert.Equal(15, mute.MuteSecondsLeft);
        }

        [Fact]
        public void Mute_blocks_until_it_ends_and_only_that_player()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0));
            Flood(guard, Alice, 0);

            Verdict during = guard.Check(Alice, "hello", 10);
            Assert.Equal(SpamAction.AlreadyMuted, during.Action);
            Assert.Equal(5, during.MuteSecondsLeft, 3);

            Assert.False(guard.Check(Bob, "hello", 10).Blocked);
            Assert.False(guard.Check(Alice, "hello", 15).Blocked);
        }

        [Fact]
        public void Repeat_offenders_get_longer_mutes_up_to_the_maximum()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0, muteSeconds: 15, muteMultiplier: 2, maxMuteSeconds: 100));
            var mutes = new List<double>();
            double now = 0;

            for (int i = 0; i < 5; i++)
            {
                Verdict verdict = Flood(guard, Alice, now);
                Assert.Equal(SpamAction.Mute, verdict.Action);
                mutes.Add(verdict.MuteSecondsLeft);
                now += verdict.MuteSecondsLeft + 1;
            }

            Assert.Equal(new double[] { 15, 30, 60, 100, 100 }, mutes);
        }

        [Fact]
        public void Thousands_of_strikes_do_not_overflow()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0, forgiveAfterSeconds: 0));
            double now = 0, last = 0;
            for (int i = 0; i < 3000; i++) { last = Flood(guard, Alice, now).MuteSecondsLeft; now += 1000; }
            Assert.Equal(600, last);
        }

        [Fact]
        public void Strikes_are_forgiven_after_good_behaviour_but_not_while_muted()
        {
            var guard = new SpamGuard(new SpamSettings(muteSeconds: 1000, maxMuteSeconds: 1000, forgiveAfterSeconds: 600));
            Assert.Equal(SpamAction.Warn, Flood(guard, Alice, 0).Action);
            Assert.Equal(SpamAction.Mute, Flood(guard, Alice, 1).Action); // until 1001

            Assert.Equal(2, guard.GetStatus(Alice, 1500).Strikes);
            Assert.Equal(0, guard.GetStatus(Alice, 1601).Strikes);
            Assert.Equal(SpamAction.Warn, Flood(guard, Alice, 1602).Action);
        }

        [Fact]
        public void Zero_means_strikes_are_never_forgiven()
        {
            var guard = new SpamGuard(new SpamSettings(forgiveAfterSeconds: 0));
            Assert.Equal(SpamAction.Warn, Flood(guard, Alice, 0).Action);
            Assert.Equal(SpamAction.Mute, Flood(guard, Alice, 1e6).Action);
        }

        [Fact]
        public void Repeating_a_message_slowly_is_caught()
        {
            var guard = new SpamGuard(new SpamSettings());
            Assert.False(guard.Check(Alice, "Join my group!", 0).Blocked);
            Assert.False(guard.Check(Alice, "join my group", 8).Blocked);
            Assert.Equal(SpamReason.Duplicate, guard.Check(Alice, "JOIN  MY GROUUUP!!!", 16).Reason);
        }

        [Fact]
        public void Repeats_outside_the_window_or_very_short_ones_are_fine()
        {
            var guard = new SpamGuard(new SpamSettings());
            for (int i = 0; i < 10; i++)
            {
                Assert.False(guard.Check(Alice, "anyone selling metal?", i * 16).Blocked);
                Assert.False(guard.Check(Bob, "yes", i * 5).Blocked);
            }
        }

        [Fact]
        public void Advertising_is_blocked_only_when_enabled()
        {
            const string ad = "join discord.gg/abc";
            Assert.False(new SpamGuard(new SpamSettings()).Check(Alice, ad, 0).Blocked);
            Assert.Equal(SpamReason.Advertising, new SpamGuard(new SpamSettings(blockAdvertising: true)).Check(Alice, ad, 0).Reason);
        }

        [Fact]
        public void Muted_players_cannot_make_the_server_flood_them_with_replies()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0));
            Flood(guard, Alice, 0);
            int replies = Enumerable.Range(1, 40).Count(i => guard.Check(Alice, "x", i * 0.25).NotifyPlayer);
            Assert.InRange(replies, 1, 5);
        }

        [Fact]
        public void Staff_mutes_apply_even_to_players_who_bypass_detection()
        {
            var guard = new SpamGuard(new SpamSettings());
            guard.Mute(Alice, 60, " insults ", 0);

            Verdict verdict = guard.CheckManualMute(Alice, 1);
            Assert.True(verdict.Blocked);
            Assert.Equal("insults", verdict.Note);

            Assert.True(guard.Unmute(Alice, 2));
            Assert.False(guard.Unmute(Alice, 2));
            Assert.False(guard.CheckManualMute(Alice, 3).Blocked);
        }

        [Fact]
        public void Automatic_mutes_do_not_apply_to_players_who_bypass_detection()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0));
            Flood(guard, Alice, 0);
            Assert.False(guard.CheckManualMute(Alice, 1).Blocked);
        }

        [Fact]
        public void Reloading_settings_keeps_mutes()
        {
            var guard = new SpamGuard(new SpamSettings(warningsBeforeMute: 0));
            Flood(guard, Alice, 0);
            guard.Configure(new SpamSettings());
            Assert.True(guard.Check(Alice, "hi", 5).Blocked);
        }

        [Fact]
        public void Inactive_players_are_forgotten_but_muted_ones_are_not()
        {
            var guard = new SpamGuard(new SpamSettings());
            for (ulong id = 10; id < 1000; id++) guard.Check(id, "hello there", 0);
            guard.Mute(Alice, 86400, null, 0);

            guard.Check(Bob, "hi", 1000);
            Assert.Equal(2, guard.TrackedPlayers);
            Assert.True(guard.GetStatus(Alice, 1000).Blocked);
        }

        [Fact]
        public void Nonsense_settings_cannot_silence_the_server()
        {
            var guard = new SpamGuard(new SpamSettings(-5, -5, true, -5, -5, true, null, -5, -5, -5, -5, -5));
            for (int i = 1; i < 50; i++) Assert.False(guard.Check(Alice, Unique(), i).Blocked);
        }

        [Fact]
        public void Mute_length_zero_means_warnings_only()
        {
            var guard = new SpamGuard(new SpamSettings(muteSeconds: 0));
            for (int i = 0; i < 5; i++) Assert.Equal(SpamAction.Warn, Flood(guard, Alice, i).Action);
        }
    }
}
