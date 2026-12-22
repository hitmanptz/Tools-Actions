using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace SongRequests
{
    internal sealed class Cider
    {
        private const string Api = "http://127.0.0.1:10767/api/v2/";
        private static readonly HttpClient Client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        })
        { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 2 * 1024 * 1024 };

        private readonly HttpClient http;
        private readonly string token;

        internal Cider(string token, HttpClient http = null)
        {
            this.token = token;
            this.http = http ?? Client;
        }

        internal sealed class Notice : Exception
        {
            internal Notice(string key) : base(key) { }
        }

        private JObject Call(string path, JObject body = null)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new Notice("NotConfigured");

            using (var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, Api + path))
            {
                request.Headers.Add("apptoken", token.Trim());
                if (body != null)
                    request.Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");
                using (var response = http.SendAsync(request).GetAwaiter().GetResult())
                {
                    if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                        throw new Notice("AccessDenied");
                    if (response.StatusCode == HttpStatusCode.NotFound && path.StartsWith("amapi/catalog/"))
                        throw new Notice("NoMatch");
                    if (!response.IsSuccessStatusCode)
                        throw new Notice("Failed");
                    var text = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var result = string.IsNullOrWhiteSpace(text) ? new JObject() : JObject.Parse(text);
                    if (result["error"] is JObject || (bool?)result["success"] == false)
                        throw new Notice("Failed");
                    return result;
                }
            }
        }

        internal Track NowPlaying()
        {
            var data = Call("playback/now-playing")["data"] as JObject;
            return Track.Read(data?["attributes"] as JObject ?? data?["nowPlaying"] as JObject ?? data);
        }

        internal Track Queue(string input, List<string> pending)
        {
            input = (input ?? "").Trim();
            if (input.Length == 0 || input.Length > 500 || input.Contains("\n") || input.Contains("\r"))
                throw new Notice("Usage");

            JObject song;
            if (Uri.TryCreate(input, UriKind.Absolute, out var link) && input.Contains("://"))
            {
                if (link.Scheme != "https" || !link.IsDefaultPort || link.UserInfo.Length != 0)
                    throw new Notice("Usage");
                if (link.Host == "music.apple.com")
                    song = AppleSong(link);
                else if (link.Host == "open.spotify.com")
                    song = SpotifySong(link);
                else
                    throw new Notice("Usage");
            }
            else
            {
                int split = input.LastIndexOf(" - ", StringComparison.Ordinal);
                if (split <= 0 || input.Contains("://")) throw new Notice("Usage");
                song = Search(input.Substring(0, split).Trim(), input.Substring(split + 3).Trim());
            }

            var id = (string)song?["id"];
            var track = Track.Read(song?["attributes"] as JObject);
            if (track == null || !Regex.IsMatch(id ?? "", @"\A[0-9]{1,20}\z") || (string)song["type"] != "songs")
                throw new Notice("NoMatch");

            Call("queue/add-next", new JObject { ["type"] = "songs", ["id"] = id });
            // Play Next inserts at the front. Move only the new entry past the
            // viewer tracks still waiting, never past the rest of the playlist.
            if (pending.Count > 0)
            {
                try
                {
                    PlaceAfterRequests(id, pending);
                }
                catch (Exception)
                {
                    // Cider already accepted the track. Retrying could duplicate it.
                    pending.Insert(0, id);
                    throw new Notice("OrderUnconfirmed");
                }
            }
            pending.Add(id);
            return track;
        }

        private void PlaceAfterRequests(string id, List<string> pending)
        {
            var position = (int?)Call("queue/position").SelectToken("data.position");
            if (!position.HasValue || position < -1) throw new Notice("Failed");
            int first = position.Value + 1;
            var waiting = new List<string>();
            using (var entries = Upcoming(position.Value, pending.Count + 1).GetEnumerator())
            {
                if (!entries.MoveNext() || entries.Current != id) throw new Notice("Failed");
                // Ignore requests that have played, been skipped or been removed.
                int cursor = 0;
                while (entries.MoveNext())
                {
                    int index = pending.IndexOf(entries.Current, cursor);
                    if (index < 0) break;
                    waiting.Add(entries.Current);
                    cursor = index + 1;
                }
            }
            pending.Clear();
            pending.AddRange(waiting);
            if (waiting.Count > 0)
                Call("queue/move", new JObject { ["from"] = first, ["to"] = first + waiting.Count });
        }

        private IEnumerable<string> Upcoming(int position, int count)
        {
            int offset = position + 1;
            while (count > 0)
            {
                int limit = Math.Min(200, count);
                var page = Call($"queue?offset={offset}&limit={limit}");
                var items = page.SelectToken("data.items") as JArray;
                if (items == null || (int?)page.SelectToken("data.position") != position ||
                    ((int?)page.SelectToken("meta.offset") ?? offset) != offset)
                    throw new Notice("Failed");
                foreach (var item in items) yield return (string)item.SelectToken("track.id");
                if (items.Count < limit) yield break;
                offset += items.Count;
                count -= items.Count;
            }
        }

        private JObject AppleSong(Uri link)
        {
            var match = Regex.Match(link.AbsolutePath, @"^/(?:[a-z]{2}/)?song/(?:[^/]+/)?([0-9]{1,20})/?$");
            if (Regex.IsMatch(link.AbsolutePath, @"^/(?:[a-z]{2}/)?album/(?:[^/]+/)?[0-9]+/?$"))
                match = Regex.Match(link.Query, @"[?&]i=([0-9]{1,20})(?:&|$)");
            if (!match.Success) throw new Notice("AppleLink");
            var id = match.Groups[1].Value;
            var result = Call("amapi/catalog/songs/" + id);
            var song = result.SelectToken("data.data[0]") as JObject;
            if ((string)song?["id"] != id) throw new Notice("NoMatch");
            return song;
        }

        private JObject Search(string title, string artist)
        {
            var wanted = Normalize(title);
            var by = NormalizeArtist(artist);
            if (wanted.Length == 0 || by.Length == 0) throw new Notice("Usage");
            var result = Call("amapi/search?types=songs&limit=25&term=" + Uri.EscapeDataString(title + " " + artist));
            var songs = result.SelectToken("data.results.songs.data") as JArray;
            if (songs != null)
            {
                foreach (var item in songs)
                {
                    var attributes = item["attributes"] as JObject;
                    if (Normalize((string)attributes?["name"]) == wanted &&
                        NormalizeArtist((string)attributes?["artistName"]) == by)
                        return item as JObject;
                }
            }
            throw new Notice("NoMatch");
        }

        private static string Normalize(string value) =>
            Regex.Replace((value ?? "").ToLowerInvariant().Normalize(), @"[^\p{L}\p{N}]+", " ").Trim();

        private static string NormalizeArtist(string value) =>
            Normalize(Regex.Replace(value ?? "", @"\s+(?:and|feat\.?|ft\.?)\s+", " ", RegexOptions.IgnoreCase));

        private JObject SpotifySong(Uri link)
        {
            var match = Regex.Match(link.AbsolutePath, @"^/(?:intl-[a-z]{2}/)?track/([a-zA-Z0-9]{22})/?$");
            if (!match.Success) throw new Notice("SpotifyLink");

            // Only fetch a canonical public track page. Never forward the Cider header or viewer query string.
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://open.spotify.com/track/" + match.Groups[1].Value))
            using (var response = http.SendAsync(request).GetAwaiter().GetResult())
            {
                if (!response.IsSuccessStatusCode) throw new Notice("SpotifyUnavailable");
                var html = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                var title = Metadata(html, "og:title");
                var artist = Metadata(html, "music:musician_description");
                var description = Metadata(html, "og:description");
                int split = description.IndexOf('\u00b7');
                // Spotify lists collaborators together in the first segment of the song description.
                if (split > 0 && (artist.Length == 0 || description.StartsWith(artist + ",", StringComparison.Ordinal)))
                    artist = description.Substring(0, split).Trim();
                if (title.Length == 0 || artist.Length == 0) throw new Notice("SpotifyUnavailable");
                return Search(title, artist);
            }
        }

        private static string Metadata(string html, string key)
        {
            var pattern = "<meta\\s+(?:property|name)=[\"']" + Regex.Escape(key) + "[\"']\\s+content=\"([^\"]*)\"";
            return WebUtility.HtmlDecode(Regex.Match(html, pattern, RegexOptions.IgnoreCase).Groups[1].Value).Trim();
        }
    }

    internal sealed class Track
    {
        internal string Title { get; private set; }
        internal string Artist { get; private set; }

        internal static Track Read(JObject data)
        {
            var title = (string)data?["name"];
            var artist = (string)data?["artistName"];
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
            return new Track { Title = title, Artist = artist };
        }
    }
}
