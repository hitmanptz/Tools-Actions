# StreamToolsHost

Shared WPF window hosting and themes for Streamer.bot 1.0+. The host has no
launcher, module discovery, tool windows or actions of its own.

## Install

Download `StreamToolsHost.dll` and the tools you want from the
[latest release](https://github.com/hitmanptz/Tools-Actions/releases/latest).
Follow the [installation guide](../INSTALL.md). The host has no `.sb` import of its own.

## Build a tool with the host

Use the [developer tutorial](https://hitmanptz.github.io/Tools-Actions/#create)
to reference the downloaded DLL or build it from source.

From the repository root, run `dotnet build StreamToolsHost/StreamToolsHost.csproj -c Release`.
Reference `StreamToolsHost/bin/Release/net481/StreamToolsHost.dll` from each
tool's .NET Framework 4.8.1 WPF project. Deploy **one shared copy** alongside
the tool DLLs in `<Streamer.bot>\dlls\`. Include `LICENSE.StreamTools` with
redistributions of the theme code.

Add the tool DLL under **Settings > C# Compile Settings > Common References**.
Add the host there too if inline code uses its API directly. A tool can instead
expose a static `Open(Action<string> logError)` method and call the host itself:

```csharp
ToolsActions.Hosting.WindowHost.OpenWindow("unique-tool-id", () => new MyWindow(), logError);
```

`MyWindow` belongs to the tool. In Streamer.bot's Execute C# Code action,
call the tool's entry point from `CPHInline.Execute()` with
`MyTool.Open(message => CPH.LogError(message));` and return `true` once queued.
Neither DLL needs a compile-time reference to `CPH`.

## Window lifecycle

- Construct a **new, unshown** `Window` inside the factory. The host runs it on
  a background STA thread, attaches the theme, calls `Show()` and pumps WPF
  events. Do not create an `Application` or call `ShowDialog()` in the factory.
- Use a stable, unique ID per tool. Repeated calls focus the existing window;
  closing it releases the ID and shuts down its dispatcher.
- Use `WindowHost.Theme.SetTheme("auto")`, `"dark"` or `"light"` to update all
  hosted windows. Auto samples Streamer.bot's colors with Windows fallbacks.
  The selection is stored in `<Streamer.bot>\Data\streamtools_host_theme.txt`.
  Register custom providers with `WindowHost.Theme.RegisterTheme(...)`.
- `ToolsActions.Hosting.Theming` exposes `UiFactory` and `ThemeKeys`. Derive from
  `ThemedWindow` if you need theme resources during construction or in a child
  dialog. A plain `Window` receives its theme after the factory returns.
