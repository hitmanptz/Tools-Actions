# Ad Notifications

Let Twitch chat know when an ad break starts, how long it will last and when to expect the stream back. This is a standalone Streamer.bot action. It doesn't start ads or require any DLLs, C# code or timers.

## Install

1. Download `ad-notifications.sb` from the [latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest). If it isn't listed under **Assets**, open [ad-notifications.sb](ad-notifications.sb) and click **Download raw file**.
2. With your Twitch broadcaster connected in Streamer.bot, click **Import**, drag in the `.sb` file and click **Import** again.
3. Open **Actions & Queues → Actions → Ad Notifications → Ad Start / End**. The action and its **Twitch → Ads → Ad Run** trigger are already enabled.

![Ad Start / End in Streamer.bot with the Ad Run trigger and two Twitch messages separated by a delay](../docs/assets/ad-notifications.png)

## How it works

When Twitch reports an [Ad Run](https://docs.streamer.bot/api/triggers/twitch/ads/ad-run), the action runs three sub-actions in order:

| Step | Sub-action | Example for a 90-second break |
| --- | --- | --- |
| 1 | Twitch Message | Announces the break. `%adLength%s` appears as `90s` in chat. |
| 2 | Delay | Waits `%adLengthMs%` milliseconds, or `90000` in this example. |
| 3 | Twitch Message | Welcomes viewers back when the delay finishes. |

The second message uses the duration Twitch reported at the start. There is no separate end trigger. Both messages use the bot account with the broadcaster as fallback.

## Customize the messages

Double-click either **Twitch Message** sub-action to change its wording. For example:

- **Start:** `Ad break! Back in %adLength% seconds.`
- **End:** `We're back! Thanks for sticking around.`

Keep `%adLengthMs%` in the **Delay**. Using `%adLength%` there would turn a 90-second wait into just 90 milliseconds.
