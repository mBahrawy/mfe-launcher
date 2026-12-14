using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;

namespace MfeLauncher
{
    static class Theme
    {
        public static readonly Color Brand = Color.FromArgb(79, 0, 141);
        public static readonly Color BrandHover = Color.FromArgb(99, 22, 165);
        public static readonly Color BrandDeep = Color.FromArgb(124, 40, 196);
        /// <summary>Dark palette on; screens built after a switch pick it up (MainForm rebuilds the current one).</summary>
        public static bool Dark { get; set; }

        public static Color BrandTint => Dark ? Color.FromArgb(52, 38, 74) : Color.FromArgb(246, 242, 251);
        public static Color Background => Dark ? Color.FromArgb(22, 23, 29) : Color.FromArgb(243, 244, 248);
        public static Color Card => Dark ? Color.FromArgb(33, 34, 43) : Color.White;
        public static Color Border => Dark ? Color.FromArgb(54, 56, 69) : Color.FromArgb(226, 228, 235);
        public static Color Text => Dark ? Color.FromArgb(234, 235, 241) : Color.FromArgb(28, 31, 38);
        public static Color Muted => Dark ? Color.FromArgb(150, 155, 171) : Color.FromArgb(110, 116, 130);
        public static Color Danger => Dark ? Color.FromArgb(242, 92, 104) : Color.FromArgb(222, 54, 66);
        public static Color DangerTint => Dark ? Color.FromArgb(74, 33, 40) : Color.FromArgb(253, 236, 237);
        public static readonly Color Warning = Color.FromArgb(226, 140, 0);

        /// <summary>Brand colour for text, links and outlines; lighter in dark mode so it stays readable.</summary>
        public static Color Link => Dark ? Color.FromArgb(192, 152, 250) : Brand;

        /// <summary>Windows' own "app mode" (Settings › Personalization › Colors), used until the user picks one.</summary>
        public static bool SystemPrefersDark()
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
        }

        /// <summary>Gives a window a dark or light title bar (Windows 10 2004+; ignored elsewhere).</summary>
        public static void ApplyTitleBar(System.Windows.Forms.Form form, bool dark)
        {
            if (!form.IsHandleCreated) return;
            var value = dark ? 1 : 0;
            try
            {
                DwmSetWindowAttribute(form.Handle, 20, ref value, sizeof(int));
            }
            catch (DllNotFoundException)
            {
            }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        public static readonly Color ConsoleBack = Color.FromArgb(24, 24, 30);
        public static readonly Color ConsoleBar = Color.FromArgb(36, 36, 44);
        public static readonly Color ConsoleText = Color.FromArgb(214, 216, 224);

        public static (Color Color, string Text) Status(AppStatus status)
        {
            switch (status)
            {
                case AppStatus.Starting: return (Color.FromArgb(232, 150, 20), "Starting");
                case AppStatus.Running: return (Dark ? Color.FromArgb(52, 196, 116) : Color.FromArgb(30, 164, 90), "Running");
                case AppStatus.External: return (Dark ? Color.FromArgb(92, 146, 255) : Color.FromArgb(46, 112, 240), "External");
                case AppStatus.Error: return (Danger, "Build error");
                case AppStatus.Crashed: return (Danger, "Crashed");
                case AppStatus.Stopping: return (Color.FromArgb(232, 150, 20), "Stopping");
                default: return (Color.FromArgb(150, 155, 166), "Stopped");
            }
        }

        public static readonly float Scale = DetectScale();

        public static readonly Font Body = new Font("Segoe UI", 9.5f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Strong = new Font("Segoe UI Semibold", 10.5f);
        public static readonly Font Title = new Font("Segoe UI Semibold", 14f);
        public static readonly Font Heading = new Font("Segoe UI Semibold", 11.5f);
        public static readonly Font Display = new Font("Segoe UI Semibold", 18f);
        public static readonly Font Initials = new Font("Segoe UI Semibold", 14f);
        public static readonly Font Mono = new Font("Consolas", 9.5f);

        /// <summary>Segoe MDL2 Assets ships with Windows 10+; without it buttons fall back to text only.</summary>
        public static readonly Font Glyphs = FontFamily.Families.Any(f => f.Name == "Segoe MDL2 Assets")
            ? new Font("Segoe MDL2 Assets", 9f)
            : null;

        public const string GlyphPlay = "";
        public const string GlyphRefresh = "";
        public const string GlyphStop = "";
        public const string GlyphLogs = "";
        public const string GlyphSync = "";
        public const string GlyphOpen = "";
        public const string GlyphCopy = "";
        public const string GlyphClear = "";
        public const string GlyphMore = "";
        public const string GlyphWarning = "";
        public const string GlyphRepair = "";
        public const string GlyphPackage = "";

        public const string GlyphBack = "";
        public const string GlyphAdd = "";
        public const string GlyphFolder = "";
        public const string GlyphRemove = "";
        public const string GlyphChevronDown = "";
        public const string GlyphChevronRight = "";
        public const string GlyphMoon = "";
        public const string GlyphSun = "";

        /// <summary>The release shown in the footers, e.g. "v2.0.0" (build.ps1 -Version stamps it).</summary>
        public static string Version
        {
            get
            {
                var v = typeof(Theme).Assembly.GetName().Version;
                return $"v{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        public static string Plural(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";

        public static int S(int pixels) => (int)Math.Round(pixels * Scale);

        public static Icon AppIcon(int size)
        {
            using (var stream = typeof(Theme).Assembly.GetManifestResourceStream("app.ico"))
            {
                return stream == null ? SystemIcons.Application : new Icon(stream, size, size);
            }
        }

        /// <summary>A glyph rendered to a transparent bitmap, for menu items.</summary>
        public static Image GlyphImage(string glyph, Color color)
        {
            var size = S(16);
            var bitmap = new Bitmap(size, size);
            if (Glyphs == null) return bitmap;

            using (var g = Graphics.FromImage(bitmap))
            using (var font = new Font(Glyphs.FontFamily, size * 0.8f, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.DrawString(glyph, font, brush, new RectangleF(0, 0, size, size), format);
            }
            return bitmap;
        }

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Color Blend(Color color, Color over, float amount) => Color.FromArgb(
            (int)(color.R + (over.R - color.R) * amount),
            (int)(color.G + (over.G - color.G) * amount),
            (int)(color.B + (over.B - color.B) * amount));

        static float DetectScale()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f;
        }
    }
}
