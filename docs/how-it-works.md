# How it works

MFE Launcher is a C# **WinForms** app that targets **.NET Framework 4.8**. It has no NuGet runtime dependencies, so it compiles to a single exe of about 140 KB that runs on any Windows 10/11 machine.

## Startup and screens

1. `Program.cs` enables DPI awareness and loads the saved projects (`ProjectStore.Load`). If a workspace path was passed as an argument, or the exe's own folder contains `nx.json` (the 1.x setup), that workspace is added to the list and opened first.
2. `MainForm` is a single window that shows one screen at a time and swaps them in place:
   - **`HomeView`**, the project cards. Each card runs a quick `AppDiscovery.Discover` to show its repo and app counts.
   - **`ProjectView`**, one project's apps. It's created when a card is opened and disposed when you go back.
3. `MainForm` owns what outlives a screen: the **Job Object** (so every server ever started dies with the launcher), the tray icon, the theme, and the keyboard shortcuts (Alt+Left, Ctrl+O, Ctrl+Shift+D).

## Saved projects

`ProjectStore` keeps a small JSON file in `%APPDATA%\MfeLauncher\projects.json`:

```json
{ "theme": "dark", "projects": [ { "path": "C:\\code\\portal", "added": "2026-12-15T10:02:11+02:00", "lastOpened": "2026-12-15T10:05:40+02:00" } ] }
```

- Paths are stored with their real on-disk casing (`AppDiscovery.RealCase`) and compared case-insensitively, so a project is never listed twice.
- Writes go to a temp file that then replaces the original. A file that can't be read leaves an empty list for that session, and isn't overwritten until the next change.
- `ProjectStore.FindWorkspaceRoot` walks up from a picked or dropped folder to the nearest `nx.json`.
- `theme` is missing until the user picks one. Until then `Theme.SystemPrefersDark()` reads `AppsUseLightTheme` from the registry.

## Opening a project

1. `AppDiscovery.Discover(root)` scans:
   - the project folder, and each direct child folder that contains `nx.json`;
   - in each of those workspaces, every `apps/*/project.json` that has a `targets.serve` entry;
   - for each app, the port from `serve-original.options.port`, falling back to `serve.options.port`;
   - and the nearest `node_modules/nx`, walking up from the workspace.

   An error here, such as an invalid `project.json`, is shown in a dialog and the home screen stays.
2. `ProjectView` groups the apps by workspace folder, with the root first and then the others by name. Each group gets a `RepoHeader` (tag from `Git.IsSubmodule`, branch from `Git.Branch`, which reads `HEAD` directly), followed by one `AppCard` per app, sorted by port.
3. It starts:
   - a **1 s status timer**, which reads the TCP table and updates every card and repo header;
   - a **500 ms pulse timer**, which animates the Starting/Stopping lamps;
   - a **git watcher**.

## Going back

`ProjectView.GoBack` asks for confirmation if any app is alive in a process the launcher started. It then waits for any pending start or restart task, stops every such app (`taskkill /T /F`, then waits for the port), closes the project's log windows, and raises `BackRequested`. `MainForm` then disposes the view, which stops its timers and git watcher, and shows a fresh `HomeView`. External servers aren't touched.

## Themes

`Theme` exposes its surface colours (`Background`, `Card`, `Border`, `Text`, `Muted`, `BrandTint`, `Link`, `Danger`, …) as properties that read `Theme.Dark`. Brand purple, the header gradient and the status colours are shared by both themes. Controls take their colours when they're built, so `MainForm.ToggleTheme` rebuilds the current screen. For a project, it passes the same `MfeApp` objects and a `ProjectViewState` (collapsed sections, open log windows) to the new `ProjectView`, so processes, logs and layout carry over. The title bar follows the theme through `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE)`.

## Status logic

`MfeApp.GetStatus` checks these in order:

```
stopping                         → Stopping
own process alive + LastError    → Build error
own process alive + port open    → Running
own process alive                → Starting
own process exited unexpectedly  → Crashed
port open (someone else)         → External
otherwise                        → Stopped
```

The **port → PID** map comes from the Win32 `GetExtendedTcpTable` API, covering IPv4 and IPv6 listeners (`Ports.cs`). This is faster and more reliable than parsing `netstat`, and it also identifies who owns a busy port for the ⚠ warning.

## Process handling

