using System;
using System.Collections.Generic;
using AdvancedTimers;

public class CPHInline
{
    private TimerService timers;

    public void Init()
    {
        timers = new TimerService(Actions, Send, Run, message => CPH.LogError("[Advanced Timers] " + message));
    }

    public void Dispose() => timers?.Dispose();

    public bool Execute()
    {
        if (Flag("isTest")) return true;
        var source = CPH.GetSource().ToString();
        if (!Enum.TryParse(source, true, out Service platform) || platform == Service.None)
            return Open();

        switch (CPH.GetEventType().ToString())
        {
            case "TwitchPresentViewers":
            case "KickPresentViewers":
            case "YouTubePresentViewers":
                if (CPH.TryGetArg<bool>("isLive", out var live)) timers.SetLive(platform, live);
                break;
            case "TwitchStreamOnline":
            case "KickStreamOnline":
            case "YouTubeBroadcastStarted":
                timers.SetLive(platform, true);
                break;
            case "TwitchStreamOffline":
            case "KickStreamOffline":
            case "YouTubeBroadcastEnded":
                timers.SetLive(platform, false);
                break;
            case "TwitchChatMessage":
            case "KickChatMessage":
            case "YouTubeMessage":
                if (Flag("isFromSharedChatGuest")) break;
                string user = Arg("userId");
                if (Flag("isInternal") || (user != "" && user == BotId(platform)))
                    timers.Chat(platform, true);
                else if (user != "" && user != Arg("broadcastUserId") && !Flag("isBroadcaster") && !Flag("isBot"))
                    timers.Chat(platform, false);
                break;
        }
        return true;
    }

    public bool Open()
    {
        timers.Open();
        return true;
    }

    private string Arg(string key) => CPH.TryGetArg<object>(key, out var value) ? Convert.ToString(value) : "";
    private bool Flag(string key) => CPH.TryGetArg<bool>(key, out var value) && value;

    private string BotId(Service service)
    {
        switch (service)
        {
            case Service.Twitch: return CPH.TwitchGetBot()?.UserId;
            case Service.Kick: return Convert.ToString(CPH.KickGetBot()?.UserId);
            case Service.YouTube: return CPH.YouTubeGetBot()?.UserId;
            default: return null;
        }
    }

    private List<ActionChoice> Actions()
    {
        var list = new List<ActionChoice>();
        foreach (var action in CPH.GetActions())
            if (action.Enabled)
                list.Add(new ActionChoice { Id = action.Id, Name = string.IsNullOrEmpty(action.Group)
                    ? action.Name : action.Group + " / " + action.Name });
        return list;
    }

    private bool Run(Guid id, Service targets)
    {
        CPH.SetArgument("timerPlatforms", targets.ToString());
        return CPH.RunActionById(id.ToString(), false);
    }

    private void Send(Service platform, string text, bool announce)
    {
        switch (platform)
        {
            case Service.Twitch:
                if (announce) CPH.TwitchAnnounce(text, false, "default", false);
                else CPH.SendMessage(text, true, true);
                break;
            case Service.Kick: CPH.SendKickMessage(text, true, true); break;
            case Service.YouTube: CPH.SendYouTubeMessageToLatestMonitored(text, true, true); break;
        }
    }
}
