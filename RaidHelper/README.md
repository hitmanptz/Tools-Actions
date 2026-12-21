# Raid Helper

Choose a live Twitch channel and start a raid from Streamer.bot. Raid Helper
uses the connected broadcaster account, not the chat bot account.

## Install

1. Download `StreamToolsHost.dll`, `RaidHelper.dll` and **one** action import
   from the [latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest).
   Choose `raid-helper-full.sb` for standalone recording or `raid-helper.sb`
   if you already have the separate StreamTools product.
2. With Streamer.bot closed, put `RaidHelper.dll` and one shared copy of
   `StreamToolsHost.dll` in `<Streamer.bot>\dlls\`. See the [installation guide](../INSTALL.md).
3. Start Streamer.bot and add both DLLs to **Settings > C# Compile Settings >
   Common References**. Connect Twitch with access to followed channels
   (`user:read:follows`), followers
   (`moderator:read:followers`) and permission to start raids (`channel:manage:raids`).
4. Click **Import**, drag in the downloaded `.sb` file and click **Import**.
   Run **Raid Helper** manually or bind it to a hotkey.

## Raid history

**With StreamTools:** Keep its incoming and outgoing raid actions enabled.
Raid Helper detects `StreamTools.dll` in `dlls`, the application directory or
the loaded assemblies. It reads `Data\raid_history.json` without modifying it.
If the file doesn't exist yet, counts start at zero. The recording methods
do nothing in this mode, even if called by an existing action.

**Without StreamTools:** The full import includes these two actions. Both use
**Core > C# > Execute C# Method** targeting the named code in **Raid Helper**.
Don't create duplicates.

| Action | Twitch trigger | Method |
| --- | --- | --- |
| Incoming Raid | Twitch > Raid > Raid (leave Min and Max empty) | `RecordIncomingRaid` |
| Raid Ended | Twitch > Raid > Raid Send | `RecordOutgoingRaid` |

Use **Raid Send**, not **Raid Start**, to count completed raids rather than
attempts. A real event creates `Data\raid_helper_history.json`. Test and shared
chat guest events are ignored. The two files are independent and never merged.

## Use

- **Following** opens by default and shows channels you follow, live first,
  with counts of raids sent and received.
- **Followers** shows accounts that follow your channel, live first.
- **Past raiders** shows accounts that have raided you and are not current
  followers. Counts in both views use Twitch IDs. **Sent** means you raided
  them; **Received** means they raided you.
- Type at least two characters and pause for 400 ms for up to eight live
  suggestions. Click one or use the arrow keys and **Enter** to select it
  without starting a raid. **Esc** dismisses suggestions.
- Press **Enter** without a highlighted suggestion or click **Search live** to
  see up to 100 live Twitch results. Your own channel is excluded.
- **Refresh** reloads the current list or repeats the search. Live status is a
  snapshot. Large channels may take longer because Twitch limits requests to
  100 followers or stream IDs at a time.
- Select a live row and click **Start raid**, or right-click the row and choose
  **Raid**. Both commands recheck live status and immediately start a real
  raid through Streamer.bot. The window closes on success.

Run `dotnet test RaidHelper/Tests/RaidHelper.Tests.csproj` with .NET 10 to
exercise the history and Twitch logic without contacting Twitch or starting raids.
