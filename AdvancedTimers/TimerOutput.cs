using System;
using System.Collections.Generic;
using System.Linq;

namespace AdvancedTimers
{
    internal sealed class TimerOutput
    {
        internal readonly Func<List<ActionChoice>> Actions;
        private readonly Action<Service, string, bool> send;
        private readonly Func<Guid, Service, bool> run;
        private readonly Action<string> log;

        internal TimerOutput(Func<List<ActionChoice>> actions, Action<Service, string, bool> send,
            Func<Guid, Service, bool> run, Action<string> log)
        {
            Actions = actions;
            this.send = send;
            this.run = run;
            this.log = log;
        }

        internal void Dispatch(ChatTimer timer, Service targets, Action<Service> sent)
        {
            if (timer.Mode == Delivery.Action)
            {
                var id = timer.ActionId.Value;
                if (!Actions().Any(a => a.Id == id) || !run(id, targets))
                    log(timer.Name + ": action unavailable or failed (" + id + ").");
                return;
            }

            foreach (var platform in Schedule.Platforms)
            {
                if (!targets.HasFlag(platform)) continue;
                try
                {
                    send(platform, timer.Message, platform == Service.Twitch && timer.Mode == Delivery.Announcement);
                    sent(platform);
                }
                catch (Exception ex) { log(timer.Name + " / " + platform + ": " + ex.Message); }
            }
        }
    }
}
