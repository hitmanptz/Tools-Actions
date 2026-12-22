using System;
using SongRequests;

public class CPHInline
{
    private SongService service;

    public void Init()
    {
        service = new SongService(message => CPH.LogError("[Song Requests] " + message));
    }

    public bool Execute()
    {
        service.Open();
        return true;
    }

    public bool Request()
    {
        var reply = service.Request(Arg("rawInput"), Arg("user"));
        CPH.SetArgument("songRequestMessage", reply);
        return Send(reply);
    }

    public bool Status() => Send(service.Status(Arg("user")));

    public bool NowPlaying()
    {
        var reply = service.NowPlaying(Arg("user"), out var title, out var artist);
        if (title == null) return true;
        CPH.SetArgument("songName", title);
        CPH.SetArgument("artistName", artist);
        CPH.SetArgument("songMessage", reply);
        return Send(reply);
    }

    private string Arg(string key) => CPH.TryGetArg<string>(key, out var value) ? value : "";

    private bool Send(string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) CPH.SendMessage(text, true, true);
        return true;
    }
}
