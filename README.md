# MFE Launcher

A small Windows desktop app that starts, restarts and stops the micro-frontends of an **Nx monorepo** from one window. Each app gets its own status lamp, error notifications and logs. You don't need a terminal per app.

Put `mfe-launcher.exe` anywhere, for example on your desktop, and double-click it. The home screen lists your projects (Nx workspaces). Open one to see its apps, grouped by repo, then use **Projects** to go back and switch to another. It needs no install, and the exe is about 140 KB.

![A project's apps grouped by repo: the main repo and a shared-core submodule](docs/images/main-window.png)

## Screenshots

| Your projects | Back to projects |
|---|---|
| ![Home screen with project cards](docs/images/home.png) | ![Confirmation before stopping the running apps](docs/images/back-to-projects.png) |

### Dark mode

| Project | Home |
|---|---|
| ![Project screen in dark mode](docs/images/main-window-dark.png) | ![Home screen in dark mode](docs/images/home-dark.png) |

## What's new in 2.0

- **Home screen with your projects.** The exe no longer has to live inside a workspace. Add workspaces once with **Add project** (or drag a folder onto the window), then open any of them with one click. The list is saved in `%APPDATA%\MfeLauncher\projects.json`.
- **Apps grouped by repo.** The main repo and each nested workspace, such as a `shared-core` submodule, get their own section with a tag (*Main repo* / *Submodule*), the checked-out branch, live counts, and **Start** / **Close** for that repo only. Click a section to collapse it.
- **Back to projects.** The **Projects** button (or Alt+Left) returns to the home screen. If apps started here are still running, it lists them and asks before stopping them all.
- **Dark mode.** The sun/moon button in the header (or Ctrl+Shift+D) switches themes. Running apps and open log windows are kept, and the choice is remembered. The first run follows Windows' app mode.
- **Refreshed look.** Same purple brand, with a resizable window, project cards, status stripes on each app and a modern folder picker.
- **Still works the 1.x way.** If the exe sits in an Nx workspace, or gets a workspace path as an argument (`mfe-launcher.exe C:\code\my-workspace`), that project is added and opened straight away.

## Features

- **Projects home screen.** A card for each saved workspace shows its repos, app count and when you last opened it. Right-click a card to open its folder or remove it from the list.
- **Auto-discovery.** Lists every Nx app under `apps/*/project.json` that has a `serve` target. This covers the root workspace and any direct child folder with its own `nx.json`, such as a git submodule that holds shared apps.
- **Per-app controls.** Each app has **Start**, **Restart**, **Close** and **Logs** buttons, plus a clickable `localhost:<port>` link.
- **Live status lamp:** Stopped, Starting, Running, Build error, Crashed, Stopping, or External (served by a process the launcher didn't start).
- **Port-in-use warning.** A ⚠ icon appears when another process holds an app's port. Clicking **Start** offers to stop that process and start the app on its port in one step.
- **Bulk actions:** a **Start all** button, plus **Restart all** and **Close all** in the `⋯` menu.
- **Maintenance** in the `⋯` menu: **Reset Nx & clear caches** (`nx reset` plus `.angular/cache`) and **Clean npm cache**.
- **Error notifications.** When a build fails or a server exits, the app shows a tray notification and its card turns red with the first error line. If the window isn't focused, its taskbar button flashes.
- **Log viewer.** A colour-coded console for each app (errors, warnings and successes), with Open in browser, Copy and Clear buttons.
- **Git-aware.** After `git pull`, `checkout`, `merge` or `submodule update`, the list re-checks itself automatically. There's also a manual **Re-check apps** button.
- **No orphans.** Every dev server runs inside a Windows Job Object, so closing (or crashing) the launcher kills every server it started, including child processes.
- **Grouped by repo.** Apps are shown in one section per repo (root workspace or nested workspace), with per-repo Start/Close, branch and counts.
- **Project-aware header.** The header shows the workspace name and its path (click the path to open the folder). The workspace name is also in the window title.
- **Light and dark themes**, remembered between runs.

See [docs/features.md](docs/features.md) for the full tour.

## Requirements

| What | Version |
|---|---|
| Windows | 10 or 11. .NET Framework 4.8 is built in, so there's nothing to install. |
| Node.js | Any version your workspace supports, on `PATH`. Tested with Node 22. |
| Nx | A local `nx` in `node_modules` (run `npm install` first). Tested with Nx 23. |
| Apps | Each app has `apps/<app>/project.json` with a `serve` target and a fixed port. |
| Angular | Any version for start, stop and status. **Angular 17+** is recommended for build-error detection. Tested with Angular 22. |

The launcher has been tested with **Angular 22, Nx 23.1 and `@angular-architects/native-federation` 22** (Native Federation on Angular's esbuild builder). It also works with the Nx Module Federation (webpack) setup, plain Nx Angular apps, and any other app that `nx serve` can run.

See [docs/workspace-requirements.md](docs/workspace-requirements.md) for the micro-frontend patterns, the compatibility table and an example `project.json`.

## Quick start

### 1. Get the exe

**Download:** take `mfe-launcher.exe` from the latest release on the [Releases](../../releases/latest) page. Each release also has a `SHA256SUMS.txt` you can check the file against:

```powershell
Get-FileHash .\mfe-launcher.exe -Algorithm SHA256
```

**Or build it from source.** The only thing you need is any [.NET SDK](https://dotnet.microsoft.com/download) (6 or later):

```powershell
git clone <this-repo-url> mfe-launcher
cd mfe-launcher
.\build.ps1
```

The exe is written to `dist\mfe-launcher.exe`. To build it and copy it straight to another folder, such as your desktop:

```powershell
.\build.ps1 -Dest "$env:USERPROFILE\Desktop"
```

### 2. Put it anywhere

Copy `mfe-launcher.exe` to any folder you like: the desktop, `C:\Tools`, and so on. One copy serves all your projects. It doesn't need to be inside a workspace.

### 3. Run it

1. Run `npm install` in each workspace you want to use, if you haven't already.
2. Double-click `mfe-launcher.exe`. The first time, Windows SmartScreen may warn about an unsigned app: choose **More info → Run anyway**.
3. Click **Add project** (or drag a folder onto the window) and choose the workspace root, the folder that contains `nx.json`. If you pick a folder inside the workspace, the launcher finds its root.
4. Click the project's card. Its apps appear, grouped by repo.
5. Click **Start** on an app, **Start** on a repo, or **Start all**. The lamp turns amber while it builds and green once the port is listening.
6. Click the `localhost:<port>` link to open the app in your browser.
7. Click **Projects** to go back and open another project. Apps you started are stopped after you confirm.

See [docs/getting-started.md](docs/getting-started.md) for a step-by-step first run.

## Documentation

| Document | Contents |
|---|---|
| [Getting started](docs/getting-started.md) | Building, installing, first run and updating |
| [Features](docs/features.md) | Every button, status and notification, with screenshots |
| [Workspace requirements](docs/workspace-requirements.md) | Nx monorepo layout, micro-frontend patterns, Angular and Nx versions |
| [How it works](docs/how-it-works.md) | Architecture, process handling, status logic, source map |
| [Troubleshooting](docs/troubleshooting.md) | Common problems and fixes |
| [Releasing](docs/releasing.md) | How the release pipeline builds and publishes the exe |

## Project layout

```
mfe-launcher/
├─ .github/workflows/
│  └─ release.yml         Builds the exe and publishes a GitHub release
├─ build.ps1              Build script (dotnet build + copy)
├─ src/                   C# WinForms source (.NET Framework 4.8)
│  ├─ MfeLauncher.csproj
│  ├─ Program.cs          Entry point (opens a workspace passed as an argument)
│  ├─ MainForm.cs         Window: swaps home ↔ project, tray, theme, job object
│  ├─ HomeView.cs         Home screen: project cards, Add project, drag and drop
│  ├─ ProjectView.cs      One project: header, repo groups, bulk actions, Back
│  ├─ ProjectStore.cs     Saved projects and theme (%APPDATA%\MfeLauncher)
│  ├─ FolderPicker.cs     Explorer-style folder picker (IFileOpenDialog)
│  ├─ Git.cs              Git dir, current branch, submodule detection
│  ├─ AppCard.cs          One app row
│  ├─ LogForm.cs          Log viewer
│  ├─ MfeApp.cs           One app: process, status, log, error detection
│  ├─ AppDiscovery.cs     Finds workspaces, apps, ports and the nx binary
│  ├─ GitWatcher.cs       Watches git refs to re-check after pull
│  ├─ Maintenance.cs      nx reset / npm cache clean
│  ├─ Ports.cs            Port → PID table (GetExtendedTcpTable)
│  ├─ ProcessJob.cs       Win32 Job Object (kill children on exit)
│  ├─ Shell.cs            Runs a hidden command and captures output
│  ├─ Theme.cs, UiControls.cs   Light/dark palettes, fonts, custom-drawn controls
│  └─ app.ico
└─ docs/                  Documentation and screenshots
```

## Limitations

- Windows only (WinForms, Win32 Job Objects, the Windows TCP table).
- Apps must declare `serve` in `apps/<app>/project.json`. Targets that exist only through Nx inference plugins, or apps in folders other than `apps/`, aren't listed.
- Nested workspaces are found only one level deep: the root, and its direct child folders that contain `nx.json`.
- An app without a fixed port works, but its status can't go beyond **Starting**, because the launcher detects "running" by the port.
