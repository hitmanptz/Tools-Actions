using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Xunit;

namespace RaidHelper.Tests
{
    public class RaidTests
    {
        [Fact]
        public void StreamToolsOwnsHistoryEvenBeforeItsFirstRaid()
        {
            using var folder = new TempRoot();
            var history = new RaidHistory(folder.Path);
            Directory.CreateDirectory(Path.Combine(folder.Path, "dlls"));
            File.WriteAllText(Path.Combine(folder.Path, "dlls", "StreamTools.dll"), "");
            history.Record(false, _ => throw new Exception("Recorder must be inactive"), DateTimeOffset.UtcNow);
            Assert.Empty(history.Read());
            Assert.False(Directory.Exists(Path.Combine(folder.Path, "Data")));
            var data = Directory.CreateDirectory(Path.Combine(folder.Path, "Data"));
            var shared = Path.Combine(data.FullName, "raid_history.json");
            const string json = "[{\"Direction\":\"incoming\",\"UserId\":\"42\",\"Name\":\"One\",\"Viewers\":9,\"At\":\"2026-12-21T12:00:00Z\"}]";
            File.WriteAllText(shared, json);
            Assert.Equal("42", Assert.Single(history.Read()).UserId);
            history.Record(true, _ => null, DateTimeOffset.UtcNow);
            Assert.Equal(json, File.ReadAllText(shared));
            Assert.Single(data.GetFiles());
        }

        [Fact]
        public void StandaloneRecordsCompletedRaidsAndIgnoresDuplicateTestAndGuestEvents()
        {
            using var folder = new TempRoot();
            var history = new RaidHistory(folder.Path);
            var now = DateTimeOffset.UtcNow;
            var args = new Dictionary<string, string> { ["userId"] = "11", ["user"] = "First",
                ["raidUserId"] = "22", ["raidUserName"] = "Second", ["viewers"] = "6" };
            string Arg(string key) => args.GetValueOrDefault(key);
            history.Record(false, Arg, now);
            history.Record(false, Arg, now.AddSeconds(3));
            history.Record(true, Arg, now);
            args["isTest"] = "true";
            history.Record(false, Arg, now.AddHours(1));
            args.Remove("isTest");
            args["isFromSharedChatGuest"] = "true";
            history.Record(false, Arg, now.AddHours(2));
            var events = history.Read();
            Assert.Equal(new[] { "11", "22" }, events.Select(e => e.UserId));
            Assert.Equal(new[] { "incoming", "outgoing" }, events.Select(e => e.Direction));
            Assert.False(File.Exists(Path.Combine(folder.Path, "Data", "raid_history.json")));
        }

        [Fact]
        public async Task PagesFollowersBatchesStreamsAndCountsRaidsByStableId()
        {
            var batches = new List<int>();
            Task<JObject> Get(string path, CancellationToken cancel)
            {
                if (path.StartsWith("streams?"))
                {
                    batches.Add(path.Split("&user_id=").Length - 1);
                    return Task.FromResult(JObject.Parse(batches.Count == 1 ?
                        "{data:[{user_id:'1',user_name:'Renamed'}]}" : "{data:[]}"));
                }
                if (path.Contains("&after=next%2Bpage"))
                    return Task.FromResult(JObject.Parse("{data:[{user_id:'101',user_name:'Last'}]}"));
                return Task.FromResult(new JObject
                {
                    ["data"] = new JArray(Enumerable.Range(1, 100).Select(i =>
                        new JObject { ["user_id"] = i.ToString(), ["user_name"] = "User " + i })),
                    ["pagination"] = new JObject { ["cursor"] = "next+page" }
                });
            }
            var twitch = new TwitchClient("999", Get, null);
            var result = await twitch.Directory(new List<RaidEvent>
            {
                new RaidEvent { UserId = "1", Name = "Old", Direction = "incoming" },
                new RaidEvent { UserId = "1", Direction = "outgoing" },
                new RaidEvent { UserId = "102", Name = "Visitor", Direction = "incoming" },
                new RaidEvent { UserId = "102", Name = "Visitor", Direction = "incoming" },
                new RaidEvent { UserId = "103", Name = "Only sent", Direction = "outgoing" }
            }, default);
            Assert.Equal(new[] { 100, 2 }, batches);
            Assert.Equal(101, result.Count(c => c.Follower));
            Assert.Equal(("Renamed", true, 1, 1), (result[0].Name, result[0].Live, result[0].Received, result[0].Sent));
            var visitor = Assert.Single(result, c => !c.Follower);
            Assert.Equal(("102", false, 2, 0), (visitor.Id, visitor.Live, visitor.Received, visitor.Sent));
        }

