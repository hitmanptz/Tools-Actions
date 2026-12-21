using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace DuelGame.Tests
{
    public sealed class DuelTests : IDisposable
    {
        private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory();
        private string SettingsPath => Path.Combine(folder.FullName, "duel_game.json");
        private readonly DuelSettings settings = DuelSettings.Defaults();
        private readonly DateTimeOffset start = DateTimeOffset.UtcNow;

        public void Dispose() => folder.Delete(true);

        [Fact]
        public void OnlyInvitedUserCanResolveAndPendingPlayersCannotBeOverwritten()
        {
            var engine = new DuelEngine(null, null);
            string Play(string command, string user, string target = null) =>
                Assert.Single(engine.Process(settings, start, command, user, target));
            Assert.Equal(settings.Format("MissingTarget", "A"), Play("duel", "A", "@"));
            Assert.Equal(settings.Format("SelfDuel", "A"), Play("duel", "A", "@a"));
            Play("duel", "A", "@B");
            Assert.Equal(settings.Format("AlreadyChallenged", "a"), Play("duel", "a", "C"));
            Assert.Equal(settings.Format("TargetBusy", "C", "b"), Play("duel", "C", "@b"));
            Assert.Equal(settings.Format("NoAccept", "A"), Play("accept", "A"));
            Play("duel", "C", "D");
            Assert.Equal(settings.Format("Rejected", "b", "A"), Play("reject", "b"));
            Assert.Equal(settings.Format("NoReject", "B"), Play("reject", "B"));
            Assert.Equal(settings.Format("Rejected", "D", "C"), Play("reject", "D"));
        }

        [Fact]
        public void RematchGetsANewDeadlineAndLateAcceptCannotAwardAWin()
        {
            var engine = new DuelEngine(null, null);
            engine.Process(settings, start, "duel", "A", "B");
            engine.Process(settings, start.AddSeconds(2), "reject", "B");
            engine.Process(settings, start.AddSeconds(10), "duel", "A", "B");
            Assert.Empty(engine.Process(settings, start.AddSeconds(120)));
            Assert.Equal(start.AddSeconds(130), engine.NextDeadline);
            Assert.Equal(new[] { settings.Format("Expired", "A", "B"), settings.Format("NoAccept", "B") },
                engine.Process(settings, start.AddSeconds(130), "accept", "B"));
            Assert.Null(engine.NextDeadline);
        }

        [Fact]
        public void BothWinnersUseOriginalDirectionalWinKeys()
        {
            var wins = new Dictionary<string, int> { ["duel_alice_vs_bob"] = 6, ["duel_bob_vs_alice"] = 1 };
            var first = true;
            var engine = new DuelEngine(() => first, key => ++wins[key]);
            settings.Messages["Result"] = "{0}:{1}:{2}";
            engine.Process(settings, start, "duel", "Alice", "@Bob");
            Assert.Equal("Alice:Bob:7", Assert.Single(engine.Process(settings, start, "accept", "Bob")));
            first = false;
            engine.Process(settings, start, "duel", "Alice", "@Bob");
            Assert.Equal("Bob:Alice:2", Assert.Single(engine.Process(settings, start, "accept", "Bob")));
        }

        [Fact]
        public void SimultaneousAcceptsAwardExactlyOneWin()
        {
            int count = 0;
            var errors = new ConcurrentQueue<string>();
            using var session = new DuelSession(SettingsPath, (_, _, _) => { },
                key => Interlocked.Increment(ref count), errors.Enqueue);
            session.Challenge("Alice", "@Bob");
            Parallel.For(0, 12, _ => session.Accept("Bob"));
            Assert.Empty(errors);
            Assert.Equal(1, count);
        }

        [Fact]
        public void InvalidSettingsCannotReplaceSavedTemplates()
        {
            settings.TimeoutSeconds = 45;
            settings.Messages["Challenge"] = "{1} has {2}s to fight {0}";
            settings.Save(SettingsPath);
            settings.Messages["Challenge"] = "{3}";
            Assert.Throws<InvalidDataException>(() => settings.Save(SettingsPath));
            settings.Messages["Challenge"] = "{0";
            Assert.Throws<InvalidDataException>(() => settings.Save(SettingsPath));
            var saved = DuelSettings.Load(SettingsPath);
            Assert.Equal("Bob has 45s to fight Alice", saved.Format("Challenge", "Alice", "Bob", saved.TimeoutSeconds));
        }

        [Fact]
        public async Task ExpiryRunsWithoutAnotherCommandAndUsesSavedAccountAndMessages()
        {
            var reply = new TaskCompletionSource<(string, bool, bool)>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var session = new DuelSession(SettingsPath, (text, bot, fallback) => reply.TrySetResult((text, bot, fallback)),
                null, error => reply.TrySetException(new Exception(error)));
            settings.Messages["Challenge"] = "";
            settings.Messages["Expired"] = "Time up: {0} vs {1}";
            settings.UseBot = false;
            settings.Fallback = false;
            settings.TimeoutSeconds = 1;
            session.Save(settings);
            session.Challenge("Alice", "@Bob");
            Assert.Equal(("Time up: Alice vs Bob", false, false), await reply.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }
}
