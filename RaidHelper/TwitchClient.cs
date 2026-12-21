using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace RaidHelper
{
    internal sealed class Channel
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Live { get; set; }
        public string Status => Live ? "Live" : "Offline";
        public bool Follower { get; set; }
        public int Sent { get; set; }
        public int Received { get; set; }
    }

    internal sealed class TwitchClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        private readonly string broadcaster;
        private readonly Func<string, CancellationToken, Task<JObject>> get;
        private readonly Func<string, bool> startRaid;

        internal TwitchClient(string broadcaster, Func<string, CancellationToken, Task<JObject>> get,
            Func<string, bool> startRaid)
        {
            this.broadcaster = broadcaster;
            this.get = get;
            this.startRaid = startRaid;
        }

        internal static async Task<JObject> Fetch(string path, string clientId, string token, CancellationToken cancel)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.twitch.tv/helix/" + path))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                request.Headers.Add("Client-Id", clientId);
                using (var response = await Http.SendAsync(request, cancel).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                    int code = (int)response.StatusCode;
                    if ((code == 401 || code == 403) && path.StartsWith("channels/followed?", StringComparison.Ordinal))
                        throw new InvalidOperationException("Reconnect your Twitch broadcaster with user:read:follows permission.");
                        throw new InvalidOperationException(code == 429 ? "Twitch rate limit reached. Try again later." :
                            code == 401 || code == 403 ? "Check your Twitch broadcaster connection and permissions in Streamer.bot." :
                            "Twitch request failed (HTTP " + code + ").");
                    }
                    return JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                }
            }
        }

        private static JArray Rows(JObject response) => response["data"] as JArray
            ?? throw new InvalidOperationException("Twitch returned an unexpected response.");

        internal async Task<List<Channel>> Directory(List<RaidEvent> history, CancellationToken cancel, bool following = false)
        {
            var channels = new Dictionary<string, Channel>();
            string endpoint = following ? "channels/followed?first=100&user_id=" : "channels/followers?first=100&broadcaster_id=";
            string prefix = following ? "broadcaster_" : "user_";
            string cursor = null;
            do
            {
                cancel.ThrowIfCancellationRequested();
                var page = await get(endpoint + Uri.EscapeDataString(broadcaster) +
                    (cursor == null ? "" : "&after=" + Uri.EscapeDataString(cursor)), cancel).ConfigureAwait(false);
                var rows = Rows(page);
                if (!following && channels.Count == 0 && rows.Count == 0 && (int?)page["total"] > 0)
                    throw new InvalidOperationException("Reconnect Twitch with moderator:read:followers permission.");
                foreach (var row in rows)
                {
                    var id = (string)row[prefix + "id"];
                    if (id != broadcaster)
                        channels[id] = new Channel { Id = id, Name = (string)row[prefix + "name"], Follower = !following };
                }
                cursor = (string)page["pagination"]?["cursor"];
            } while (!string.IsNullOrEmpty(cursor));

            foreach (var group in history.Where(e => e.UserId != broadcaster).GroupBy(e => e.UserId))
            {
                int received = group.Count(e => e.Direction == "incoming");
                if (!channels.TryGetValue(group.Key, out var channel))
                {
                    if (following || received == 0) continue;
                    channel = new Channel { Id = group.Key, Name = group.OrderByDescending(e => e.At).First().Name };
                    channels.Add(group.Key, channel);
                }
                channel.Received = received;
                channel.Sent = group.Count() - received;
            }

            var ids = channels.Keys.ToList();
            for (int i = 0; i < ids.Count; i += 100)
            {
                cancel.ThrowIfCancellationRequested();
                var streams = await Streams(ids.GetRange(i, Math.Min(100, ids.Count - i)), cancel).ConfigureAwait(false);
                foreach (var stream in streams)
                {
                    if (!channels.TryGetValue((string)stream["user_id"], out var channel)) continue;
                    channel.Live = true;
                    channel.Name = (string)stream["user_name"] ?? channel.Name;
                }
            }
            return channels.Values.OrderByDescending(c => c.Live).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private async Task<JArray> Streams(IEnumerable<string> ids, CancellationToken cancel)
        {
            var query = string.Join("&", ids.Select(id => "user_id=" + Uri.EscapeDataString(id)));
            return Rows(await get("streams?first=100&" + query, cancel).ConfigureAwait(false));
        }

        internal async Task<List<Channel>> Search(string term, CancellationToken cancel, bool suggest = false)
        {
            var response = await get("search/channels?live_only=true&first=" + (suggest ? 8 : 100) + "&query=" +
                Uri.EscapeDataString(term), cancel).ConfigureAwait(false);
            return Rows(response).Where(row => (bool?)row["is_live"] == true && (string)row["id"] != broadcaster)
                .OrderByDescending(row => string.Equals((string)row["broadcaster_login"], term, StringComparison.OrdinalIgnoreCase))
                .Select(row => new Channel { Id = (string)row["id"], Name = (string)row["display_name"], Live = true })
                .ToList();
        }

        internal async Task Raid(Channel target, CancellationToken cancel)
        {
            if (target == null || !target.Live || target.Id == broadcaster || string.IsNullOrEmpty(target.Id))
                throw new InvalidOperationException("Select another live channel.");
            var streams = await Streams(new[] { target.Id }, cancel).ConfigureAwait(false);
            if (!streams.Any(row => (string)row["user_id"] == target.Id))
                throw new InvalidOperationException(target.Name + " is no longer live. Refresh the list.");
            cancel.ThrowIfCancellationRequested();
            if (!startRaid(target.Id))
                throw new InvalidOperationException("Twitch did not start the raid. Check the channel's raid settings.");
        }
    }
}
