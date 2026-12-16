using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MfeLauncher
{
    /// <summary>What a project screen needs from the window around it.</summary>
    interface IProjectHost
    {
        ProcessJob Job { get; }
        void Notify(string title, string text, ToolTipIcon icon, Action onClick = null);
        void FlashIfInactive();
        void ToggleTheme();
    }

    /// <summary>What a project screen hands to its replacement when it is rebuilt (e.g. after a theme switch).</summary>
    sealed class ProjectViewState
    {
        public HashSet<string> Collapsed { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<MfeApp, LogForm> LogForms { get; } = new Dictionary<MfeApp, LogForm>();
    }

    /// <summary>One project: its apps grouped by repo (the root workspace and each nested one, e.g. a submodule).</summary>
    sealed class ProjectView : UserControl
    {
        // Lets a whole `git pull` (refs, working tree, submodule) settle before re-reading the apps.
        const int GitSettleMs = 3000;

        static readonly AppStatus[] AliveStatuses = { AppStatus.Running, AppStatus.Starting, AppStatus.External, AppStatus.Error };

        readonly Project project;
        readonly string root;
        readonly IProjectHost host;
        readonly ToolTip tip;
        readonly List<AppCard> cards = new List<AppCard>();
        readonly List<RepoGroup> groups = new List<RepoGroup>();
        readonly ProjectViewState state;
        readonly List<Task> pending = new List<Task>();
        readonly Timer statusTimer = new Timer { Interval = 1000 };
        readonly Timer pulseTimer = new Timer { Interval = 500 };
        readonly Timer gitSettleTimer = new Timer { Interval = GitSettleMs };
        readonly ContextMenuStrip actionsMenu = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new MenuColors()), ForeColor = Theme.Text, Font = Theme.Body, ShowImageMargin = true };
        readonly List<ToolStripItem> maintenanceItems = new List<ToolStripItem>();
        readonly Label subtitle = new Label { AutoSize = true, Font = Theme.Body, ForeColor = Color.FromArgb(225, 210, 240), BackColor = Color.Transparent };
        readonly Label footer = new Label();
        readonly StackList list = new StackList { Dock = DockStyle.Fill, BackColor = Theme.Background };
        readonly GitWatcher gitWatcher;
        readonly List<Control> actionButtons = new List<Control>();
        bool maintenanceRunning;
        bool leaving;

        public ProjectView(Project project, List<MfeApp> apps, IProjectHost host, ToolTip tip, ProjectViewState state = null)
        {
            this.state = state ?? new ProjectViewState();
            this.project = project;
            root = project.Path;
            this.host = host;
            this.tip = tip;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            list.Padding = new Padding(Theme.S(20), Theme.S(14), Theme.S(20), Theme.S(8));

            Controls.Add(list);
            Controls.Add(Ui.FooterBar(footer));
            Controls.Add(BuildHeader());
            BuildActionsMenu();

            gitWatcher = new GitWatcher(new[] { root }.Concat(apps.Select(a => a.WorkspaceDir)));
            gitWatcher.Changed += OnGitChanged;
            gitSettleTimer.Tick += (_, _) =>
            {
                gitSettleTimer.Stop();
                Recheck("Auto re-checked after git change");
            };

            ShowApps(apps);
            footer.Text = gitWatcher.IsWatching
                ? "Watching git: the list re-checks itself after pull, checkout or submodule update."
                : "Not a git repository: use Re-check after updating.";

            statusTimer.Tick += (_, _) => RefreshStatus();
            pulseTimer.Tick += (_, _) => cards.ForEach(c => c.Tick());
            statusTimer.Start();
            pulseTimer.Start();
        }

        /// <summary>Raised once every app started here is stopped and the user wants the project list again.</summary>
        public event Action BackRequested;

        /// <summary>Apps whose dev server this launcher started and that are still alive.</summary>
        public int RunningCount => Apps.Count(a => a.IsOwnAlive);

        IEnumerable<MfeApp> Apps => cards.Select(c => c.App);

        /// <summary>Asks to stop the servers started here (if any), stops them, then raises BackRequested.</summary>
        public async void GoBack()
        {
            if (leaving) return;

            var own = Apps.Where(a => a.IsOwnAlive).ToList();
            if (own.Count > 0)
            {
                var listeners = Ports.ListeningOwners();
                var external = Apps.Count(a => a.GetStatus(listeners) == AppStatus.External);
                var question = $"Stop {Theme.Plural(own.Count, "running app")} and go back to your projects?\n\n"
                    + string.Join("\n", own.Select(a => $"   •  {a.Name}" + (a.Port > 0 ? $"  (localhost:{a.Port})" : "")))
                    + (external > 0 ? $"\n\n{Theme.Plural(external, "app")} started outside the launcher will keep running." : "");
                if (!Confirm(question, "Back to projects", MessageBoxIcon.Question)) return;
            }

            leaving = true;
            SetBusy(own.Count > 0 ? $"Stopping {Theme.Plural(own.Count, "app")}…" : "Finishing…");
            await Task.WhenAll(pending.ToArray());
            await Task.WhenAll(Apps.Where(a => a.IsOwnAlive).Select(a => a.StopAsync()));
            if (IsDisposed) return;
            foreach (var form in state.LogForms.Values.Where(f => !f.IsDisposed).ToList()) form.Close();
            BackRequested?.Invoke();
        }

        /// <summary>False while going back, when the screen must not be rebuilt.</summary>
        public bool CanRebuild => !leaving && !maintenanceRunning;

        /// <summary>The apps shown (running ones included) and the view state, to build an identical screen.</summary>
        public (List<MfeApp> Apps, ProjectViewState State) Snapshot() => (Apps.ToList(), state);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                statusTimer.Dispose();
                pulseTimer.Dispose();
                gitSettleTimer.Dispose();
                gitWatcher.Dispose();
                actionsMenu.Dispose();
                foreach (var app in Apps) app.Failed -= OnAppFailed;
            }
            base.Dispose(disposing);
        }

        Control BuildHeader()
        {
            var header = new GradientPanel { Dock = DockStyle.Top, Height = Theme.S(124) };
            var back = new FlatButton("Projects", Theme.GlyphBack, ButtonKind.Ghost);
            var divider = new Label { BackColor = Color.FromArgb(70, Color.White), Size = new Size(1, Theme.S(64)) };
            var eyebrow = new Label { Text = "MFE LAUNCHER  ›  PROJECT", AutoSize = true, Font = Theme.Small, ForeColor = Color.FromArgb(200, 180, 225), BackColor = Color.Transparent };
            var title = new Label { Text = project.Name, AutoSize = true, Font = Theme.Display, ForeColor = Color.White, BackColor = Color.Transparent };
            var path = new Label
            {
                Text = root, AutoSize = false, AutoEllipsis = true, Font = Theme.Small, Cursor = Cursors.Hand,
                ForeColor = Color.FromArgb(225, 210, 240), BackColor = Color.Transparent, Height = Theme.Small.Height + Theme.S(2)
            };
            path.Click += (_, _) => Process.Start("explorer.exe", $"\"{root}\"");
            var underlined = new Font(Theme.Small, FontStyle.Underline);
            path.MouseEnter += (_, _) => path.Font = underlined;
            path.MouseLeave += (_, _) => path.Font = Theme.Small;
            tip.SetToolTip(path, root + "\nClick to open the folder");

            var startAll = new FlatButton("Start all", Theme.GlyphPlay, ButtonKind.Light);
            var recheck = new FlatButton("Re-check", Theme.GlyphSync, ButtonKind.Ghost);
            var more = new FlatButton("", Theme.GlyphMore, ButtonKind.Ghost);
            var vsCode = new FlatButton("VS Code", VsCode.Icon(Theme.S(16)), Theme.GlyphOpen, ButtonKind.Ghost);
            back.Click += (_, _) => GoBack();
            vsCode.Click += (_, _) => OpenInVsCode();
            startAll.Click += (_, _) => StartApps(Apps.ToList(), "Start all");
            recheck.Click += (_, _) => Recheck("Re-checked");
            more.Click += (_, _) => actionsMenu.Show(more, new Point(more.Width, more.Height + Theme.S(4)), ToolStripDropDownDirection.BelowLeft);
            tip.SetToolTip(back, "Back to your projects (Alt+Left). Servers started here are stopped first.");
            tip.SetToolTip(startAll, "Start every app that is not running here");
            tip.SetToolTip(recheck, "Re-read the apps, e.g. after git pull brought a new MFE");
            tip.SetToolTip(more, "More actions");
            tip.SetToolTip(vsCode, VsCode.IsInstalled ? "Open this project's folder in Visual Studio Code" : "Visual Studio Code wasn't found on this PC");
            var theme = Ui.ThemeButton(tip, host.ToggleTheme);
            actionButtons.AddRange(new Control[] { back, vsCode, startAll, recheck, more, theme });

            header.Controls.AddRange(new Control[] { back, divider, eyebrow, title, path, subtitle, vsCode, startAll, recheck, more, theme });
            header.Layout += (_, _) =>
            {
                var right = header.Width - Theme.S(20);
                foreach (var button in new Control[] { theme, more, recheck, startAll, vsCode })
                {
                    button.Location = new Point(right - button.Width, (header.Height - button.Height) / 2);
                    right = button.Left - Theme.S(8);
                }

                back.Location = new Point(Theme.S(20), (header.Height - back.Height) / 2);
                divider.Location = new Point(back.Right + Theme.S(18), (header.Height - divider.Height) / 2);
                var left = divider.Right + Theme.S(18);
                eyebrow.Location = new Point(left, Theme.S(14));
                title.Location = new Point(left - Theme.S(3), eyebrow.Bottom);
                path.Location = new Point(left, title.Bottom);
                path.Width = Math.Max(0, Math.Min(path.GetPreferredSize(Size.Empty).Width + Theme.S(4), right - Theme.S(16) - left));
                subtitle.Location = new Point(left, path.Bottom + Theme.S(3));
            };
            return header;
        }

        void BuildActionsMenu()
        {
            ToolStripMenuItem Item(string text, string glyph, Color color, Action onClick)
            {
                var item = new ToolStripMenuItem(text, Theme.GlyphImage(glyph, color)) { Padding = new Padding(0, Theme.S(3), 0, Theme.S(3)) };
                item.Click += (_, _) => onClick();
                return item;
            }

            var resetNx = Item("Reset Nx && clear caches", Theme.GlyphRepair, Theme.Text, ResetNx);
            var cleanNpm = Item("Clean npm cache", Theme.GlyphPackage, Theme.Text, CleanNpmCache);
            resetNx.ToolTipText = "nx reset (daemon, .nx cache, workspace data) and .angular/cache in every repo";
            cleanNpm.ToolTipText = "npm cache clean --force";
            maintenanceItems.AddRange(new ToolStripItem[] { resetNx, cleanNpm });
            actionsMenu.ImageScalingSize = new Size(Theme.S(16), Theme.S(16));

            actionsMenu.Items.AddRange(new ToolStripItem[]
            {
                Item("Start all", Theme.GlyphPlay, Theme.Link, () => StartApps(Apps.ToList(), "Start all")),
                Item("Restart all", Theme.GlyphRefresh, Theme.Text, RestartAll),
                Item("Close all", Theme.GlyphStop, Theme.Danger, () => CloseApps(Apps.ToList(), "Close all")),
                new ToolStripSeparator(),
                Item("Expand all repos", Theme.GlyphChevronDown, Theme.Text, () => SetAllCollapsed(false)),
                Item("Collapse all repos", Theme.GlyphChevronRight, Theme.Text, () => SetAllCollapsed(true)),
                new ToolStripSeparator(),
                resetNx,
                cleanNpm,
                new ToolStripSeparator(),
                Item("Back to projects", Theme.GlyphBack, Theme.Text, GoBack)
            });
            actionsMenu.Opening += (_, _) => maintenanceItems.ForEach(i => i.Enabled = !maintenanceRunning);
        }

        void OpenInVsCode()
        {
            try
            {
                VsCode.Open(root);
                footer.Text = $"Opened {project.Name} in VS Code.";
            }
            catch (Exception ex) when (ex is IOException || ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                MessageBox.Show(FindForm(), ex.Message, "Open in VS Code", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void SetBusy(string message)
        {
            footer.Text = message;
            actionButtons.ForEach(b => b.Enabled = false);
            list.Enabled = false;
        }

        void OnGitChanged()
        {
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                if (leaving) return;
                gitSettleTimer.Stop();
                gitSettleTimer.Start();
            }));
        }

        void OnAppFailed(MfeApp app, string reason)
        {
            if (!IsHandleCreated || IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                host.Notify($"{app.Name} — serve error", Shorten(reason, 200), ToolTipIcon.Error, () => ShowLogs(app));
                host.FlashIfInactive();
                RefreshStatus();
            }));
        }

        void OnStart(AppCard card)
        {
            var app = card.App;
            var owner = app.ForeignPortOwner(Ports.ListeningOwners());
            if (owner == null)
            {
                app.Start(host.Job);
                RefreshStatus();
                return;
            }

            var question = $"Port {app.Port} is already in use by {Ports.Describe(owner.Value)}.\n\n"
                + $"Stop that process and start {app.Name} on port {app.Port}?";
            if (Confirm(question, "Port in use", MessageBoxIcon.Warning)) Run(app.RestartAsync(host.Job));
        }

        void StartApps(List<MfeApp> scope, string title)
        {
            var listeners = Ports.ListeningOwners();
            var toStart = scope.Where(a => !a.IsOwnAlive).ToList();
            if (toStart.Count == 0)
            {
                footer.Text = "Every app is already running from the launcher.";
                return;
            }

            var busy = toStart.Where(a => a.ForeignPortOwner(listeners) != null).ToList();
            var stopBusy = false;
            if (busy.Count > 0)
            {
                var lines = busy.Select(a => $"   •  {a.Name}  —  port {a.Port}, {Ports.Describe(a.ForeignPortOwner(listeners).Value)}");
                var answer = MessageBox.Show(FindForm(),
                    "These ports are already in use:\n\n" + string.Join("\n", lines) + "\n\n"
                    + "Yes  —  stop those processes and start the apps on their ports\n"
                    + "No  —  start only the apps whose ports are free",
                    title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (answer == DialogResult.Cancel) return;
                stopBusy = answer == DialogResult.Yes;
            }

            var restarts = new List<Task>();
            foreach (var app in toStart)
            {
                if (!busy.Contains(app)) app.Start(host.Job);
                else if (stopBusy) restarts.Add(app.RestartAsync(host.Job));
            }
            Run(Task.WhenAll(restarts));
        }

        void RestartAll()
        {
            var listeners = Ports.ListeningOwners();
            var targets = Apps.Where(a => a.IsOwnAlive || a.GetStatus(listeners) == AppStatus.Crashed).ToList();
            if (targets.Count == 0)
            {
                footer.Text = "Nothing to restart: no apps are running from the launcher.";
                return;
            }
            Run(Task.WhenAll(targets.Select(a => a.RestartAsync(host.Job))));
        }

        void CloseApps(List<MfeApp> scope, string title)
        {
            var listeners = Ports.ListeningOwners();
            var running = scope.Where(a => AliveStatuses.Contains(a.GetStatus(listeners))).ToList();
            if (running.Count == 0)
            {
                footer.Text = "Nothing to close: no apps are running.";
                return;
            }

            var external = running.Count(a => !a.IsOwnAlive);
            var question = $"Close {Theme.Plural(running.Count, "running app")}?"
                + (external > 0 ? $"\n\n{external} of them were started outside the launcher (e.g. a terminal) and will be stopped too." : "");
            if (Confirm(question, title, MessageBoxIcon.Question)) Run(Task.WhenAll(running.Select(a => a.StopAsync())));
        }

        async void ResetNx()
        {
            var apps = Apps.ToList();
            var own = apps.Where(a => a.IsOwnAlive).ToList();
            var workspaces = string.Join(", ", apps.Select(a => a.Workspace).Distinct());
            var question = $"Reset Nx and clear caches in {workspaces}?\n\n"
                + "Runs nx reset (stops the Nx daemon, deletes the .nx cache and workspace data) and deletes .angular/cache."
                + (own.Count > 0 ? $"\n\n{Theme.Plural(own.Count, "app")} started here will be stopped first." : "");
            if (!Confirm(question, "Reset Nx", MessageBoxIcon.Warning)) return;

            await Task.WhenAll(own.Select(a => a.StopAsync()));
            RunMaintenance("Resetting Nx", () => Maintenance.ResetNx(apps));
        }

        void CleanNpmCache()
        {
            const string question = "Clean the npm cache (npm cache clean --force)?\n\nThe next npm install will download every package again.";
            if (Confirm(question, "Clean npm cache", MessageBoxIcon.Warning)) RunMaintenance("Cleaning npm cache", () => Maintenance.CleanNpmCache(root));
        }

        async void RunMaintenance(string title, Func<string> work)
        {
            maintenanceRunning = true;
            footer.Text = title + "…";
            try
            {
                var result = await Task.Run(work);
                if (IsDisposed) return;
                footer.Text = $"{result}  ({DateTime.Now:HH:mm:ss})";
                host.Notify(title + " — done", result, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                footer.Text = $"{title} failed at {DateTime.Now:HH:mm:ss}.";
                MessageBox.Show(FindForm(), ex.Message, title + " failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                maintenanceRunning = false;
                RefreshStatus();
            }
        }

        /// <summary>Re-reads the apps; known apps keep their process and log, apps still running are never dropped.</summary>
        void Recheck(string reason)
        {
            List<MfeApp> found;
            try
            {
                found = AppDiscovery.Discover(root);
            }
            catch (Exception ex)
            {
                footer.Text = $"{reason} at {DateTime.Now:HH:mm:ss}, but it failed: {ex.Message}";
                return;
            }

            var current = Apps.ToDictionary(Key);
            var merged = found
                .Select(app => current.TryGetValue(Key(app), out var known) && (known.IsOwnAlive || known.Port == app.Port) ? known : app)
                .ToList();
            merged.AddRange(current.Values.Where(app => app.IsOwnAlive && !merged.Contains(app)));

            var added = found.Where(app => !current.ContainsKey(Key(app))).Select(app => app.Name).ToList();
            var removed = current.Values.Where(app => found.All(f => Key(f) != Key(app))).Select(app => app.Name).ToList();

            ShowApps(merged);
            footer.Text = $"{reason} at {DateTime.Now:HH:mm:ss}: {Summary(added, removed)}";
            if (added.Count > 0) host.Notify("New MFE apps found", string.Join(", ", added), ToolTipIcon.Info);
        }

        static string Summary(List<string> added, List<string> removed)
        {
            if (added.Count == 0 && removed.Count == 0) return "no app changes.";

            var parts = new List<string>();
            if (added.Count > 0) parts.Add("new: " + string.Join(", ", added));
            if (removed.Count > 0) parts.Add("removed: " + string.Join(", ", removed));
            return string.Join("; ", parts) + ".";
        }

        static string Key(MfeApp app) => app.WorkspaceDir + "|" + app.Name;

        void ShowApps(List<MfeApp> apps)
        {
            list.SuspendLayout();
            foreach (Control old in list.Controls.Cast<Control>().ToList()) old.Dispose();
            cards.Clear();
            groups.Clear();

            if (apps.Count == 0)
            {
                list.Controls.Add(new Label
                {
                    Text = "No Nx apps with a serve target found in\n" + root
                        + "\n\nEach app needs apps/<app>/project.json with a serve target, and node_modules must contain nx (run npm install).",
                    AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(Theme.S(4))
                });
            }

            var byRepo = apps
                .GroupBy(a => a.WorkspaceDir, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => IsRoot(g.Key) ? 0 : 1)
                .ThenBy(g => Path.GetFileName(g.Key), StringComparer.OrdinalIgnoreCase);
            foreach (var repo in byRepo)
            {
                var dir = repo.Key;
                var tag = IsRoot(dir) ? "Main repo" : Git.IsSubmodule(dir) ? "Submodule" : "Nested workspace";
                var header = new RepoHeader(Path.GetFileName(dir), tag, Git.Branch(dir), tip)
                {
                    Collapsed = state.Collapsed.Contains(dir),
                    Margin = new Padding(0, groups.Count == 0 ? 0 : Theme.S(14), 0, Theme.S(8))
                };
                var group = new RepoGroup(dir, header);
                header.Toggled += () => SetCollapsed(group, !header.Collapsed);
                header.StartClicked += () => StartApps(group.Apps, "Start " + Path.GetFileName(dir));
                header.CloseClicked += () => CloseApps(group.Apps, "Close " + Path.GetFileName(dir));
                list.Controls.Add(header);
                groups.Add(group);

                foreach (var app in repo)
                {
                    app.Failed -= OnAppFailed;
                    app.Failed += OnAppFailed;
                    var card = new AppCard(app, tip, OnStart, c => Run(c.App.RestartAsync(host.Job)), c => Run(c.App.StopAsync()), c => ShowLogs(c.App))
                    {
                        Visible = !header.Collapsed
                    };
                    cards.Add(card);
                    group.Cards.Add(card);
                    list.Controls.Add(card);
                }
            }
            list.ResumeLayout();
            RefreshStatus();
        }

        bool IsRoot(string dir) => string.Equals(dir.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        void SetCollapsed(RepoGroup group, bool value)
        {
            if (value) state.Collapsed.Add(group.Dir);
            else state.Collapsed.Remove(group.Dir);
            list.SuspendLayout();
            group.Header.Collapsed = value;
            group.Cards.ForEach(c => c.Visible = !value);
            list.ResumeLayout();
        }

        void SetAllCollapsed(bool value) => groups.ForEach(g => SetCollapsed(g, value));

        void RefreshStatus()
        {
            if (IsDisposed) return;
            var listeners = Ports.ListeningOwners();
            var statuses = cards.ToDictionary(c => c, c => c.App.GetStatus(listeners));
            foreach (var pair in statuses) pair.Key.Update(pair.Value, pair.Key.App.ForeignPortOwner(listeners));

            bool Is(AppStatus status, params AppStatus[] wanted) => wanted.Contains(status);
            foreach (var group in groups)
            {
                var states = group.Cards.Select(c => statuses[c]).ToList();
                group.Header.SetState(
                    states.Count,
                    states.Count(s => Is(s, AppStatus.Running, AppStatus.External)),
                    states.Count(s => Is(s, AppStatus.Error, AppStatus.Crashed)),
                    canStart: group.Cards.Any(c => !c.App.IsOwnAlive),
                    canClose: states.Any(s => AliveStatuses.Contains(s)));
            }

            var all = statuses.Values.ToList();
            var parts = new List<string>
            {
                $"{Theme.Plural(cards.Count, "app")} in {Theme.Plural(groups.Count, "repo")}",
                $"{all.Count(s => Is(s, AppStatus.Running, AppStatus.External))} running"
            };
            var failed = all.Count(s => Is(s, AppStatus.Error, AppStatus.Crashed));
            if (failed > 0) parts.Add($"{failed} with errors");
            subtitle.Text = string.Join("  ·  ", parts);
        }

        async void Run(Task action)
        {
            pending.Add(action);
            RefreshStatus();
            try
            {
                await action;
            }
            finally
            {
                pending.Remove(action);
                RefreshStatus();
            }
        }

        void ShowLogs(MfeApp app)
        {
            if (!state.LogForms.TryGetValue(app, out var form) || form.IsDisposed)
            {
                form = new LogForm(app) { Icon = FindForm()?.Icon };
                state.LogForms[app] = form;
                form.Show();
            }
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
        }

        bool Confirm(string question, string title, MessageBoxIcon icon) =>
            MessageBox.Show(FindForm(), question, title, MessageBoxButtons.OKCancel, icon) == DialogResult.OK;

        static string Shorten(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";

        sealed class RepoGroup
        {
            public RepoGroup(string dir, RepoHeader header)
            {
                Dir = dir;
                Header = header;
            }

            public string Dir { get; }
            public RepoHeader Header { get; }
            public List<AppCard> Cards { get; } = new List<AppCard>();
            public List<MfeApp> Apps => Cards.Select(c => c.App).ToList();
        }
    }

    /// <summary>Section title above a repo's apps: chevron, name, tag, branch, counts, and Start/Close for the repo.</summary>
    sealed class RepoHeader : Control
    {
        readonly string branch;
        readonly Pill tag = new Pill { MinWidth = 0 };
        readonly FlatButton start = new FlatButton("Start", Theme.GlyphPlay, ButtonKind.Secondary);
        readonly FlatButton close = new FlatButton("Close", Theme.GlyphStop, ButtonKind.Danger);
        string counts = "";
        bool failing, collapsed, hover;

        public RepoHeader(string name, string tagText, string branch, ToolTip tip)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = name;
            this.branch = branch;
            BackColor = Theme.Background;
            Height = Theme.S(42);
            Cursor = Cursors.Hand;
            tag.Set(Theme.Link, tagText);
            tag.Cursor = Cursors.Hand;
            tag.MouseClick += (_, e) => OnMouseClick(e);
            start.Click += (_, _) => StartClicked?.Invoke();
            close.Click += (_, _) => CloseClicked?.Invoke();
            tip.SetToolTip(this, "Click to collapse or expand " + name);
            tip.SetToolTip(start, $"Start every app in {name} that isn't running here");
            tip.SetToolTip(close, $"Close every running app in {name}");
            Controls.AddRange(new Control[] { tag, start, close });
        }

        public event Action Toggled;
        public event Action StartClicked;
        public event Action CloseClicked;

        public bool Collapsed
        {
            get => collapsed;
            set
            {
                if (value == collapsed) return;
                collapsed = value;
                Invalidate();
            }
        }

        public void SetState(int apps, int running, int failed, bool canStart, bool canClose)
        {
            var text = $"{Theme.Plural(apps, "app")}  ·  {running} running" + (failed > 0 ? $"  ·  {failed} with errors" : "");
            start.Enabled = canStart;
            close.Enabled = canClose;
            if (text == counts) return;
            counts = text;
            failing = failed > 0;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = ClientRectangle.Contains(PointToClient(Cursor.Position)); Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left) Toggled?.Invoke();
        }

        int TitleLeft => Theme.S(34);

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var right = Width - Theme.S(8);
            foreach (var button in new Control[] { close, start })
            {
                button.Location = new Point(right - button.Width, (Height - button.Height) / 2);
                right = button.Left - Theme.S(6);
            }
            var titleWidth = TextRenderer.MeasureText(Text, Theme.Heading).Width;
            tag.Location = new Point(TitleLeft + titleWidth + Theme.S(8), (Height - tag.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hover)
            {
                using (var path = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), Theme.S(8)))
                using (var brush = new SolidBrush(Theme.Blend(Theme.BrandTint, Theme.Background, 0.2f)))
                {
                    g.FillPath(brush, path);
                }
            }

            const TextFormatFlags middle = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            if (Theme.Glyphs != null)
            {
                var chevron = collapsed ? Theme.GlyphChevronRight : Theme.GlyphChevronDown;
                TextRenderer.DrawText(g, chevron, Theme.Glyphs, new Rectangle(Theme.S(10), 0, Theme.S(18), Height), Theme.Link, middle);
            }
            TextRenderer.DrawText(g, Text, Theme.Heading, new Rectangle(TitleLeft, 0, Width, Height), Theme.Link, middle);

            var countsRight = start.Left - Theme.S(14);
            var countsWidth = TextRenderer.MeasureText(counts, Theme.Small).Width;
            TextRenderer.DrawText(g, counts, Theme.Small, new Rectangle(countsRight - countsWidth, 0, countsWidth, Height),
                failing ? Theme.Danger : Theme.Muted, middle);

            if (branch != null)
            {
                var left = tag.Right + Theme.S(12);
                var width = countsRight - countsWidth - Theme.S(16) - left;
                if (width > 0) TextRenderer.DrawText(g, "on " + branch, Theme.Small, new Rectangle(left, 0, width, Height), Theme.Muted, middle);
            }

            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, Theme.S(10), Height - 1, Width - Theme.S(10), Height - 1);
        }
    }
}
