using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MfeLauncher
{
    enum ButtonKind { Primary, Secondary, Danger, Ghost, Light, Console, Quiet }

    /// <summary>Flat rounded button with an optional Segoe MDL2 glyph, hover and pressed states.</summary>
    sealed class FlatButton : Control
    {
        readonly ButtonKind kind;
        readonly string glyph;
        readonly Image image;
        bool hover, pressed;

        /// <summary>A button showing <paramref name="image"/> (e.g. an app's icon) where others show a glyph.</summary>
        public FlatButton(string text, Image image, string fallbackGlyph, ButtonKind kind) : this(text, image == null ? fallbackGlyph : null, kind)
        {
            this.image = image;
            Size = PreferredSize;
        }

        public FlatButton(string text, string glyph, ButtonKind kind)
        {
            Text = text;
            this.glyph = glyph;
            this.kind = kind;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = PreferredSize;
        }

        bool HasGlyph => image != null || (glyph != null && Theme.Glyphs != null);
        bool HasText => !string.IsNullOrEmpty(Text);

        public override Size GetPreferredSize(Size proposed)
        {
            if (!HasText) return new Size(Theme.S(36), Theme.S(32));

            var textWidth = TextRenderer.MeasureText(Text, Font).Width;
            var glyphWidth = HasGlyph ? Theme.S(18) : 0;
            return new Size(textWidth + glyphWidth + Theme.S(22), Theme.S(32));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var (fill, border, fore) = Colors();
            if (!Enabled)
            {
                var back = kind == ButtonKind.Ghost || kind == ButtonKind.Light ? Theme.Brand : kind == ButtonKind.Console ? Theme.ConsoleBar : Theme.Card;
                fill = fill.A == 0 ? fill : Theme.Blend(fill, back, 0.6f);
                border = border.A == 0 ? border : Theme.Blend(border, back, 0.5f);
                fore = Theme.Blend(fore, back, 0.6f);
            }

            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(bounds, Theme.S(6)))
            {
                if (fill.A > 0) using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (border.A > 0) using (var pen = new Pen(border)) g.DrawPath(pen, path);
            }

            const TextFormatFlags centered = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding;
            if (!HasText)
            {
                if (HasGlyph) DrawGlyph(g, ClientRectangle, fore, centered);
                return;
            }

            var textSize = TextRenderer.MeasureText(Text, Font);
            var glyphWidth = HasGlyph ? Theme.S(18) : 0;
            var x = (Width - textSize.Width - glyphWidth) / 2;
            if (HasGlyph) DrawGlyph(g, new Rectangle(x, 0, Theme.S(16), Height), fore, centered);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x + glyphWidth, 0, textSize.Width, Height), fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
        }

        void DrawGlyph(Graphics g, Rectangle area, Color fore, TextFormatFlags centered)
        {
            if (image == null)
            {
                TextRenderer.DrawText(g, glyph, Theme.Glyphs, area, fore, centered);
                return;
            }

            var size = Theme.S(16);
            var bounds = new Rectangle(area.X + (area.Width - size) / 2, area.Y + (area.Height - size) / 2, size, size);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (Enabled) g.DrawImage(image, bounds);
            else ControlPaint.DrawImageDisabled(g, image, bounds.X, bounds.Y, Color.Transparent);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) image?.Dispose();
            base.Dispose(disposing);
        }

        (Color Fill, Color Border, Color Fore) Colors()
        {
            var active = Enabled && (hover || pressed);
            switch (kind)
            {
                case ButtonKind.Primary:
                    return (pressed ? Theme.Brand : active ? Theme.BrandHover : Theme.Brand, Color.Empty, Color.White);
                case ButtonKind.Danger:
                    return (active ? Theme.DangerTint : Theme.Card, active ? Theme.Danger : Theme.Border, Theme.Danger);
                case ButtonKind.Ghost:
                    return (Color.FromArgb(active ? 70 : 40, Color.White), Color.FromArgb(90, Color.White), Color.White);
                case ButtonKind.Light:
                    return (active ? Color.FromArgb(246, 242, 251) : Color.White, Color.Empty, Theme.Brand);
                case ButtonKind.Console:
                    return (active ? Color.FromArgb(60, 60, 72) : Color.FromArgb(46, 46, 56), Color.Empty, Theme.ConsoleText);
                case ButtonKind.Quiet:
                    return (active ? Theme.DangerTint : Color.Empty, Color.Empty, active ? Theme.Danger : Theme.Muted);
                default:
                    return (active ? Theme.BrandTint : Theme.Card, active ? Theme.Link : Theme.Border, active ? Theme.Link : Theme.Text);
            }
        }
    }

    /// <summary>Status dot with a soft halo; pulses while the app is starting or stopping.</summary>
    sealed class Lamp : Control
    {
        Color color = Color.Gray;
        bool pulse, dim;

        public Lamp()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(Theme.S(22), Theme.S(22));
        }

        public void Set(Color value, bool pulsing)
        {
            if (value == color && pulsing == pulse) return;
            color = value;
            pulse = pulsing;
            dim = false;
            Invalidate();
        }

        public void Tick()
        {
            if (!pulse) return;
            dim = !dim;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var halo = Math.Min(Width, Height) - 1f;
            var dot = halo * 0.5f;
            using (var haloBrush = new SolidBrush(Color.FromArgb(dim ? 20 : 55, color)))
            using (var dotBrush = new SolidBrush(dim ? Theme.Blend(color, Theme.Card, 0.45f) : color))
            {
                g.FillEllipse(haloBrush, 0, 0, halo, halo);
                g.FillEllipse(dotBrush, (halo - dot) / 2, (halo - dot) / 2, dot, dot);
            }
        }
    }

    /// <summary>Rounded status badge: tinted background, coloured text.</summary>
    sealed class Pill : Control
    {
        Color color = Color.Gray;

        public Pill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI Semibold", 8.5f);
            Size = new Size(Theme.S(96), Theme.S(24));
        }

        /// <summary>Status pills keep one width so they line up; tag pills fit their text.</summary>
        public int MinWidth { get; set; } = Theme.S(96);

        public void Set(Color value, string text)
        {
            if (value == color && text == Text) return;
            color = value;
            Text = text;
            Width = Math.Max(MinWidth, TextRenderer.MeasureText(text, Font).Width + Theme.S(18));
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.RoundedRect(new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f))
            using (var brush = new SolidBrush(Theme.Blend(color, Theme.Card, Theme.Dark ? 0.8f : 0.86f)))
            {
                g.FillPath(brush, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>White rounded card drawn on the window background; children sit inside its padding.</summary>
    class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
        }

        /// <summary>Border colour; empty for the default hairline.</summary>
        public Color Accent { get; set; } = Color.Empty;

        /// <summary>Colour of the bar along the left edge; empty for none.</summary>
        public Color Stripe { get; set; } = Color.Empty;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(bounds, Theme.S(10)))
            using (var fill = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Accent.IsEmpty ? Theme.Border : Accent, Accent.IsEmpty ? 1f : 1.5f))
            {
                g.FillPath(fill, path);
                if (!Stripe.IsEmpty)
                {
                    g.SetClip(path);
                    using (var stripe = new SolidBrush(Stripe)) g.FillRectangle(stripe, 0, 0, Theme.S(4), Height);
                    g.ResetClip();
                }
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>The brand gradient behind the headers, with two soft rings on the right.</summary>
    sealed class GradientPanel : Panel
    {
        public GradientPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var brush = new LinearGradientBrush(ClientRectangle, Theme.Brand, Theme.BrandDeep, LinearGradientMode.Horizontal))
            {
                g.FillRectangle(brush, ClientRectangle);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var ring = new SolidBrush(Color.FromArgb(14, Color.White)))
            {
                var big = Height * 2.2f;
                g.FillEllipse(ring, Width - big * 0.62f, -big * 0.45f, big, big);
                var small = Height * 1.3f;
                g.FillEllipse(ring, Width - big * 0.62f - small * 0.55f, Height - small * 0.42f, small, small);
            }
        }
    }

    /// <summary>A vertical list whose children always span its width, resizing with the window.</summary>
    sealed class StackList : FlowLayoutPanel
    {
        public StackList()
        {
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            AutoScroll = true;
            DoubleBuffered = true;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            var width = ClientSize.Width - Padding.Horizontal;
            foreach (Control child in Controls)
            {
                var childWidth = Math.Max(0, width - child.Margin.Horizontal);
                if (child.Width != childWidth) child.Width = childWidth;
            }
            base.OnLayout(e);
        }
    }

    /// <summary>Rounded square with a project's initials on the brand gradient.</summary>
    sealed class Avatar : Control
    {
        public Avatar(string name)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Text = Initials(name);
            Size = new Size(Theme.S(48), Theme.S(48));
        }

        public bool Dimmed { get; set; }

        static string Initials(string name)
        {
            var words = name.Split(new[] { '-', '_', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "?";
            var first = char.ToUpperInvariant(words[0][0]).ToString();
            return words.Length == 1 ? first : first + char.ToUpperInvariant(words[words.Length - 1][0]);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(0, 0, Width - 1, Height - 1);
            var from = Dimmed ? Color.FromArgb(170, 174, 184) : Theme.Brand;
            var to = Dimmed ? Color.FromArgb(200, 203, 211) : Theme.BrandDeep;
            using (var path = Theme.RoundedRect(bounds, Theme.S(12)))
            using (var brush = new LinearGradientBrush(ClientRectangle, from, to, LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(brush, path);
            }
            TextRenderer.DrawText(g, Text, Theme.Initials, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    static class Ui
    {
        /// <summary>The header's sun/moon button: shows the mode a click switches to.</summary>
        public static FlatButton ThemeButton(ToolTip tip, Action onClick)
        {
            var button = new FlatButton("", Theme.Dark ? Theme.GlyphSun : Theme.GlyphMoon, ButtonKind.Ghost);
            button.Click += (_, _) => onClick();
            tip.SetToolTip(button, (Theme.Dark ? "Switch to light mode" : "Switch to dark mode") + " (Ctrl+Shift+D)");
            return button;
        }

        /// <summary>The thin status bar at the bottom of a screen: a message on the left, the version on the right.</summary>
        public static Panel FooterBar(Label message)
        {
            var bar = new Panel { Dock = DockStyle.Bottom, Height = Theme.S(32), Padding = new Padding(Theme.S(20), 0, Theme.S(20), Theme.S(4)) };
            var version = new Label
            {
                Text = "MFE Launcher " + Theme.Version, AutoSize = true, Dock = DockStyle.Right, Font = Theme.Small,
                ForeColor = Theme.Blend(Theme.Muted, Theme.Background, 0.35f), TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, Theme.S(7), 0, 0)
            };
            message.AutoSize = false;
            message.Dock = DockStyle.Fill;
            message.Font = Theme.Small;
            message.ForeColor = Theme.Muted;
            message.TextAlign = ContentAlignment.MiddleLeft;
            message.AutoEllipsis = true;
            bar.Controls.Add(message);
            bar.Controls.Add(version);
            return bar;
        }

        /// <summary>Runs the handler for a left click on the control or any of its children, except buttons.</summary>
        public static void OnClickAnywhere(Control control, Action handler, ContextMenuStrip menu = null)
        {
            control.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) handler(); };
            if (menu != null) control.ContextMenuStrip = menu;
            foreach (Control child in control.Controls)
            {
                if (!(child is FlatButton)) OnClickAnywhere(child, handler, menu);
            }
        }

        public static string Ago(DateTime when)
        {
            var span = DateTime.Now - when;
            if (span.TotalMinutes < 1) return "just now";
            if (span.TotalHours < 1) return Theme.Plural((int)span.TotalMinutes, "minute") + " ago";
            if (span.TotalDays < 1) return Theme.Plural((int)span.TotalHours, "hour") + " ago";
            if (span.TotalDays < 30) return Theme.Plural((int)span.TotalDays, "day") + " ago";
            return when.ToString("d MMM yyyy");
        }
    }

    /// <summary>Flat light menu with a brand-tinted hover, matching the cards.</summary>
    sealed class MenuColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.BrandTint;
        public override Color MenuItemBorder => Theme.BrandTint;
        public override Color MenuBorder => Theme.Border;
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Card;
    }
}
