# Features

![Main window](images/main-window.png)

## Home screen

![Home screen](images/home.png)

The launcher opens on your saved projects. Each project is an Nx workspace folder.

| Element | What it does |
|---|---|
| **Project card** | Initials, name, path, `N repos · N apps`, and when you last opened it. Click it to open the project. The most recently used projects come first. |
| **✕ on a card** | Removes the project from the list after you confirm. The folder isn't touched. |
| **Right-click a card** | **Open**, **Open folder in Explorer**, **Remove from list**. |
| **Add project** (header button, dashed card, or Ctrl+O) | Opens a folder picker. Choose the folder with `nx.json`; a folder inside a workspace is resolved to its root. Adding a project that's already listed just highlights it. |
| **Drag and drop** | Drop a workspace folder (or any file in it) anywhere on the window to add it. |
| **☾ / ☀** | Switches between the light and dark theme (see [Themes](#themes)). |

A card whose folder is gone says **Folder not found** in red. Opening it offers to remove it from the list. A card that says **No apps found (run npm install?)** usually means `node_modules/nx` is missing.

## Project header

| Element | What it does |
|---|---|
| **← Projects** | Back to the home screen (also Alt+Left, or **⋯ → Back to projects**). See [Going back](#going-back). |
| **Project name** | The workspace folder name, also shown in the window title (`<project> — MFE Launcher`). |
| **Project path** | The full workspace path. Click it to open the folder in Explorer. A long path is shortened with `…`; hover over it to see all of it. |
| **Summary** | `N apps in N repos · N running · N with errors`, updated every second. |
| **Start all** | Starts every app that isn't running from the launcher (see [Bulk actions](#bulk-actions)). |
| **Re-check** | Reads the workspace again for new, removed or renamed apps and changed ports. |
| **⋯** | Opens the actions menu. |
| **☾ / ☀** | Switches the theme. |

## Repo sections

Apps are grouped by the repo they live in: the project's own workspace first (**Main repo**), then each direct child folder with its own `nx.json`, tagged **Submodule** when it's a git submodule or **Nested workspace** otherwise.

Each section header shows:

- a chevron: click anywhere on the header to collapse or expand the section. **⋯ → Expand all repos / Collapse all repos** does all of them;
- the repo's folder name and its tag;
- the checked-out branch (`on develop`), or `detached @abc1234`. It updates after a checkout;
- `N apps · N running`, plus `N with errors` in red when something failed;
- **Start**: starts that repo's apps that aren't running, with the same port-in-use prompt as **Start all**;
- **Close**: after you confirm, stops that repo's running apps, including External ones.

## App rows

Each row shows the following:

- **Status stripe, lamp and badge.** The stripe on the left edge and the lamp take the status colour. The lamp pulses while an app is starting or stopping.
- **Name.** The `name` from `project.json`, or the folder name when there is none.
- **Link.** A clickable `localhost:<port>` link. When the app has failed, the first error line takes its place.
- **⚠ port warning.** Shown when another process holds the app's port. Hover over it to see which process (name and PID).
- **Buttons:**

| Button | Enabled when | Action |
|---|---|---|
| **Start** | Stopped, Crashed or External | Runs `nx serve <app>`. If the port is busy, it asks first (see below). |
| **Restart** | Running, Starting, Build error or Crashed | Stops the process tree, waits for the port to free up, then starts the app again. |
| **Close** | Any running state, including External | Kills the process tree that serves the port. |
| **Logs** | Always | Opens the app's log window. |

### Statuses

| Lamp | Status | Meaning |
|---|---|---|
| Grey | **Stopped** | Not running, and nothing is on the port. |
| Amber (pulsing) | **Starting** | The launcher's process is alive, but the port isn't listening yet (the first build is still running). |
| Green | **Running** | The launcher's process is alive and the port is listening. |
| Blue | **External** | Something the launcher didn't start is serving the port, such as a terminal or another launcher. |
| Red | **Build error** | The server is alive, but the latest build failed. This clears when a later build succeeds (on save, with watch mode). |
| Red | **Crashed** | The server exited without being closed from the launcher. |
| Amber (pulsing) | **Stopping** | The launcher is killing the process tree and waiting for the port to free up. |

### Port already in use

When an app's port is held by another process, the row shows ⚠. Clicking **Start** asks:

![Port in use dialog](images/port-in-use.png)

**OK** kills that process tree, waits for the port to free up, and starts the app in the launcher. All of this happens in a single action. **Cancel** leaves everything as it is.

## Bulk actions

![Actions menu](images/actions-menu.png)

| Action | Behaviour |
|---|---|
| **Start all** | Starts every app that isn't running from the launcher. If some ports are busy, one dialog lists them: **Yes** stops those processes and starts the apps there, **No** starts only the apps whose ports are free, and **Cancel** does nothing. |
| **Restart all** | Restarts every app the launcher started, plus any that crashed. |
| **Close all** | After you confirm, stops every running app, including External servers. The confirmation says how many External ones there are. |
| **Reset Nx & clear caches** | After you confirm, stops the launcher's apps first, then runs `nx reset` (daemon, `.nx` cache and workspace data) and deletes `.angular/cache` in **every** workspace. |
| **Clean npm cache** | After you confirm, runs `npm cache clean --force`. |

The maintenance actions run in the background. The footer shows progress, a notification confirms success, and a dialog shows the command output if one fails.

## Logs

![Log window](images/logs-window.png)

- One window per app. It keeps the last 5,000 lines in memory, even while the window is closed.
- Lines are colour-coded: **red** for errors, **amber** for warnings, **green** for success (`bundle generation complete`, `Local: http://…`), and **blue** for the launcher's own lines.
- **Open** opens `http://localhost:<port>`, **Copy** copies the whole log, and **Clear** empties it.
- ANSI colour codes are stripped, and `FORCE_COLOR=0` is set for the child process.

## Notifications

The launcher raises an alert when:

- a build fails, once per failed build. Saving a fix that builds successfully clears the error;
- a server exits unexpectedly, for example a crash, a missing module, or a port taken by someone else.

For each one:

- a Windows notification appears from the tray icon, named after the app, with the first error line. Clicking it opens that app's logs;
- the app's row turns red and shows the error text;
- the taskbar button flashes if the window isn't focused.

## Git watching

The launcher watches the workspace's git directory, and the git directory of any nested workspace such as a submodule. When `HEAD`, `ORIG_HEAD`, `FETCH_HEAD`, `packed-refs` or a branch ref under `refs/heads` changes, it waits about 3 seconds for git to finish, then re-checks the app list:

- **New apps** are added, with a notification.
- **Removed apps** disappear, unless they're running from the launcher, in which case they stay until you close them.
- **Changed ports** are picked up for apps that aren't running.

The footer always shows when and why the last re-check happened.

## Going back

![Back to projects confirmation](images/back-to-projects.png)

**← Projects** returns to the home screen so you can switch projects:

- If no app was started from the launcher, it goes straight back.
- Otherwise it lists the running apps (name and port) and asks: *Stop N running apps and go back to your projects?* **OK** stops them all, waits for their ports to free up, closes their log windows, and then shows the home screen. **Cancel** keeps you on the project.
- Servers started outside the launcher (External) are never stopped by going back. The dialog says how many there are.
- Any action still in progress, such as a restart, finishes first.

## Themes

![Dark mode](images/main-window-dark.png)

The sun/moon button switches between light and dark (also Ctrl+Shift+D). The purple header and the status colours stay the same in both. Cards, text and menus change, and the window's title bar follows the theme. Switching rebuilds the screen in place: running apps, collapsed sections and open log windows are kept.

The choice is saved with your projects. Until you pick one, the launcher follows Windows' app mode.

## Closing the launcher

When you close the window, it asks for confirmation if apps are running from the launcher. Every server the launcher starts runs inside a Windows **Job Object**, so all of them, including their child processes, stop when the launcher exits, even if it crashes. Servers started outside the launcher (External) are never affected.
