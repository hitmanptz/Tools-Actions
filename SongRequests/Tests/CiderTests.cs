using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SongRequests;
using Xunit;

public sealed class CiderTests : HttpMessageHandler
{
    private const string Song = """{"type":"songs","id":"123","attributes":{"name":"One More Time","artistName":"Daft Punk"}}""";
    private const string Link = "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC";
    private readonly Queue<(string path, string body, HttpStatusCode status)> responses = new();
    private readonly List<string> pending = new();
    private Cider Service(string token = "offline-test") => new Cider(token, new HttpClient(this, false));

    private void Expect(string path, string body, HttpStatusCode status = HttpStatusCode.OK) =>
        responses.Enqueue((path, body, status));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        var (path, body, status) = responses.Dequeue();
        if (path == Link)
        {
            Assert.Equal(Link, request.RequestUri.AbsoluteUri);
            Assert.False(request.Headers.Contains("apptoken"));
        }
        else
        {
            Assert.Equal("http://127.0.0.1:10767/api/v2/" + path, request.RequestUri.AbsoluteUri);
            Assert.Equal("offline-test", Assert.Single(request.Headers.GetValues("apptoken")));
        }
        if (path == "queue/add-next")
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            var payload = JObject.Parse(await request.Content.ReadAsStringAsync(cancellation));
            Assert.Equal("songs", (string)payload["type"]);
            Assert.Equal("123", (string)payload["id"]);
        }
        else Assert.Equal(HttpMethod.Get, request.Method);
        return new HttpResponseMessage(status) { Content = new StringContent(body) };
    }

    private void ExpectSearch() =>
        Expect("amapi/search?types=songs&limit=25&term=One%20More%20Time%20Daft%20Punk",
            "{\"data\":{\"results\":{\"songs\":{\"data\":[" + Song.Replace("Daft Punk", "Other") + "," + Song + "]}}}}");

    [Fact]
    public void SearchSkipsWrongArtistAndInsertsOnce()
    {
        ExpectSearch();
        Expect("queue/add-next", "");
        var track = Service().Queue("One More Time - Daft Punk", pending);
        Assert.Equal("One More Time", track.Title);
        Assert.Equal("Daft Punk", track.Artist);
        Assert.Empty(responses);
    }

    [Theory]
    [InlineData("https://music.apple.com/pt/album/discovery/999?l=en&i=123&ls=1")]
    [InlineData("https://music.apple.com/us/song/one-more-time/123")]
    [InlineData("https://music.apple.com/song/123")]
    public void AppleLinksVerifySongNotAlbum(string input)
    {
        Expect("amapi/catalog/songs/123", "{\"data\":{\"data\":[" + Song + "]}}");
        Expect("queue/add-next", "{\"data\":{}}");
        Service().Queue(input, pending);
        Assert.Empty(responses);
    }

    [Fact]
    public void SpotifyOnlyReceivesCanonicalLinkAndNoToken()
    {
        Expect(Link, """<meta property="og:title" content="One More Time"/><meta name="music:musician_description" content="Daft Punk"/>""");
        ExpectSearch();
        Expect("queue/add-next", "");
        Service().Queue(Link.Replace("/track/", "/intl-pt/track/") + "?si=unused", pending);
        Assert.Empty(responses);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Only title")]
    [InlineData("https://music.apple.com/us/album/discovery/999")]
    [InlineData("https://open.spotify.com/playlist/abc")]
    [InlineData("https://music.apple.com.example.com/song/123")]
    [InlineData("https://127.0.0.1:10767/api/v2/playback/play")]
    public void UnsupportedInputMakesNoRequest(string input) =>
        Assert.Throws<Cider.Notice>(() => Service().Queue(input, pending));

    [Fact]
    public void SpotifyWithoutArtistDoesNotQueue()
    {
        Expect(Link, """<meta property="og:title" content="One More Time"/>""");
        Assert.Throws<Cider.Notice>(() => Service().Queue(Link, pending));
    }

    [Fact]
    public void NoMatchDoesNotQueue()
    {
        Expect("amapi/search?types=songs&limit=25&term=One%20More%20Time%20Other",
            "{\"data\":{\"results\":{\"songs\":{\"data\":[" + Song + "]}}}}");
        Assert.Throws<Cider.Notice>(() => Service().Queue("One More Time - Other", pending));
    }

    [Fact]
    public void QueueDenialDoesNotExposeResponseOrRetry()
    {
        ExpectSearch();
        Expect("queue/add-next", "private error details", HttpStatusCode.Forbidden);
        var error = Assert.Throws<Cider.Notice>(() => Service().Queue("One More Time - Daft Punk", pending));
        Assert.DoesNotContain("private", error.Message);
        Assert.Empty(responses);
    }

    [Fact]
    public void NowPlayingReadsCurrentTrackAndHandlesIdle()
    {
        Expect("playback/now-playing", """{"data":{"name":"One More Time","artistName":"Daft Punk"}}""");
        Expect("playback/now-playing", """{"data":null}""");
        Expect("playback/now-playing", """{"data":{"name":"Incomplete"}}""");
        var cider = Service();
        Assert.Equal("One More Time", cider.NowPlaying().Title);
        Assert.Null(cider.NowPlaying());
        Assert.Null(cider.NowPlaying());
    }

    [Fact]
    public void MissingTokenMakesNoCiderRequest() =>
        Assert.Throws<Cider.Notice>(() => Service("").Queue("Title - Artist", pending));

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory();
    private string FilePath => Path.Combine(folder.FullName, "song_requests.json");

    protected override void Dispose(bool disposing)
    {
        if (disposing && folder.Exists) folder.Delete(true);
        base.Dispose(disposing);
    }

    private SongService CreateService() => new SongService(FilePath,
        value => value == "offline-test" ? "protected" : throw new InvalidOperationException(),
        value => value == "protected" ? "offline-test" : throw new InvalidOperationException(),
        message => throw new InvalidOperationException(message), new HttpClient(this, false));

    [Fact]
    public void ClosedRequestsDoNotContactCiderOrSpotifyButNowPlayingStillWorks()
    {
        var service = CreateService();
        var draft = Settings.Defaults();
        draft.Enabled = false;
        draft.Messages["Closed"] = "Closed, {user}";
        draft.Messages["NowPlaying"] = "{artist}: {title}";
        service.Save(draft, "offline-test", false);
        Assert.Equal("Closed, Alice", service.Request(Link, "Alice"));
        Assert.Equal("Closed, Bob", service.Status("Bob"));
        Expect("playback/now-playing", """{"data":{"name":"One More Time","artistName":"Daft Punk"}}""");
        Assert.Equal("Daft Punk: One More Time", service.NowPlaying("Bob", out var title, out var artist));
        Assert.Equal("One More Time", title);
        Assert.Equal("Daft Punk", artist);
        Assert.Empty(responses);
    }

    [Fact]
    public void SettingsRoundTripRetainsProtectedTokenUntilExplicitRemoval()
    {
        var service = CreateService();
        var draft = Settings.Defaults();
        Assert.Equal(draft.Messages["NotConfigured"], service.Status("Alice"));
        service.Save(draft, "offline-test", false);
        var edited = Settings.Defaults();
        edited.Messages["Queued"] = "{user}: {artist} / {title}";
        service.Save(edited, "", false);
        Assert.DoesNotContain("offline-test", File.ReadAllText(FilePath));
        service = CreateService();
        Assert.Equal(edited.Messages["Open"], service.Status("Bob"));
        ExpectSearch();
        Expect("queue/add-next", "");
        Assert.Equal("Alice: Daft Punk / One More Time", service.Request("One More Time - Daft Punk", "Alice"));
        service.Save(Settings.Defaults(), "", true);
        Assert.Null(Settings.Load(FilePath).ProtectedToken);
    }

    [Fact]
    public void InvalidTemplateDoesNotOverwriteSavedChangesAndEmptyReplyIsSilent()
    {
        var service = CreateService();
        var draft = Settings.Defaults();
        draft.Messages["Usage"] = "";
        service.Save(draft, "offline-test", false);
        var invalid = Settings.Defaults();
        invalid.Messages["Usage"] = "{title}";
        Assert.Throws<InvalidDataException>(() => service.Save(invalid, "", false));
        Assert.Equal("", CreateService().Request("", "Alice"));
    }
}
