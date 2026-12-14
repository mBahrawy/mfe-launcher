using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MfeLauncher
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        /// <summary>
        /// Opens the project list. A workspace folder given on the command line, or the exe's own folder when it
        /// sits in an Nx workspace (the 1.x way), is added to the list and opened straight away.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var store = ProjectStore.Load();
            var workspace = args.Length > 0
                ? ProjectStore.FindWorkspaceRoot(args[0])
                : IsWorkspace(AppDomain.CurrentDomain.BaseDirectory) ? AppDomain.CurrentDomain.BaseDirectory : null;
            var openFirst = workspace == null ? null : store.Add(workspace);

            Application.Run(new MainForm(store, openFirst));
        }

        static bool IsWorkspace(string dir) => System.IO.File.Exists(System.IO.Path.Combine(dir, "nx.json"));
    }
}
