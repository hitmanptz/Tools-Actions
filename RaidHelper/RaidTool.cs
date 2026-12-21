using System;
using ToolsActions.Hosting;

namespace RaidHelper
{
    public static class RaidTool
    {
        private static readonly RaidHistory History = new RaidHistory(AppDomain.CurrentDomain.BaseDirectory);

        public static void Open(string broadcasterId, Func<string> clientId, Func<string> accessToken,
            Func<string, bool> startRaid, Action<string> logError)
        {
            if (string.IsNullOrWhiteSpace(broadcasterId))
                throw new InvalidOperationException("Connect your Twitch broadcaster account first.");
            WindowHost.OpenWindow("raid-helper", () =>
            {
                var twitch = new TwitchClient(broadcasterId,
                    (path, cancel) => TwitchClient.Fetch(path, clientId(), accessToken(), cancel), startRaid);
                return new RaidWindow(twitch, History);
            }, logError);
        }

        public static void Record(bool outgoing, Func<string, string> argument) =>
            History.Record(outgoing, argument, DateTimeOffset.UtcNow);
    }
}
