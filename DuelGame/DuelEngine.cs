using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DuelGame
{
    internal sealed class DuelEngine
    {
        private sealed class Challenge
        {
            public string Challenger;
            public string Target;
            public DateTimeOffset Deadline;
        }

        private readonly List<Challenge> pending = new List<Challenge>();
        private readonly Func<bool> challengerWins;
        private readonly Func<string, int> increment;
        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

        internal DuelEngine(Func<bool> challengerWins, Func<string, int> increment)
        {
            this.challengerWins = challengerWins;
            this.increment = increment;
        }

        internal void Clear() => pending.Clear();

        internal DateTimeOffset? NextDeadline => pending.Min(d => (DateTimeOffset?)d.Deadline);

        // The session serializes commands and timer ticks. Sweep before matching so a
        // delayed timer callback cannot accept an expired challenge or cancel a rematch.
        internal List<string> Process(DuelSettings settings, DateTimeOffset now, string command = null,
            string user = null, string rawTarget = null)
        {
            var replies = new List<string>();
            if (!settings.Enabled) return replies;
            foreach (var duel in pending.Where(d => d.Deadline <= now).ToList())
            {
                pending.Remove(duel);
                replies.Add(settings.Format("Expired", duel.Challenger, duel.Target));
            }
            if (command == null || string.IsNullOrWhiteSpace(user)) return replies;

            if (command == "duel")
            {
                var target = (rawTarget ?? "").Trim().TrimStart('@');
                if (!Regex.IsMatch(target, @"\A[A-Za-z0-9_]{1,25}\z"))
                    replies.Add(settings.Format("MissingTarget", user));
                else if (Names.Equals(user, target))
                    replies.Add(settings.Format("SelfDuel", user));
                else if (Busy(user))
                    replies.Add(settings.Format("AlreadyChallenged", user));
                else if (Busy(target))
                    replies.Add(settings.Format("TargetBusy", user, target));
                else
                {
                    pending.Add(new Challenge
                    {
                        Challenger = user, Target = target, Deadline = now.AddSeconds(settings.TimeoutSeconds)
                    });
                    replies.Add(settings.Format("Challenge", user, target, settings.TimeoutSeconds));
                }
                return replies;
            }

            if (command != "accept" && command != "reject") throw new ArgumentException(nameof(command));
            var match = pending.Find(d => Names.Equals(d.Target, user));
            if (match == null)
                replies.Add(settings.Format(command == "accept" ? "NoAccept" : "NoReject", user));
            else if (command == "reject")
            {
                pending.Remove(match);
                replies.Add(settings.Format("Rejected", user, match.Challenger));
            }
            else
            {
                var won = challengerWins();
                var winner = won ? match.Challenger : user;
                var loser = won ? user : match.Challenger;
                var key = "duel_" + winner.ToLowerInvariant() + "_vs_" + loser.ToLowerInvariant();
                var wins = increment(key);
                pending.Remove(match);
                replies.Add(settings.Format("Result", winner, loser, wins));
            }
            return replies;
        }

        private bool Busy(string user) =>
            pending.Any(d => Names.Equals(d.Challenger, user) || Names.Equals(d.Target, user));
    }
}
