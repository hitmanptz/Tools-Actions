using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace AdvancedTimers.Tests
{
    public class TimerTests
    {
        private static readonly DateTime Hour = new DateTime(2026, 12, 21, 23, 0, 0, DateTimeKind.Utc);
        private static ChatTimer Item(int interval = 10) => new ChatTimer
        {
            Name = "Welcome", Message = "Hello", Interval = interval, Services = Service.Twitch
        };

        [Fact]
        public void LastSlotDrainsAndMidnightRestartsWithShortestInterval()
        {
            var a = Item(50);
            var b = Item(25);
            var queue = new Schedule(new Configuration { MinimumMessages = 0, Timers = { a, b } });
            queue.SetLive(Service.Twitch, true);
            Assert.Null(queue.Take(Hour.AddMinutes(49), out _));
            Assert.Same(b, queue.Take(Hour.AddMinutes(50), out _));
            Assert.Null(queue.Take(Hour.AddMinutes(50).AddSeconds(30), out _));
            Assert.Same(a, queue.Take(Hour.AddMinutes(51), out _));
            Assert.Same(b, queue.Take(Hour.AddHours(1), out _));
            Assert.Same(a, queue.Take(Hour.AddMinutes(61), out _));
        }

        [Fact]
        public void QuietChatWaitsIndependentlyAndBotResetsOnlyItsOwnCount()
        {
            var timer = Item();
            timer.Services |= Service.Kick | Service.YouTube;
            var queue = new Schedule(new Configuration { Timers = { timer } });
            queue.SetLive(Service.Twitch, true);
            queue.SetLive(Service.Kick, true);
            queue.Chat(Service.Twitch, false);
            queue.Chat(Service.Kick, false);
            queue.Chat(Service.Kick, true);
            queue.Chat(Service.Twitch, false);
            queue.Chat(Service.Kick, false);
            Assert.Same(timer, queue.Take(Hour, out var first));
            Assert.Equal(Service.Twitch, first);
            Assert.Null(queue.Take(Hour.AddMinutes(1), out _));
            queue.Chat(Service.Kick, false);
            Assert.Same(timer, queue.Take(Hour.AddMinutes(2), out var second));
            Assert.Equal(Service.Kick, second);
            Assert.Null(queue.Take(Hour.AddMinutes(3), out _));
        }

        [Fact]
        public void BypassDoesNotWaitBehindQuietChatAndRemovedTimerCannotFire()
        {
            var blocked = Item();
            var bypass = Item();
            bypass.IgnoreMinimum = true;
            var queue = new Schedule(new Configuration { Timers = { blocked, bypass } });
            Assert.Null(queue.Take(Hour, out _));
            queue.SetLive(Service.Twitch, true);
            Assert.Same(bypass, queue.Take(Hour.AddMinutes(10), out _));
            queue.Update(new Configuration { MinimumMessages = 0, Timers = { bypass } });
            Assert.Null(queue.Take(Hour.AddMinutes(11), out _));
        }

        [Fact]
        public void ActionRunsOnceAndNeverFallsBackToChatEvenAfterRemoval()
        {
            var timer = Item();
            timer.Mode = Delivery.Action;
            timer.ActionId = Guid.NewGuid();
            var choices = new List<ActionChoice> { new ActionChoice { Id = timer.ActionId.Value } };
            var runs = new List<Service>();
            var errors = new List<string>();
            var output = new TimerOutput(() => choices, (p, text, announce) => Assert.Fail("Unexpected send"),
                (id, targets) => { runs.Add(targets); return true; }, errors.Add);
            var both = Service.Twitch | Service.YouTube;
            output.Dispatch(timer, both, p => Assert.Fail("Unexpected reset"));
            choices.Clear();
            output.Dispatch(timer, both, p => Assert.Fail("Unexpected reset"));
            Assert.Equal(both, Assert.Single(runs));
            Assert.Single(errors);
        }

        [Fact]
        public void AnnouncementFallsBackToChatAndFailureDoesNotBlockOtherServices()
        {
            var timer = Item();
            timer.Mode = Delivery.Announcement;
            var sent = new List<Service>();
            var flags = new List<bool>();
            var errors = new List<string>();
            var output = new TimerOutput(null, (p, text, announce) =>
            {
                flags.Add(announce);
                if (p == Service.Kick) throw new IOException();
            }, null, errors.Add);
            output.Dispatch(timer, Service.Twitch | Service.Kick | Service.YouTube, sent.Add);
            Assert.Equal(new[] { true, false, false }, flags);
            Assert.Equal(new[] { Service.Twitch, Service.YouTube }, sent);
            Assert.Single(errors);
        }

        [Fact]
        public void InvalidEditDoesNotOverwriteSavedTimers()
        {
            var path = Path.GetTempFileName();
            try
            {
                var timer = Item();
                timer.Services |= Service.YouTube;
                var config = new Configuration { Timers = { timer } };
                config.Save(path);
                timer.Interval = 0;
                Assert.Throws<InvalidDataException>(() => config.Save(path));
                var saved = Assert.Single(Configuration.Load(path).Timers);
                Assert.Equal(10, saved.Interval);
                Assert.Equal(timer.Services, saved.Services);
                Assert.Equal(timer.Id, saved.Id);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void ActionInspectionRespectsDisabledGroups()
        {
            var action = new ActionChoice { Id = Guid.NewGuid() };
            var path = Path.GetTempFileName();
            try
            {
                string json = "{\"actions\":[{\"id\":\"" + action.Id +
                    "\",\"subActions\":[{\"enabled\":false,\"subActions\":[{\"type\":10}]}]}]}";
                File.WriteAllText(path, json);
                Assert.NotNull(action.Warning(path));
                File.WriteAllText(path, json.Replace("false", "true"));
                Assert.Null(action.Warning(path));
            }
            finally { File.Delete(path); }
        }
    }
}
