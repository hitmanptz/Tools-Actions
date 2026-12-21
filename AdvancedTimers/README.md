# Advanced Timers

An independent minute scheduler hosted inside Streamer.bot. It does not need a
Streamer.bot timed action, a separate bot account, or an open editor.

## Install

1. From the repository root, run `dotnet build AdvancedTimers/AdvancedTimers.csproj -c Release`.
2. Copy `AdvancedTimers.dll` and one shared copy of `StreamToolsHost.dll` from
   `AdvancedTimers/bin/Release/net481` into `<Streamer.bot>\dlls\`. Use
   Streamer.bot's existing Newtonsoft.Json 13 assembly. Do not replace its files.
3. In **Settings > C# Compile Settings > Common References**, add both tool and
   host DLLs. Use a Streamer.bot version with Kick support.
4. In Streamer.bot, click **Import**, drag [advanced-timers.sb](actions/advanced-timers.sb)
   into the import window, then click **Import**. This adds **Advanced Timers - Runtime**
   with all 12 triggers and **Advanced Timers - Open**.
5. Run **Advanced Timers - Open** to manage your timers.

### Manual setup (instead of importing)

Skip this section if you imported the actions. Creating a second runtime would
start another scheduler.

1. Create **one** action named `Advanced Timers - Runtime`. Add **Core > C# >
   Execute C# Code**, use `CPHInline.cs` as its source, give it a name, and
   enable **Precompile on Application Start**. Compile and save. `Init()` starts
   the scheduler and `Dispose()` stops it. Do not duplicate this sub-action.
2. Add the following triggers to that same action for each service you use:

| Service | Chat activity | Live status | Immediate transitions |
| --- | --- | --- | --- |
| Twitch | Chat Message | Present Viewers | Stream Online / Stream Offline |
| Kick | Chat Message | Present Viewers | Stream Online / Stream Offline |
| YouTube | Message | Present Viewers | Broadcast Started / Broadcast Ended |

3. Create a separate **Advanced Timers - Open** action with **Core > C# >
   Execute C# Method**. Select the runtime code and its `Open` method. Run this
   action to manage timers or bind it to a hotkey. No timer trigger is needed.

Present Viewers supplies `isLive`, including when Streamer.bot starts midstream.
Each service starts offline until a live event arrives. Configure the immediate
transitions too, so the scheduler does not have to wait for the next viewer tick.
Simulated events are ignored. Settings are stored in `Data\advanced_timers.json`.

## Scheduling and delivery

- Intervals are minutes within each UTC hour, not elapsed time from creation.
  For example, 15 minutes means `:00`, `:15`, `:30`, `:45`. At `:00` the old
  queue expires. Missed minutes are not replayed.
- One timer is dispatched per minute. Simultaneous slots queue shortest interval
  first, then in list order. If demand exceeds 60 slots per hour, some occurrences
  will be coalesced or expire. Editing or disabling a timer cancels its pending slot.
- The global minimum defaults to two viewer messages, including before the first
  send. Zero disables it. Counts are separate per service. Direct sends and
  observed internal/bot chat messages reset the corresponding count. Other
  actions' messages can only reset it if their chat event reaches the runtime.
  A bypass skips the minimum, not the live check. Quiet services can catch up
  in a later minute without repeating a post on another service.
- **Message** posts plain text to eligible services. **Announcement** uses the
  Twitch broadcaster and regular chat elsewhere. YouTube targets the latest
  monitored broadcast; use one monitored live broadcast at a time.
- **Action** queues one enabled action by ID with `CPH.RunActionById`, never
  a separate timer message. `%timerPlatforms%` contains the eligible services
  (e.g. `Twitch, Kick`). **The action must check that argument** before sending
  to each service. The timer cannot restrict a hard-coded send inside an action.
  Avoid targeting the runtime or editor itself.
- The editor checks the saved `Data\actions.json` read-only for enabled message
  or announcement steps. Warnings are advisory: scripts, chained actions, unsaved
  changes and conditional branches cannot be verified reliably. Deleted or disabled
  actions are skipped and logged at dispatch.

## Verification

Run `dotnet test AdvancedTimers/Tests/AdvancedTimers.Tests.csproj` with .NET 10
for the portable scheduling, delivery and storage tests.

On Windows, open the editor twice and confirm one window is focused. In a test
channel, verify that a real Present Viewers event changes the service to Live.
Create two one-minute timers, one with the minimum bypassed. Close the editor
and confirm the bypass continues to run while the other waits for chat. Check
that a log-only action raises a warning, runs once with the expected
`%timerPlatforms%`, and does not post a timer message. Disable the timers
and reopen the editor to verify saved state.
