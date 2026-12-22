# Song Requests for Cider

`!sr` places viewer requests **after the current track and before the rest of
the playlist**, in the order viewers requested them. It doesn't interrupt
playback, clear the queue or start playback. `!song` only
reports the current title and artist. `!srstatus` tells viewers whether
requests are open. All three commands share one DLL and settings window.

## Install

1. Run [Cider](https://cider.sh/) on the same PC as Streamer.bot. Sign in to
   Apple Music. Use a Cider build with the [v2 API](https://taproom.cider.sh/docs/api/),
   including [catalog search](https://taproom.cider.sh/docs/api/amapi).
2. From the [latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest)
   containing this module, get `StreamToolsHost.dll`, `SongRequests.dll` and
   `song-requests.sb`. Follow the [installation guide](../INSTALL.md) to put
   both DLLs in `dlls` and add them to **Common References**.
3. Connect Twitch. Disable older handlers for `!sr`, `!song` and `!srstatus`
   before importing [song-requests.sb](actions/song-requests.sb) once. This
   replaces the standalone actions. Keep the **Song Requests - Settings**
   action enabled: the command actions call methods on its precompiled adapter.
4. In Cider, open **Settings > Connectivity > API Tokens**. Create a token
   with **Playback**, **Library** and **Queue** access. Revoke any token
   shared in an export.
5. Run **Song Requests - Settings** in Streamer.bot. Paste the token into
   the masked field without quotes or a `Bearer` prefix. Check **Enable song
   requests** and click **Save settings**. Close the window when you're done.

## Settings

Changes apply when you save. Turning off requests stops new `!sr` requests
without clearing the queue or disabling `!song`. `!srstatus` reports the
configured switch and whether a token is stored; it doesn't test connectivity.
`!song` stays silent when Cider is unavailable or has no track.

Customize the replies with `{user}` for the viewer and `{title}` and `{artist}`
for the current track or a successful request. Leave a reply blank to mute
it. **Reset messages** restores the [defaults](Defaults.json) in the editor
without changing the token or switch. Save to apply.

The DLL stores settings in `Data\song_requests.json`. Windows protects the
token for the current user with DPAPI. Leave the token field blank to keep
the saved value, paste a replacement, or select **Remove saved token** and
save. Re-enter it after migrating to another Windows profile. The module
doesn't use the old `CIDER_API_TOKEN` variable. Keep the settings file private.

## Request a song

For example, if a playlist is playing A with B and C coming up, and viewers
request X and then Y, the order is **A → X → Y → B → C**. If someone requests
Z while X plays, it goes after Y. Cider resumes the playlist automatically.

The module tracks requests in memory and checks Cider's upcoming tracks when
placing the next request. Restarting Streamer.bot or recompiling the action
resets that tracking, not Cider's queue. Manually reordering or shuffling
tracks can break the consecutive block of viewer requests.

```text
!sr Never Gonna Give You Up - Rick Astley
!sr https://music.apple.com/us/song/never-gonna-give-you-up/1559885421
!sr https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC
```

- **Title and artist:** Use a space on both sides of `-`. Cider searches your
  Apple Music storefront. The action takes the first matching title and artist
  among up to 25 results, not simply the first search result.
- **Apple Music:** Share an individual song. Both `/song/` links and `/album/`
  links with `?i=TRACK_ID` work. An album link without a track ID isn't enough.
- **Spotify:** Use a full `open.spotify.com/track/` link, not a short link,
  playlist or album. The action reads public track metadata, then searches
  Apple Music. It doesn't stream Spotify audio or use a Spotify account. The
  Cider token goes only to `127.0.0.1:10767`. Matches are best effort: unavailable
  metadata, regional differences and alternate artist credits can prevent a match.
  Use an Apple Music song link to specify an exact recording.

## Check the setup

Send `!sr` without arguments for usage instructions. To verify playback, start
a playlist in Cider, submit two requests and check the next two slots. Configure
permissions and cooldowns in Streamer.bot's **Commands** panel. The import
allows Twitch chat requests without a cooldown by default.

If Cider denies access, check the token permissions and save a replacement.
If `!song` works but requests fail, check that your Cider build supports
`/api/v2/amapi/search`, `/api/v2/amapi/catalog/songs/:id`, and the v2 queue
endpoints for `add-next`, `position`, listing and `move`. If Cider accepts
a track but can't confirm the order, check the queue rather than resubmitting.
Look for `[Song Requests] Request: OrderUnconfirmed` in Streamer.bot's log.
The detail after the dash distinguishes a stale queue snapshot from an HTTP
error on the queue read or move. Only queue reads are retried.
If the inline code won't compile, verify both DLLs in Common References.
Keep Streamer.bot's own `Newtonsoft.Json` assembly. If a request times out,
check the queue before retrying to avoid duplicates.

## Development

Build with `dotnet build SongRequests/SongRequests.csproj -c Release`.
Only [CPHInline.cs](CPHInline.cs) is embedded in the import. Its `Request`,
`NowPlaying` and `Status` methods share the DLL session. The adapter keeps
`%songRequestMessage%`, `%songName%`, `%artistName%` and `%songMessage%`
available to later steps. For offline tests with simulated HTTP responses,
run `dotnet test SongRequests/Tests/SongRequests.Tests.csproj`.
