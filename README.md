# Tools-Actions
Tools and actions for Streamer.bot.

Open [the HTML documentation](docs/index.html) in a browser for installation,
Advanced Timers, Raid Helper, and a complete StreamToolsHost module tutorial.
No documentation build or web server is required.

## Pull request checks

GitHub Actions builds every tracked `.csproj` in Release mode on Windows and
runs the tests when a PR opens, receives commits, reopens or becomes ready for
review. PR runs cannot publish. To reproduce the checks locally with Bash and
the .NET 10 SDK, run `bash scripts/build.sh`. This only stages local files.

## Publish a GitHub release

Once the workflow is on the default branch:

1. Open **Actions > Build, test and release > Run workflow** on GitHub.
2. Select the branch to release and enter a new tag such as `v1.0.0`.
3. Click **Run workflow**. GitHub builds and tests the selected commit, then
   publishes the tested files with installation instructions and generated notes.

The release includes the shared host and module DLLs, all tracked `.sb` action
imports and the theme license as separate downloads. No local build, tag push
or personal access token is needed. Existing tags are rejected.
