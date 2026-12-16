using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MfeLauncher
{
    /// <summary>The window: shows the project list, or one project's apps, and owns what outlives a screen (job object, tray).</summary>
    sealed class MainForm : Form, IProjectHost
    {
        readonly ProjectStore store;
        readonly ToolTip tip = new ToolTip();
        readonly NotifyIcon tray = new NotifyIcon();
        HomeView home;
        ProjectView projectView;
        Project currentProject;
        Action balloonClicked;

        public MainForm(ProjectStore store, Project openFirst)
        {
            this.store = store;
            Theme.Dark = store.DarkMode ?? Theme.SystemPrefersDark();
            Icon = Theme.AppIcon(32);
            Font = Theme.Body;
            BackColor = Theme.Background;
            StartPosition = FormStartPosition.CenterScreen;
            var area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Theme.S(1000), area.Width - Theme.S(40)), Math.Min(Theme.S(760), (int)(area.Height * 0.88)));
            MinimumSize = new Size(Theme.S(760), Theme.S(480));

            tray.Icon = Theme.AppIcon(16);
            tray.Text = "MFE Launcher";
            tray.Visible = true;
            tray.BalloonTipClicked += (_, _) => { BringToFront(this); balloonClicked?.Invoke(); };
            tray.BalloonTipClosed += (_, _) => balloonClicked = null;
            tray.DoubleClick += (_, _) => BringToFront(this);

            if (openFirst != null && openFirst.Exists) OpenProject(openFirst);
            else ShowHome();
        }

        public ProcessJob Job { get; } = new ProcessJob();

        public void Notify(string title, string text, ToolTipIcon icon, Action onClick = null)
        {
            balloonClicked = onClick;
            tray.ShowBalloonTip(icon == ToolTipIcon.Error ? 8000 : 4000, title, text, icon);
        }

        /// <summary>Switches light/dark, remembers it, and rebuilds the current screen (running apps and log windows stay).</summary>
        public void ToggleTheme()
        {
            if (projectView != null && !projectView.CanRebuild) return;

            Theme.Dark = !Theme.Dark;
            store.SetDarkMode(Theme.Dark);
            BackColor = Theme.Background;
            Theme.ApplyTitleBar(this, Theme.Dark);

            if (projectView == null)
            {
                ShowHome();
                return;
            }
            var (apps, state) = projectView.Snapshot();
            ShowProject(currentProject, apps, state);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyTitleBar(this, Theme.Dark);
        }

        public void FlashIfInactive()
        {
            if (ContainsFocus) return;
            const uint flashTrayUntilForeground = 0x2 | 0xC;
            var info = new FlashInfo { Size = (uint)Marshal.SizeOf(typeof(FlashInfo)), Window = Handle, Flags = flashTrayUntilForeground };
            FlashWindowEx(ref info);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            var running = projectView?.RunningCount ?? 0;
            if (running > 0 && MessageBox.Show(this, $"Stop {Theme.Plural(running, "running app")} and exit?", Text,
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
            {
                e.Cancel = true;
                return;
            }
            // The job object kills every started process tree once this process exits.
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.Left) && projectView != null)
            {
                projectView.GoBack();
                return true;
            }
            if (keyData == (Keys.Control | Keys.Shift | Keys.D))
            {
                ToggleTheme();
                return true;
            }
            if (keyData == (Keys.Control | Keys.O) && home != null)
            {
                home.AddProject();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ShowHome()
        {
            store.Refresh();
            var view = new HomeView(store, tip);
            view.OpenRequested += OpenProject;
            view.ThemeToggleRequested += ToggleTheme;
            Swap(view);
            home = view;
            projectView = null;
            currentProject = null;
            Text = "MFE Launcher";
            tray.Text = Text;
        }

        void OpenProject(Project project)
        {
            List<MfeApp> apps;
            try
            {
                apps = AppDiscovery.Discover(project.Path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Couldn't read {project.Name}:\n\n{ex.Message}", "Open project", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if (home == null) ShowHome();
                return;
            }

            store.MarkOpened(project);
            ShowProject(project, apps, null);
        }

        void ShowProject(Project project, List<MfeApp> apps, ProjectViewState state)
        {
            var view = new ProjectView(project, apps, this, tip, state);
            view.BackRequested += () => BeginInvoke((Action)ShowHome);
            Swap(view);
            projectView = view;
            currentProject = project;
            home = null;
            Text = project.Name + " — MFE Launcher";
            tray.Text = Text.Length > 63 ? Text.Substring(0, 63) : Text;
        }

        void Swap(Control view)
        {
            SuspendLayout();
            var old = Controls.Cast<Control>().ToList();
            Controls.Add(view);
            foreach (var control in old)
            {
                Controls.Remove(control);
                control.Dispose();
            }
            ResumeLayout();
        }

        static void BringToFront(Form form)
        {
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Show();
            form.Activate();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FlashInfo
        {
            public uint Size;
            public IntPtr Window;
            public uint Flags;
            public uint Count;
            public uint Timeout;
        }

        [DllImport("user32.dll")]
        static extern bool FlashWindowEx(ref FlashInfo info);
    }
}
