using System;
using System.Collections.Generic;
using System.Linq;

namespace AdvancedTimers
{
    internal sealed class Schedule
    {
        internal static readonly Service[] Platforms = { Service.Twitch, Service.Kick, Service.YouTube };
        private readonly Dictionary<Service, int> viewers = Platforms.ToDictionary(p => p, p => 0);
        private sealed class Slot
        {
            public ChatTimer Timer;
            public Service Waiting;
        }

        private readonly List<Slot> pending = new List<Slot>();
        private Configuration settings;
        private Service online;
        private long lastMinute = -1;

        internal Schedule(Configuration settings) { this.settings = settings; }

        internal void Update(Configuration next)
        {
            // Edits replace a timer object. Keep unrelated timers in their FIFO positions.
            pending.RemoveAll(slot => !next.Timers.Contains(slot.Timer));
            settings = next;
        }

        internal void SetLive(Service platform, bool live)
        {
            if (live) online |= platform;
            else
            {
                online &= ~platform;
                viewers[platform] = 0;
                foreach (var slot in pending) slot.Waiting &= ~platform;
                pending.RemoveAll(slot => slot.Waiting == Service.None);
            }
        }

        internal void Chat(Service platform, bool fromBot)
        {
            if (fromBot) viewers[platform] = 0;
            else if (online.HasFlag(platform) && viewers[platform] < int.MaxValue) viewers[platform]++;
        }

        internal string Status => string.Join("     ", Platforms.Select(p =>
            p + (online.HasFlag(p) ? "  Live / " + viewers[p] : "  Offline")));

        internal ChatTimer Take(DateTime utc, out Service targets)
        {
            targets = Service.None;
            long minute = utc.Ticks / TimeSpan.TicksPerMinute;
            if (minute <= lastMinute) return null;
            if (minute / 60 != lastMinute / 60) pending.Clear();
            lastMinute = minute;

            // Generate this UTC hour's slots on demand, including :00. Never replay missed ticks.
            foreach (var timer in settings.Timers.OrderBy(t => t.Interval))
            {
                var live = timer.Services & online;
                if (!timer.Enabled || utc.Minute % timer.Interval != 0 || live == Service.None) continue;
                var existing = pending.Find(slot => slot.Timer == timer);
                if (existing == null) pending.Add(new Slot { Timer = timer, Waiting = live });
                else existing.Waiting |= live;
            }

            // One timer per minute. A quiet chat must not block another service or a bypass.
            for (int i = 0; i < pending.Count; i++)
            {
                var slot = pending[i];
                var timer = slot.Timer;
                foreach (var platform in Platforms)
                    if ((slot.Waiting & platform) != 0 &&
                        (timer.IgnoreMinimum || viewers[platform] >= settings.MinimumMessages))
                        targets |= platform;
                if (targets == Service.None) continue;
                slot.Waiting &= ~targets;
                // A multi-service action owns its routing and must never be run twice for one slot.
                pending.RemoveAt(i);
                if (slot.Waiting != Service.None && timer.Mode != Delivery.Action) pending.Add(slot);
                return timer;
            }
            return null;
        }
    }
}