| Concern | Implementation |
|---|---|
| Start | `Process` running `node <nx bin> serve <app>`, hidden, with stdout and stderr redirected and read asynchronously |
| Stop | `taskkill /PID <pid> /T /F` kills the whole tree (nx → node → esbuild workers…), then the launcher waits up to 20 s for the port to free |
| Stop an External server | Same, using the PID that owns the port |
| Launcher exits or crashes | Every child is assigned to a **Win32 Job Object** with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`, so Windows kills them all when the launcher's handle closes (`ProcessJob.cs`) |
| Restart | Stop, then Start, on a background task so the UI stays responsive |

## Error detection

Each output line is stripped of ANSI codes, kept in a 5,000-line ring buffer, and checked by `MfeApp.TrackBuildState`:

- A line matching `bundle generation complete` or `compiled successfully` **clears** the error.
- Otherwise, the first line that matches the error pattern becomes `LastError`, and the `Failed` event fires once. The pattern covers `[ERROR]`, `bundle generation failed`, `already in use`, `Error:`, `ERR!` and `Cannot find project|module`.
- When the process exits without being stopped by the launcher, the status becomes **Crashed** and `Failed` fires with the exit code and the last error.

`Failed` drives the tray notification, the red card and the taskbar flash (`ProjectView.OnAppFailed`, through `IProjectHost`).

## Git watching

`GitWatcher` resolves each workspace's git directory. That's either a `.git` folder, or the folder a `.git` file points to, as with submodules and worktrees. A submodule's git dir sits inside the parent's `.git/modules`, so one recursive `FileSystemWatcher` covers both.

The watcher reacts to changes to `HEAD`, `ORIG_HEAD`, `FETCH_HEAD`, `packed-refs` and `refs/heads/*`. Events are debounced for 3 s, then `Recheck()` merges the new app list into the current one, keeping running apps and their logs.

## Maintenance actions

| Action | Command |
|---|---|
| Reset Nx & clear caches | For each workspace: `node <nx bin> reset` with `NX_WORKSPACE_ROOT_PATH`, then delete `<workspace>/.angular/cache` |
| Clean npm cache | `cmd /d /c npm cache clean --force` in the root folder |

Both run through `Shell.Run`, which starts a hidden process and captures its output. If a command fails, the last 15 lines of its output are shown.

## Source map

| File | Responsibility |
|---|---|
| `Program.cs` | Entry point, DPI awareness, opening a workspace passed as an argument |
| `AppDiscovery.cs` | Workspaces, apps, ports, the nx binary, path casing |
| `MfeApp.cs` | One app: process, status, log buffer, error detection, start/stop/restart |
| `MainForm.cs` | The window: swaps home and project screens, job object, tray, theme switch, shortcuts |
| `HomeView.cs` | Home screen: `ProjectTile` cards, `AddTile`, folder picker, drag and drop |
| `ProjectView.cs` | One project: header, `RepoHeader` sections, bulk and per-repo actions, re-check, Back |
| `ProjectStore.cs` | Saved projects and theme in `%APPDATA%\MfeLauncher\projects.json` |
| `FolderPicker.cs` | Explorer-style folder picker (`IFileOpenDialog`), with the classic dialog as a fallback |
| `Git.cs` | Git dir resolution, current branch, submodule detection |
| `AppCard.cs` | One app row: lamp, name, ⚠ warning, details link, badge, buttons |
| `LogForm.cs` | Colour-coded log viewer |
| `GitWatcher.cs` | Git ref watcher |
| `Maintenance.cs` | `nx reset`, `.angular/cache`, `npm cache clean` |
| `Ports.cs` | Port → PID table via `GetExtendedTcpTable` |
| `ProcessJob.cs` | Job Object that kills children on exit |
| `Shell.cs` | Runs a hidden command and captures its output |
| `Theme.cs` | Light and dark palettes, fonts, DPI scaling, Segoe MDL2 icon glyphs, dark title bar |
| `UiControls.cs` | Custom-drawn `FlatButton`, `Lamp`, `Pill`, `Card` |

## Building

`src/MfeLauncher.csproj` is an SDK-style project:

- `TargetFramework` is `net48` and `UseWindowsForms` is on;
- `LangVersion` is `latest`, so modern C# compiles down to .NET Framework;
- `Microsoft.NETFramework.ReferenceAssemblies` is a build-only package, so any .NET 6+ SDK can compile it;
- `app.ico` is used as the application icon and embedded as a resource for the window and tray icons.
