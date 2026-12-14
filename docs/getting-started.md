# Getting started

## 1. Build the exe

You need any **.NET SDK 6 or later**. Check with `dotnet --version`.

The project targets **.NET Framework 4.8**, so the exe runs on every Windows 10/11 machine without installing a runtime. The SDK is only needed to build it. The reference assemblies come from the `Microsoft.NETFramework.ReferenceAssemblies` NuGet package, so you don't need the .NET Framework Developer Pack either.

```powershell
git clone <this-repo-url> mfe-launcher
cd mfe-launcher
.\build.ps1
```

Output:

```
Build succeeded.
    0 Warning(s)
    0 Error(s)
Built ...\mfe-launcher\dist\mfe-launcher.exe
```

`build.ps1` options:

| Command | Result |
|---|---|
| `.\build.ps1` | Builds `dist\mfe-launcher.exe` |
| `.\build.ps1 -Dest "$env:USERPROFILE\Desktop"` | Also copies the exe into that folder |
| `.\build.ps1 -Version 2.0.0` | Stamps the version shown in the footer |

If PowerShell refuses to run the script ("running scripts is disabled"), run it with a one-off bypass:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

You can also build without the script:

```powershell
dotnet build src\MfeLauncher.csproj -c Release
# exe: src\bin\Release\net48\mfe-launcher.exe
```

## 2. Put the exe somewhere

Copy `mfe-launcher.exe` to any folder: your desktop, `C:\Tools`, a synced folder. One copy serves every project, so it doesn't belong inside a workspace any more (version 1.x had to sit next to `nx.json`).

Make sure each workspace has its dependencies installed: run `npm install` (or `pnpm install` / `yarn`) there.

## 3. First run

1. Double-click `mfe-launcher.exe`.
   - **SmartScreen:** the exe isn't code-signed, so Windows may show "Windows protected your PC". Click **More info → Run anyway**. It only asks once per file.
2. The **home screen** opens. On the first run it's empty except for the **Add project** card.
3. Add a project in any of these ways:
   - click **Add project** (or press Ctrl+O) and choose the workspace root, the folder that contains `nx.json`;
   - drag the workspace folder from Explorer onto the window.

   If you choose a folder inside a workspace, such as `apps\shell`, the launcher walks up to the nearest `nx.json`. A folder without one is rejected with a message.
4. Each project gets a card showing its repos, app count and when you last opened it. Click the card to open it.
5. The project screen lists the apps **grouped by repo**: the main repo first, then each nested workspace (for example a `shared-core` submodule). Each section shows the branch that's checked out, its counts, and its own **Start** and **Close** buttons. Click a section title to collapse it.
   - Apps you already started from a terminal show a **blue** lamp (**External**) and a ⚠ icon, because their port is held by a process the launcher didn't start.
6. Click **Start** on an app:
   - the lamp turns **amber** (*Starting*) while Angular builds;
   - it turns **green** (*Running*) once the port is listening;
   - it turns **red** (*Build error*), with the first error line, if the build fails.
7. Click **Logs** to see that app's output, or the `localhost:<port>` link to open it.
8. Click **Projects** (or press Alt+Left) to return to the home screen. If apps started here are running, the launcher lists them and asks before stopping them all. Servers started outside the launcher keep running.

Closing the window also stops every app the launcher started, after you confirm.

The launcher adds a tray icon. Error notifications appear there, and clicking one opens the failing app's logs.

### Light or dark

The sun/moon button at the right of the header (or Ctrl+Shift+D) switches between the light and dark theme. Running apps, collapsed sections and open log windows are kept. The choice is saved; until you make one, the launcher follows Windows' app mode (**Settings › Personalization › Colors**).

### Where your projects are saved

The project list and the theme are stored in `%APPDATA%\MfeLauncher\projects.json`. Removing a project from the list (the ✕ on its card, or right-click → **Remove from list**) never touches the folder itself.

### Shortcuts and the 1.x way

- `mfe-launcher.exe "C:\code\my-workspace"` adds that workspace (if needed) and opens it straight away. This is handy for a desktop shortcut per project.
- An exe that still sits inside a workspace, next to `nx.json`, opens that workspace directly, as 1.x did. **Projects** still takes you to the home screen.

## 4. After `git pull`

If the repo is a git repository, you don't need to do anything. The footer says *"Watching git"*. When a pull, checkout, merge or submodule update moves a ref, the list re-checks itself about 3 seconds later. New apps are added (with a notification), deleted apps are removed, and the branch shown on each repo is updated. Apps that are running are kept.

If the workspace isn't a git repository, click **Re-check** after updating.

## 5. Updating the launcher

1. Close the running launcher. This stops the apps it started, because the exe is locked while it runs.
2. Download the new exe, or pull this repo and run `.\build.ps1 -Dest "<folder>"`.
3. Start the new exe. Your saved projects and theme are kept, because they live in `%APPDATA%`, not next to the exe.
