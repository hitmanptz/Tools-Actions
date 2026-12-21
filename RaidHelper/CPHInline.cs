using System;
using System.Globalization;
using RaidHelper;

public class CPHInline
{
    public bool Execute()
    {
        try
        {
            var broadcaster = CPH.TwitchGetBroadcaster();
            RaidTool.Open(broadcaster?.UserId, () => CPH.TwitchClientId, () => CPH.TwitchOAuthToken,
                id => CPH.TwitchGetBroadcaster()?.UserId == broadcaster.UserId && CPH.TwitchStartRaidById(id),
                message => CPH.LogError("[Raid Helper] " + message));
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError("[Raid Helper] " + ex.Message);
            return false;
        }
    }

    public bool RecordIncomingRaid() => Record(false);
    public bool RecordOutgoingRaid() => Record(true);

    private bool Record(bool outgoing)
    {
        try
        {
            RaidTool.Record(outgoing, key => CPH.TryGetArg<object>(key, out var value)
                ? Convert.ToString(value, CultureInfo.InvariantCulture) : "");
            return true;
        }
        catch (Exception ex)
        {
            CPH.LogError("[Raid Helper] Could not record raid: " + ex.Message);
            return false;
        }
    }
}
