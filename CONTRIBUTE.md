# Contributing to Tools-Actions

Thanks for helping improve the tools. For installation only, use the [latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest) and [installation guide](INSTALL.md). This page is for changes to the repository.

## Start here

1. Check [existing issues](https://github.com/hitmanptz/Tools-Actions/issues) for related work. For a new tool or a change to the shared host, describe the use case and affected platforms before starting a large change.
2. Create a branch from the current default branch in your fork or checkout.
3. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) for builds and portable tests. Use Windows with .NET Framework 4.8.1 and Streamer.bot 1.0+ for WPF and inline action testing.

## Project layout

| Location | Purpose |
| --- | --- |
| [StreamToolsHost](StreamToolsHost/) | Shared window lifecycle and theming. No tool-specific state or launcher. |
| [AdvancedTimers](AdvancedTimers/) | Example of a service that runs independently of its editor. |
| [RaidHelper](RaidHelper/) | Example of an on-demand window with asynchronous Twitch requests and optional history integration. |
| [docs](docs/) | Static HTML, CSS and JavaScript for the [documentation site](https://hitmanptz.github.io/Tools-Actions/). Open `docs/index.html` directly to preview it. |
| [scripts/build.sh](scripts/build.sh) | Builds and tests tracked projects and stages release assets. It never publishes. |

## Add a module

Follow the [Session Notes tutorial](https://hitmanptz.github.io/Tools-Actions/#create) for a complete project, window and adapter. There is no module registry or manifest. Use a top-level directory with this structure:

```text
MyTool/
  MyTool.csproj
  MyToolWindow.cs
  CPHInline.cs
  README.md
  actions/my-tool.sb
  Tests/MyTool.Tests.csproj
```

- **Project:** Target `net481` with C# 7.3 and reference `../StreamToolsHost/StreamToolsHost.csproj`. Match the DLL name to the project filename. Exclude `CPHInline.cs` and `Tests/**/*.cs` from the tool DLL. See [RaidHelper.csproj](RaidHelper/RaidHelper.csproj).
- **Window:** Call `ToolsActions.Hosting.WindowHost.OpenWindow` with a stable, unique ID, a factory returning a new unshown window and an error logger. Let the host manage the STA thread, dispatcher and `Show()`. Use `ThemedWindow`, `UiFactory` and `ThemeKeys` for shared styling.
- **Streamer.bot:** Keep `CPH` calls in the inline adapter. Pass values or delegates into the library. For background services, start in `Init()` and release resources in `Dispose()`. Cancel window-specific requests on close.
- **Storage:** Keep data under Streamer.bot's `Data` directory with distinct filenames. Document what's saved, protect existing files on errors and never commit real account data, tokens or logs.
- **Actions:** Export the complete set of actions, dependent methods and triggers from Streamer.bot. Keep the embedded C# in sync with `CPHInline.cs`. Use unique `.sb` filenames across the repository because all downloads share one release. Verify the import on a clean installation.
- **Documentation:** Add the module to the [README](README.md), [installation guide](INSTALL.md) and [HTML docs](docs/index.html). Include required files, permissions, trigger names, opening action and upgrade instructions. Update the release notes template in [the workflow](.github/workflows/build.yml) if installation changes.

## Build and verify

Run these commands from the repository root. Replace `RaidHelper` with the module you're changing.

```bash
dotnet build RaidHelper/RaidHelper.csproj -c Release
dotnet test RaidHelper/Tests/RaidHelper.Tests.csproj -c Release
```

For the same checks and packaging used in CI, run `bash scripts/build.sh`. It discovers files through Git, so add new projects and action exports to Git before running it. Check the printed `artifacts/release.*` folder for the expected DLLs, action imports and theme license. Don't commit build outputs.

Keep business logic testable without WPF or a live account. Use simulated callbacks for chat sends and raids. On Windows, check that the import compiles, opening twice focuses the existing window, closing and reopening works, and themes update. For a host change, check both existing modules together.

## Pull requests

Describe the problem, the change, how you tested it and any required action reimports or data migration. Include screenshots for visible changes and note any checks you couldn't run. Remove personal details from logs and screenshots.

GitHub Actions builds every tracked `.csproj` in Release mode on Windows and runs the test projects when a PR opens, receives new commits, reopens or becomes ready for review. PR checks do not publish releases.

## Releases for maintainers

Use **GitHub → Actions → Build, test and release → Run workflow**. Select the branch and enter an unused `vMAJOR.MINOR.PATCH` tag, for example `v1.2.0`. The workflow publishes the tested commit only after checks pass. Existing tags are rejected.

The release includes top-level module and host DLLs, all tracked `.sb` files and the [theme license](StreamToolsHost/LICENSE.StreamTools). Verify the download links and import choices on the [release page](https://github.com/hitmanptz/Tools-Actions/releases/latest). No local publication or manual tag push is needed.
