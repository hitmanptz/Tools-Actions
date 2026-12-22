# Install Tools-Actions

You'll need Streamer.bot 1.0 or later on Windows with .NET Framework 4.8.1. Connect the broadcaster accounts you want to use in Streamer.bot. For Kick, use a Streamer.bot version with Kick support.

## Ad Notifications (standalone action)

Download `ad-notifications.sb` from the [latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest) or [the repository](AdNotification/ad-notifications.sb) using **Download raw file**. With Twitch connected, click **Import** in Streamer.bot, drag in the file and click **Import** again. The **Ad Start / End** action is ready to use.

If this is the only action you want, **you're done**. No DLLs or references are needed. See [Ad Notifications](AdNotification/README.md) to customize the messages.

## 1. Download your windowed tools

Open the **[latest GitHub release](https://github.com/hitmanptz/Tools-Actions/releases/latest)** and expand **Assets**. The files are ready to use. Ignore the **Source code** archives. You don't need Visual Studio, an SDK or a terminal.

First download **[StreamToolsHost.dll](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/StreamToolsHost.dll)**. All windowed tools share one copy.

Then download **both files** in each row that applies to you:

| I want to install... | Tool DLL | Action import |
| --- | --- | --- |
| Advanced Timers | [AdvancedTimers.dll](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/AdvancedTimers.dll) | [advanced-timers.sb](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/advanced-timers.sb) |
| [Duel Game](https://hitmanptz.github.io/Tools-Actions/#duel-install) | `DuelGame.dll` | `duel-game.sb` |
| [Song Requests for Cider](SongRequests/README.md) | `SongRequests.dll` | `song-requests.sb` |
| Raid Helper without StreamTools | [RaidHelper.dll](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/RaidHelper.dll) | [raid-helper-full.sb](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/raid-helper-full.sb) |
| Raid Helper with StreamTools already installed | [RaidHelper.dll](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/RaidHelper.dll) | [raid-helper.sb](https://github.com/hitmanptz/Tools-Actions/releases/latest/download/raid-helper.sb) |

**Duel Game:** Choose a release that lists both Duel Game files and the shared host. The `.sb` file alone won't work. Disable any old actions handling `!duel`, `!accept` or `!reject` before importing.

**Choose only one Raid Helper import.** `StreamToolsHost.dll` is not `StreamTools.dll`. If you're installing these tools for the first time and don't have the separate [StreamTools](https://github.com/hitmanptz/StreamerBot-StreamTools) application, choose `raid-helper-full.sb`. It includes the two actions that record raids. If you already have StreamTools, keep its raid recording actions enabled and choose `raid-helper.sb` instead.

## 2. Copy the DLLs

1. Exit Streamer.bot completely.
2. Open the folder containing `Streamer.bot.exe`. Open the `dlls` folder inside it, or create it if it doesn't exist.
3. Copy the downloaded `.dll` files into `dlls`. Leave the `.sb` files in Downloads for the import step.
4. If Windows blocks a trusted release DLL, right-click the file, choose **Properties**, check **Unblock** if shown and click **Apply**.

With all four tools installed, the folder should contain at least:

```text
Streamer.bot/
├── Streamer.bot.exe
└── dlls/
    ├── StreamToolsHost.dll
    ├── AdvancedTimers.dll
    ├── DuelGame.dll
    ├── RaidHelper.dll
    └── SongRequests.dll
```

## 3. Add references and import actions

1. Start Streamer.bot. Go to **Settings → C# Compile Settings → Common References**.
2. Add `StreamToolsHost.dll` and each tool DLL from the `dlls` folder. Don't add the copies in Downloads.
3. For Song Requests, disable older `!song`, `!sr` or `!srstatus` handlers before importing the combined package.
4. Click **Import** in the top toolbar. Drag one `.sb` file into the import window, review the actions, then click **Import**. Repeat for each tool.

The imports already contain the code and triggers. You don't need to paste C# or add triggers manually.

## 4. Open your tools

| Tool | Action to run | What to expect |
| --- | --- | --- |
| Advanced Timers | **Advanced Timers - Open** | Click **+ New timer** to get started. Keep exactly one **Advanced Timers - Runtime** action enabled. It runs even when you close the editor. |
| Duel Game | **Duel Game - Settings** | Check **Enable duels**, set the timeout and messages, then click **Save settings**. [Verify the four actions and three Twitch commands](https://hitmanptz.github.io/Tools-Actions/#duel-check). |
| Song Requests | **Song Requests - Settings** | Paste a [Cider token](SongRequests/README.md) with Playback, Library and Queue access, enable requests and save. |
| Raid Helper | **Raid Helper** | The **Following** tab opens. Select a live channel to enable **Start raid**. If you imported the full package, keep **Incoming Raid** and **Raid Ended** enabled. |

You can bind any opening action to a hotkey or Stream Deck button. **Don't click Start raid just to test the window**: it starts a real Twitch raid without a second confirmation.

## Updates and troubleshooting

- **Updating:** Back up your [data files](https://hitmanptz.github.io/Tools-Actions/#files) and export your actions. Close Streamer.bot, replace the host and installed tool DLLs with files from the same release, then restart. Review the release notes and update changed actions without creating duplicates.
- **Missing DLL or compile error:** Check that Common References point to the correct `dlls` folder, check for blocked files and restart Streamer.bot.
- **Timers show Offline:** Wait for a real Present Viewers or live event. Simulated events are ignored.
- **Missing Twitch channels or raids:** Check the [Twitch permissions](https://hitmanptz.github.io/Tools-Actions/#raids) and the history source shown in Raid Helper. Standalone recording starts with the first real raid; it doesn't recover earlier raids.

See the [full documentation](https://hitmanptz.github.io/Tools-Actions/) or [report an issue](https://github.com/hitmanptz/Tools-Actions/issues).