        [Fact]
        public async Task FollowingUsesBroadcasterFieldsAndKeepsOnlyFollowedChannels()
        {
            var twitch = new TwitchClient("999", (path, _) =>
            {
                if (path.StartsWith("streams?"))
                {
                    Assert.Contains("&user_id=20", path);
                    Assert.DoesNotContain("&user_id=30", path);
                    return Task.FromResult(JObject.Parse("{data:[{user_id:'20',user_name:'Live'}]}"));
                }
                Assert.StartsWith("channels/followed?first=100&user_id=999", path);
                return Task.FromResult(JObject.Parse(path.EndsWith("&after=more")
                    ? "{data:[{broadcaster_id:'20',broadcaster_name:'Live'}]}"
                    : "{data:[{broadcaster_id:'10',broadcaster_name:'Offline'}],pagination:{cursor:'more'}}"));
            }, null);
            var channels = await twitch.Directory(new List<RaidEvent>
            {
                new RaidEvent { UserId = "10", Direction = "outgoing" },
                new RaidEvent { UserId = "20", Direction = "incoming" },
                new RaidEvent { UserId = "30", Direction = "incoming" }
            }, default, following: true);
            Assert.Equal(new[] { "Live", "Offline" }, channels.Select(c => c.Name));
            Assert.Equal(1, channels[0].Received);
            Assert.Equal(1, channels[1].Sent);
        }

        [Fact]
        public async Task SuggestionsAreLiveOnlyAndPrioritizeExactLogin()
        {
            var twitch = new TwitchClient("1", (path, _) =>
            {
                Assert.Contains("live_only=true&first=8&query=demo", path);
                return Task.FromResult(JObject.Parse("{data:[{id:'2',is_live:true,broadcaster_login:'demonstration'}," +
                    "{id:'3',is_live:false},{id:'4',is_live:true,broadcaster_login:'Demo'}]}"));
            }, null);
            var results = await twitch.Search("demo", default, suggest: true);
            Assert.Equal(new[] { "4", "2" }, results.Select(c => c.Id));
        }

        [Fact]
        public async Task SearchFiltersSelfAndOfflineAndRaidRechecksBeforeCallingStreamerBot()
        {
            var started = new List<string>();
            bool live = false;
            var twitch = new TwitchClient("1", (path, _) =>
            {
                if (path.StartsWith("search/"))
                {
                    Assert.Contains("live_only=true", path);
                    Assert.Contains("query=a%26b", path);
                    return Task.FromResult(JObject.Parse("{data:[{id:'1',is_live:true},{id:'2',is_live:false},{id:'3',display_name:'Target',is_live:true}]}"));
                }
                Assert.EndsWith("&user_id=3", path);
                return Task.FromResult(JObject.Parse(live ? "{data:[{user_id:'3'}]}" : "{data:[]}"));
            }, id => { started.Add(id); return true; });
            var target = Assert.Single(await twitch.Search("a&b", default));
            await Assert.ThrowsAsync<InvalidOperationException>(() => twitch.Raid(target, default));
            live = true;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => twitch.Raid(target, new CancellationToken(true)));
            Assert.Empty(started);
            await twitch.Raid(target, default);
            Assert.Equal("3", Assert.Single(started));
        }

        private sealed class TempRoot : IDisposable
        {
            public string Path { get; } = Directory.CreateTempSubdirectory().FullName;
            public void Dispose() => Directory.Delete(Path, true);
        }
    }
}
