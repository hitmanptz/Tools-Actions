using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace DuelGame
{
    public sealed partial class DuelSession : IDisposable
    {
        private readonly string path;
        private readonly object gate = new object();
        private readonly DuelEngine engine;
        private readonly Action<string, bool, bool> send;
        private readonly Action<string> log;
        private readonly Timer timer;
        private DuelSettings settings;
        private bool disposed;

        public DuelSession(Action<string, bool, bool> send, Func<string, int> increment, Action<string> log)
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "duel_game.json"), send, increment, log)
        {
        }

        internal DuelSession(string path, Action<string, bool, bool> send, Func<string, int> increment, Action<string> log)
        {
            this.path = path;
            this.send = send;
            this.log = log;
            var random = new Random();
            engine = new DuelEngine(() => random.Next(2) == 0, increment);
            settings = DuelSettings.Load(path);
            timer = new Timer(_ => Process(null, null, null), null, Timeout.Infinite, Timeout.Infinite);
        }

        public bool Challenge(string user, string target) => Process("duel", user, target);
        public bool Accept(string user) => Process("accept", user, null);
        public bool Reject(string user) => Process("reject", user, null);

        private bool Process(string command, string user, string target)
        {
            try
            {
                List<string> replies;
                DuelSettings current;
                lock (gate)
                {
                    if (disposed) return false;
                    current = settings;
                    replies = engine.Process(current, DateTimeOffset.UtcNow, command, user, target);
                    var next = engine.NextDeadline;
                    timer.Change(next.HasValue
                        ? Math.Max(1, (int)Math.Ceiling((next.Value - DateTimeOffset.UtcNow).TotalMilliseconds))
                        : Timeout.Infinite, Timeout.Infinite);
                }
                foreach (var reply in replies)
                    if (!string.IsNullOrWhiteSpace(reply)) send(reply, current.UseBot, current.Fallback);
                return true;
            }
            catch (Exception ex)
            {
                log(ex.ToString());
                return false;
            }
        }

        internal void Save(DuelSettings next)
        {
            lock (gate)
            {
                if (disposed) throw new InvalidOperationException("Reopen settings after recompiling the action.");
                next.Save(path);
                settings = next;
                if (!settings.Enabled)
                {
                    timer.Change(Timeout.Infinite, Timeout.Infinite);
                    engine.Clear();
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                timer.Dispose();
                engine.Clear();
            }
        }
    }
}
