using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using ToolsActions.Hosting;

namespace AdvancedTimers
{
    public sealed class TimerService : IDisposable
    {
        private readonly object gate = new object();
        private readonly string path = Path.Combine(Configuration.Folder, "advanced_timers.json");
        private readonly Schedule schedule;
        private readonly Timer clock;
        private readonly TimerOutput output;
        private readonly Action<string> log;
        private bool disposed;
        private Configuration settings;

        public TimerService(Func<List<ActionChoice>> actions, Action<Service, string, bool> send,
            Func<Guid, Service, bool> run, Action<string> log)
        {
            output = new TimerOutput(actions, send, run, log);
            this.log = log;
            settings = Configuration.Load(path);
            schedule = new Schedule(settings);
            clock = new Timer(Tick, null, Timeout.Infinite, Timeout.Infinite);
            Arm();
        }

        public void Open() => WindowHost.OpenWindow("advanced-timers", () => new TimersWindow(this), log);

        public void SetLive(Service platform, bool live)
        {
            lock (gate) schedule.SetLive(platform, live);
        }

        public void Chat(Service platform, bool fromBot)
        {
            lock (gate) schedule.Chat(platform, fromBot);
        }

        internal Configuration Settings { get { lock (gate) return settings; } }
        internal string Status { get { lock (gate) return disposed ? "Stopped - reopen the editor." : schedule.Status; } }
        internal List<ActionChoice> Actions() => output.Actions().OrderBy(a => a.Name).ToList();

        internal void Save(Configuration next)
        {
            lock (gate)
            {
                if (disposed) throw new InvalidOperationException("Reopen the editor after recompiling.");
                next.Save(path);
                settings = next;
                schedule.Update(next);
            }
        }

        private void Arm()
        {
            long remaining = TimeSpan.TicksPerMinute - DateTime.UtcNow.Ticks % TimeSpan.TicksPerMinute;
            clock.Change((int)(remaining / TimeSpan.TicksPerMillisecond) + 20, Timeout.Infinite);
        }

        private void Tick(object state)
        {
            try
            {
                ChatTimer timer;
                Service targets;
                lock (gate)
                {
                    if (disposed) return;
                    timer = schedule.Take(DateTime.UtcNow, out targets);
                }
                if (timer == null) return;

                // Never hold the scheduler lock while invoking Streamer.bot.
                output.Dispatch(timer, targets, platform => Chat(platform, true));
            }
            catch (Exception ex) { log(ex.ToString()); }
            finally
            {
                lock (gate)
                    if (!disposed) Arm();
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                clock.Dispose();
            }
        }
    }
}
