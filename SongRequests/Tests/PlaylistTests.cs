using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SongRequests;
using Xunit;

public sealed class PlaylistTests : HttpMessageHandler
{
    private readonly List<string> tracks = new() { "played", "current", "playlist1", "playlist2" };
    private int position = 1;
    private bool rejectMove;
    private int staleReads;
    private bool libraryIds;
    private bool insertAfterFirst;
    private int moves;
    private readonly List<string> errors = new();
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory();
    private readonly SongService service;

    public PlaylistTests()
    {
        service = new SongService(Path.Combine(folder.FullName, "settings.json"),
            _ => "protected", _ => "test", errors.Add, new HttpClient(this, false));
        service.Save(Settings.Defaults(), "test", false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && folder.Exists) folder.Delete(true);
        base.Dispose(disposing);
    }

    private string Request(int id) => service.Request($"https://music.apple.com/us/song/{id}", "Viewer");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        var uri = request.RequestUri;
        var body = request.Content == null ? null : JObject.Parse(await request.Content.ReadAsStringAsync(cancellation));
        object data = new { };
        switch (uri.AbsolutePath)
        {
            case "/api/v2/queue/add-next":
                tracks.Insert(position + (insertAfterFirst ? 2 : 1), (string)body["id"]);
                break;
            case "/api/v2/queue/position":
                data = new { position, total = tracks.Count };
                break;
            case "/api/v2/queue":
                var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
                int skip = staleReads > 0 ? 1 : 0;
                staleReads -= skip;
                var entries = tracks.Skip(int.Parse(query["offset"]) + skip).Take(int.Parse(query["limit"]));
                data = new { position, items = entries.Select(id => new
                {
                    track = new
                    {
                        id = libraryIds ? "i.library-" + id : id,
                        attributes = libraryIds ? new { playParams = new { catalogId = id } } : null
                    }
                }) };
                break;
            case "/api/v2/queue/move":
                moves++;
                if (rejectMove) return new HttpResponseMessage(HttpStatusCode.Conflict);
                int from = (int)body["from"];
                string item = tracks[from];
                tracks.RemoveAt(from);
                tracks.Insert((int)body["to"], item);
                break;
            default:
                Assert.StartsWith("/api/v2/amapi/catalog/songs/", uri.AbsolutePath);
                var song = new { id = uri.Segments.Last(), type = "songs", attributes = new { name = "Title", artistName = "Artist" } };
                data = new { data = new[] { song } };
                break;
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JObject.FromObject(new { data }).ToString()) };
    }

    [Fact]
    public void RequestsStayInArrivalOrderBetweenCurrentSongAndRemainingPlaylist()
    {
        Request(101);
        Request(102);
        Request(103);
        Assert.Equal(new[] { "played", "current", "101", "102", "103", "playlist1", "playlist2" }, tracks);
        position++;
        tracks.Remove("102");
        Request(104);
        Assert.Equal(new[] { "played", "current", "101", "103", "104", "playlist1", "playlist2" }, tracks);
        position = tracks.IndexOf("playlist1");
        Request(105);
        Assert.Equal(new[] { "105", "playlist2" }, tracks.Skip(position + 1));
        Assert.Empty(errors);
    }

    [Fact]
    public void DuplicateRequestsAreSeparateEntriesAndOldPlaylistDoesNotReserveSlots()
    {
        Request(101);
        Request(101);
        Request(102);
        Assert.Equal(new[] { "101", "101", "102", "playlist1", "playlist2" }, tracks.Skip(2));
        tracks.RemoveRange(2, 3);
        Request(103);
        Assert.Equal(new[] { "103", "playlist1", "playlist2" }, tracks.Skip(2));
        Assert.Empty(errors);
    }

    [Fact]
    public void DelayedQueueUpdateOnlyRetriesReads()
    {
        Request(101);
        staleReads = 2;
        Request(102);
        Assert.Equal(new[] { "101", "102", "playlist1", "playlist2" }, tracks.Skip(2));
        Assert.Equal(1, moves);
        Assert.Empty(errors);
    }

    [Fact]
    public void QueueLibraryIdsMatchAppleCatalogIds()
    {
        libraryIds = true;
        Request(101);
        Request(102);
        Request(103);
        Assert.Equal(new[] { "101", "102", "103", "playlist1", "playlist2" }, tracks.Skip(2));
        Assert.Empty(errors);
    }

    [Fact]
    public void AlreadyOrderedRequestsNeedNoMove()
    {
        Request(101);
        insertAfterFirst = true;
        Request(102);
        Assert.Equal(new[] { "101", "102", "playlist1", "playlist2" }, tracks.Skip(2));
        Assert.Equal(0, moves);
        Assert.Empty(errors);
    }

    [Fact]
    public void RejectedMoveReportsPartialSuccessWithoutSubmittingAgain()
    {
        Request(101);
        rejectMove = true;
        Assert.Equal(Settings.Defaults().Messages["OrderUnconfirmed"], Request(102));
        Assert.Equal(new[] { "102", "101", "playlist1", "playlist2" }, tracks.Skip(2));
        Assert.Equal(1, moves);
        Assert.Contains("queue/move HTTP 409", Assert.Single(errors));
    }
}
