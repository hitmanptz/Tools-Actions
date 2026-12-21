# Duel Game

A Twitch chat game for Streamer.bot. Viewers challenge each other, accept a
50/50 draw or decline. Several pairs can play at once, but a player can only be
in one pending challenge. A new challenge can't replace someone else's invitation.

## Install

Follow the [step-by-step Duel Game installation guide](https://hitmanptz.github.io/Tools-Actions/#duel-install) for the full setup and import checklist.

1. Use `StreamToolsHost.dll`, `DuelGame.dll` and `duel-game.sb` from the same
   [release](https://github.com/hitmanptz/Tools-Actions/releases/latest). Look under **Assets** for all three files.
2. Follow the [DLL and Common References setup](../INSTALL.md). Connect Twitch.
3. Disable any old handlers for `!duel`, `!accept` and `!reject` to avoid duplicate
   replies. Import `duel-game.sb` once and check that the three commands are
   enabled for Twitch chat.
4. Run **Duel Game - Settings** to customize the game. The window can stay closed
   during play. No additional timer or startup action is required.

To check the installation without recording a win, have one viewer challenge
another and ask the invited viewer to type `!reject` in Twitch chat.

## Playing

| Command | Who uses it | Result |
| --- | --- | --- |
| `!duel @bob` | Challenger | Invites Bob for 120 seconds by default. The `@` is optional. |
| `!accept` | Bob | Resolves the duel once, adds a win and announces the result. |
| `!reject` | Bob | Ends the challenge without changing either player's wins. |

Use Twitch login names, matched case-insensitively. The game checks the name
format, not whether the target exists or is in chat. An unanswered invitation
expires automatically. Restarting Streamer.bot or recompiling the runtime clears
pending invitations, not wins.

## Settings and message templates

**Save settings** applies changes immediately and writes `Data\duel_game.json`.
The timeout (1–3600 seconds) applies to new invitations. Disabling duels clears
pending invitations. Choose the sending account and whether to allow fallback.
**Restore defaults** loads the bundled [templates](Defaults.json) into the
editor; save to apply them. The defaults are inside the DLL, not a separate download.

Use the numbered placeholders shown in the editor. Leave a message blank to
silence it. Use `{{` and `}}` for literal braces.

| Message | `{0}` | `{1}` | `{2}` |
| --- | --- | --- | --- |
| Challenge sent | Challenger | Target | Timeout in seconds |
| Duel result | Winner | Loser | Winner's total wins over this loser |
| Challenge declined | Rejecter | Challenger | |
| Target busy or challenge expired | Challenger | Target | |
| All other replies | Command sender | | |

For example: `@{1}, @{0} challenges you! You have {2}s to !accept or !reject.`
Changing the wording does not rename commands. Configure aliases, permissions
and cooldowns in Streamer.bot's Commands settings.

Wins use the existing persisted Streamer.bot global variables
`duel_<winner>_vs_<loser>` in lowercase. `duel_alice_vs_bob` and
`duel_bob_vs_alice` are separate counters. Existing totals are reused when
the login names match the old keys.

## Manual setup instead of importing

To build locally, run `dotnet build DuelGame/DuelGame.csproj -c Release` and
use the DLLs in `DuelGame/bin/Release/net481/`. You can import
[actions/duel-game.sb](actions/duel-game.sb) or create the actions below, not both.

Create **Duel Game - Settings** with **Core > C# > Execute C# Code**, name it
`Duel Game`, use [CPHInline.cs](CPHInline.cs), enable **Precompile on Application
Start**, compile and save. `Execute()` opens the settings window. Add three
Twitch Message commands, using **Start** matching for `!duel` so it accepts a target.
For each command, create a **Command Triggered** action with one **Execute C#
Method** step targeting that same named code:

| Action | Command | Method |
| --- | --- | --- |
| Duel Game - Challenge | `!duel` | `Challenge` |
| Duel Game - Accept | `!accept` | `Accept` |
| Duel Game - Reject | `!reject` | `Reject` |

Do not paste the adapter into three separate actions. All methods share one
session. Run `dotnet test DuelGame/Tests/DuelGame.Tests.csproj` to test offline.
