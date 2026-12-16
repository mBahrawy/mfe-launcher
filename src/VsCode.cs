using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace MfeLauncher
{
    /// <summary>Finds Visual Studio Code and opens folders in it.</summary>
    static class VsCode
    {
        static readonly Lazy<string> exe = new Lazy<string>(FindExe);
        static readonly Lazy<string> cli = new Lazy<string>(() => FindOnPath("code.cmd"));

        public static bool IsInstalled => exe.Value != null || cli.Value != null;

        /// <summary>VS Code's own icon at <paramref name="size"/> pixels, or null when it isn't installed.</summary>
        public static Image Icon(int size)
        {
            var path = exe.Value;
            if (path == null) return null;
            try
            {
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                using (var large = icon.ToBitmap())
                {
                    var bitmap = new Bitmap(size, size);
                    using (var g = Graphics.FromImage(bitmap))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(large, 0, 0, size, size);
                    }
                    return bitmap;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is ExternalException)
            {
                return null;
            }
        }

        public static void Open(string folder)
        {
            if (exe.Value != null)
            {
                Process.Start(new ProcessStartInfo(exe.Value, $"\"{folder}\"") { UseShellExecute = false, WorkingDirectory = folder })?.Dispose();
                return;
            }
            if (cli.Value == null) throw new FileNotFoundException("Visual Studio Code wasn't found. Install it, or add its 'code' command to PATH.");
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"\"{cli.Value}\" \"{folder}\"\"")
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder
            })?.Dispose();
        }

        static string FindExe()
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft VS Code", "Code.exe")
            };
            // The `code` command lives in <install>\bin, next to Code.exe's folder.
            var fromPath = FindOnPath("code.cmd") is string script ? Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(script)), "Code.exe") : null;
            return candidates.Append(fromPath).FirstOrDefault(p => p != null && File.Exists(p));
        }

        static string FindOnPath(string file)
        {
            var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var dir in dirs)
            {
                try
                {
                    var candidate = Path.Combine(dir.Trim().Trim('"'), file);
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                }
            }
            return null;
        }
    }
}
