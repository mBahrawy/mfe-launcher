using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MfeLauncher
{
    /// <summary>The start screen: a card per saved project, plus a card to add one.</summary>
    sealed class HomeView : UserControl
    {
        const int TileMinWidth = 290;
        const int TileHeight = 134;
        const int Gap = 14;

        readonly ProjectStore store;
        readonly ToolTip tip;
        readonly Label subtitle = new Label { AutoSize = true, Font = Theme.Body, ForeColor = Color.FromArgb(225, 210, 240), BackColor = Color.Transparent };
        readonly Label footer = new Label();
        readonly FlowLayoutPanel grid = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, AutoScroll = true, BackColor = Theme.Background
        };

        public HomeView(ProjectStore store, ToolTip tip)
        {
            this.store = store;
            this.tip = tip;
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            grid.Padding = new Padding(Theme.S(22), Theme.S(20), Theme.S(8), Theme.S(8));
            grid.Resize += (_, _) => SizeTiles();

            Controls.Add(grid);
            Controls.Add(Ui.FooterBar(footer));
            Controls.Add(BuildHeader());
            footer.Text = "Tip: drop a workspace folder anywhere on this window to add it.";
            AcceptDrops(this);
            Reload();
        }

        /// <summary>Raised when the user picks a project to open.</summary>
        public event Action<Project> OpenRequested;

        /// <summary>Raised by the sun/moon button in the header.</summary>
        public event Action ThemeToggleRequested;

        public void Reload(Project highlight = null)
        {
            grid.SuspendLayout();
            foreach (Control old in grid.Controls.Cast<Control>().ToList()) old.Dispose();

            var projects = store.Projects.OrderByDescending(p => p.SortKey).ToList();
            foreach (var project in projects)
            {
                var tile = new ProjectTile(project, tip, highlight == project);
                tile.OpenClicked += () => Open(project);
                tile.RemoveClicked += () => Remove(project);
                grid.Controls.Add(tile);
                AcceptDrops(tile);
            }
            var add = new AddTile();
            Ui.OnClickAnywhere(add, AddProject);
            grid.Controls.Add(add);
            AcceptDrops(add);

            grid.ResumeLayout();
            SizeTiles();
            subtitle.Text = projects.Count == 0
                ? "Add the root folder of an Nx workspace (the one with nx.json) to get started."
                : $"{Theme.Plural(projects.Count, "project")}  ·  open one to run its micro-frontends";
        }

        public void AddProject()
        {
            var folder = FolderPicker.Pick(FindForm(), "Choose the root folder of an Nx workspace", "Add project");
            if (folder != null) AddFolder(folder);
        }

        Control BuildHeader()
        {
            var header = new GradientPanel { Dock = DockStyle.Top, Height = Theme.S(124) };
            var eyebrow = new Label { Text = "MFE LAUNCHER  " + Theme.Version, AutoSize = true, Font = Theme.Small, ForeColor = Color.FromArgb(200, 180, 225), BackColor = Color.Transparent };
            var title = new Label { Text = "Your projects", AutoSize = true, Font = Theme.Display, ForeColor = Color.White, BackColor = Color.Transparent };
            var add = new FlatButton("Add project", Theme.GlyphAdd, ButtonKind.Light);
            add.Click += (_, _) => AddProject();
            tip.SetToolTip(add, "Add an Nx workspace folder to this list (Ctrl+O)");
            var theme = Ui.ThemeButton(tip, () => ThemeToggleRequested?.Invoke());

            header.Controls.AddRange(new Control[] { eyebrow, title, subtitle, add, theme });
            header.Layout += (_, _) =>
            {
                var left = Theme.S(24);
                eyebrow.Location = new Point(left, Theme.S(18));
                title.Location = new Point(left - Theme.S(3), eyebrow.Bottom + Theme.S(2));
                subtitle.Location = new Point(left, title.Bottom + Theme.S(4));
                theme.Location = new Point(header.Width - Theme.S(24) - theme.Width, (header.Height - theme.Height) / 2);
                add.Location = new Point(theme.Left - Theme.S(8) - add.Width, theme.Top);
            };
            AcceptDrops(header);
            return header;
        }

        void SizeTiles()
        {
            var gap = Theme.S(Gap);
            var available = grid.ClientSize.Width - grid.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
            var columns = Math.Max(1, (available + gap) / (Theme.S(TileMinWidth) + gap));
            var width = Math.Max(Theme.S(200), available / columns - gap);
            foreach (Control tile in grid.Controls)
            {
                tile.Size = new Size(width, Theme.S(TileHeight));
                tile.Margin = new Padding(0, 0, gap, gap);
            }
        }

        void Open(Project project)
        {
            if (!project.Exists)
            {
                var question = $"{project.Path}\n\nThis folder no longer has an nx.json (it was moved or deleted). Remove it from the list?";
                if (MessageBox.Show(FindForm(), question, "Project not found", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    store.Remove(project);
                    Reload();
                }
                return;
            }
            OpenRequested?.Invoke(project);
        }

        void Remove(Project project)
        {
            var question = $"Remove {project.Name} from your projects?\n\nThe folder itself isn't touched; you can add it again any time.";
            if (MessageBox.Show(FindForm(), question, "Remove project", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            store.Remove(project);
            Reload();
            footer.Text = $"Removed {project.Name} from the list.";
        }

        void AddFolder(string folder)
        {
            var root = ProjectStore.FindWorkspaceRoot(folder);
            if (root == null)
            {
                MessageBox.Show(FindForm(),
                    $"{folder}\n\nThis isn't an Nx workspace: no nx.json was found in it or its parent folders.\nChoose the folder that contains nx.json.",
                    "Not an Nx workspace", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var known = store.Find(root) != null;
            var project = store.Add(root);
            Reload(project);
            footer.Text = known ? $"{project.Name} is already in your projects." : $"Added {project.Name}. Click its card to open it.";
        }

        void AcceptDrops(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += (_, e) => e.Effect = DroppedFolder(e) != null ? DragDropEffects.Link : DragDropEffects.None;
            control.DragDrop += (_, e) =>
            {
                var folder = DroppedFolder(e);
                if (folder != null) BeginInvoke((Action)(() => AddFolder(folder)));
            };
            foreach (Control child in control.Controls)
            {
                if (!child.AllowDrop) AcceptDrops(child);
            }
        }

        static string DroppedFolder(DragEventArgs e)
        {
            if (!(e.Data.GetData(DataFormats.FileDrop) is string[] paths) || paths.Length != 1) return null;
            var path = paths[0];
            return Directory.Exists(path) ? path : File.Exists(path) ? Path.GetDirectoryName(path) : null;
        }
    }

    /// <summary>One saved project: initials, name, path, repo and app counts, last opened.</summary>
    sealed class ProjectTile : Card
    {
        readonly Avatar avatar;
        readonly Label name = new Label { AutoSize = false, AutoEllipsis = true, Font = Theme.Heading, ForeColor = Theme.Text, BackColor = Theme.Card };
        readonly Label path = new Label { AutoSize = false, AutoEllipsis = true, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Card };
        readonly Label stats = new Label { AutoSize = false, AutoEllipsis = true, Font = Theme.Small, BackColor = Theme.Card };
        readonly Label opened = new Label { AutoSize = true, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Theme.Card };
        readonly FlatButton remove = new FlatButton("", Theme.GlyphRemove, ButtonKind.Quiet);
        readonly bool highlighted;

        public ProjectTile(Project project, ToolTip tip, bool highlighted)
        {
            this.highlighted = highlighted;
            Cursor = Cursors.Hand;
            avatar = new Avatar(project.Name) { Dimmed = !project.Exists, Cursor = Cursors.Hand };
            name.Text = project.Name;
            path.Text = project.Path;
            remove.Size = new Size(Theme.S(28), Theme.S(28));
            remove.Click += (_, _) => RemoveClicked?.Invoke();
            tip.SetToolTip(remove, "Remove from the list");
            tip.SetToolTip(path, project.Path);

            var (text, failed) = Describe(project);
            stats.Text = text;
            stats.ForeColor = failed ? Theme.Danger : Theme.Link;
            opened.Text = project.LastOpened is DateTime when ? "Opened " + Ui.Ago(when) : "Not opened yet";
            if (highlighted) Accent = Theme.Link;

            Controls.AddRange(new Control[] { avatar, name, path, stats, opened, remove });
            Ui.OnClickAnywhere(this, () => OpenClicked?.Invoke(), BuildMenu(project));
            TrackHover(this);
        }

        public event Action OpenClicked;
        public event Action RemoveClicked;

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            var pad = Theme.S(18);
            avatar.Location = new Point(pad, pad);
            remove.Location = new Point(Width - Theme.S(10) - remove.Width, Theme.S(10));

            var textLeft = avatar.Right + Theme.S(14);
            var textWidth = Math.Max(0, remove.Left - Theme.S(4) - textLeft);
            name.SetBounds(textLeft, pad - Theme.S(2), textWidth, Theme.Heading.Height + Theme.S(4));
            path.SetBounds(textLeft, name.Bottom, Math.Max(0, Width - pad - textLeft), Theme.Small.Height + Theme.S(4));

            var rowTop = Height - Theme.S(36);
            opened.Location = new Point(Width - pad - opened.Width, rowTop);
            stats.SetBounds(pad, rowTop, Math.Max(0, opened.Left - Theme.S(10) - pad), opened.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, Theme.S(18), Height - Theme.S(46), Width - Theme.S(18), Height - Theme.S(46));
        }

        static (string Text, bool Failed) Describe(Project project)
        {
            if (!project.Exists) return ("Folder not found", true);
            try
            {
                var apps = AppDiscovery.Discover(project.Path);
                if (apps.Count == 0) return ("No apps found (run npm install?)", true);
                var repos = apps.Select(a => a.WorkspaceDir).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                return ($"{Theme.Plural(repos, "repo")}  ·  {Theme.Plural(apps.Count, "app")}", false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException)
            {
                return ("Couldn't read the workspace", true);
            }
        }

        ContextMenuStrip BuildMenu(Project project)
        {
            var menu = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new MenuColors()), ForeColor = Theme.Text, Font = Theme.Body };
            menu.ImageScalingSize = new Size(Theme.S(16), Theme.S(16));
            menu.Items.Add("Open", Theme.GlyphImage(Theme.GlyphPlay, Theme.Link), (_, _) => OpenClicked?.Invoke());
            menu.Items.Add("Open folder in Explorer", Theme.GlyphImage(Theme.GlyphFolder, Theme.Text), (_, _) =>
            {
                if (Directory.Exists(project.Path)) Process.Start("explorer.exe", $"\"{project.Path}\"");
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Remove from list", Theme.GlyphImage(Theme.GlyphRemove, Theme.Danger), (_, _) => RemoveClicked?.Invoke());
            Disposed += (_, _) => menu.Dispose();
            return menu;
        }

        void TrackHover(Control control)
        {
            control.MouseEnter += (_, _) => SetHover(true);
            control.MouseLeave += (_, _) => SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
            foreach (Control child in control.Controls) TrackHover(child);
        }

        void SetHover(bool hover)
        {
            var accent = hover ? Theme.Link : highlighted ? Theme.Blend(Theme.Link, Theme.Card, 0.4f) : Color.Empty;
            if (accent == Accent) return;
            Accent = accent;
            Stripe = hover ? Theme.Link : Color.Empty;
            Invalidate();
        }
    }

    /// <summary>Dashed "add a project" card at the end of the grid.</summary>
    sealed class AddTile : Control
    {
        bool hover;

        public AddTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(1, 1, Width - 3, Height - 3);
            using (var path = Theme.RoundedRect(bounds, Theme.S(10)))
            using (var fill = new SolidBrush(hover ? Theme.BrandTint : Theme.Background))
            using (var pen = new Pen(hover ? Theme.Link : Theme.Blend(Theme.Link, Theme.Background, 0.6f), 1.5f) { DashStyle = DashStyle.Dash })
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            var center = Height / 2;
            const TextFormatFlags centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            if (Theme.Glyphs != null)
            {
                using (var glyph = new Font(Theme.Glyphs.FontFamily, 14f))
                {
                    TextRenderer.DrawText(g, Theme.GlyphAdd, glyph, new Rectangle(0, center - Theme.S(40), Width, Theme.S(30)), Theme.Link, centered);
                }
            }
            TextRenderer.DrawText(g, "Add project", Theme.Strong, new Rectangle(0, center - Theme.S(8), Width, Theme.S(24)), Theme.Link, centered);
            TextRenderer.DrawText(g, "Pick or drop an Nx workspace folder", Theme.Small, new Rectangle(0, center + Theme.S(16), Width, Theme.S(20)), Theme.Muted, centered);
        }
    }
}
