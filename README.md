# Tools-Actions

**Tools-Actions** is a collection of tools and actions that run directly inside [Streamer.bot](https://streamer.bot/). Schedule chat messages, announce Twitch ad breaks or find a channel to raid without running another app.

The windowed tools share one copy of **StreamToolsHost**. Standalone actions need only a Streamer.bot import.

**[Download the latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest)** · [Installation guide](INSTALL.md) · [Documentation](https://hitmanptz.github.io/Tools-Actions/)

---

## Included Tools

- **[Advanced Timers](https://hitmanptz.github.io/Tools-Actions/#timers)** – Schedule messages on Twitch, Kick and YouTube. Wait for viewer activity between posts, bypass the minimum for individual timers, send Twitch announcements or run an existing Streamer.bot action. Timers keep running when you close the editor.
- **[Raid Helper](https://hitmanptz.github.io/Tools-Actions/#raids)** – Browse channels you follow, your followers and past raiders. Search live Twitch channels, compare raids sent and received, and start a raid. Use your existing [StreamTools](https://github.com/hitmanptz/StreamerBot-StreamTools) history or track raids independently.
- **[Duel Game](https://hitmanptz.github.io/Tools-Actions/#duel-game)** – Challenge a Twitch viewer with `!duel @user`, respond with `!accept` or `!reject` and track head-to-head wins. [Install Duel Game](https://hitmanptz.github.io/Tools-Actions/#duel-install) to customize the chat messages and timeout.
- **[Song Requests for Cider](SongRequests/README.md)** – Queue tracks with `!sr`, check the current song with `!song` or check whether requests are open with `!srstatus`. Manage the Cider token, request switch and replies in one window.

---

## Standalone Actions

- **[Ad Notifications](AdNotification/README.md)** – Announce a Twitch ad break in chat, wait for its reported duration and welcome viewers back. [Import the action](https://hitmanptz.github.io/Tools-Actions/#ad-notifications) without installing any DLLs.

---

## Installation

For windowed tools, get the files under **Assets** on the [latest release page](https://github.com/hitmanptz/Tools-Actions/releases/latest). No coding, source download or build required.

1. Download `StreamToolsHost.dll` once, plus the `.dll` and `.sb` files for each tool you want.
2. Close Streamer.bot and copy the DLLs into its `dlls` folder.
3. Restart Streamer.bot, add the DLLs to **Settings → C# Compile Settings → Common References**, then use **Import** for the `.sb` files.

**[Follow the step-by-step installation guide](INSTALL.md)** to choose the right Raid Helper import and open your tools.

---

## Documentation

Find setup instructions, examples, troubleshooting and a guide to building your own tools with StreamToolsHost.

👉 **[Tools-Actions Documentation](https://hitmanptz.github.io/Tools-Actions/)**

---

## Support & Updates

Follow project updates or support development on [Ko-fi](https://ko-fi.com/hitmanptz).

---

## Issues & Feature Requests

Found a bug or have an idea for another tool? Open a [GitHub issue](https://github.com/hitmanptz/Tools-Actions/issues). For bugs, include the tool name, release version, Streamer.bot version and steps to reproduce the problem.

---

## Contributing

New modules, fixes and documentation improvements are welcome. Read [CONTRIBUTE.md](CONTRIBUTE.md) for project conventions and testing, or follow the [custom module tutorial](https://hitmanptz.github.io/Tools-Actions/#create).

---

## Credits

- **nate1280** – Creator of [Streamer.bot](https://streamer.bot/).
- **HitmanptZ** – [StreamTools](https://github.com/hitmanptz/StreamerBot-StreamTools), the source of the shared theme and documentation styling.

The adapted [window theme](StreamToolsHost/LICENSE.StreamTools) and [documentation theme](docs/assets/LICENSE.StreamTools.txt) retain their original MIT notices.
