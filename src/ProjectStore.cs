using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace MfeLauncher
{
    /// <summary>An Nx workspace the user added to the home screen.</summary>
    sealed class Project
    {
        public Project(string path, DateTime added, DateTime? lastOpened)
        {
            Path = path;
            Added = added;
            LastOpened = lastOpened;
        }

        public string Path { get; }
        public DateTime Added { get; }
        public DateTime? LastOpened { get; set; }
        public string Name => System.IO.Path.GetFileName(Path.TrimEnd('\\')) is var name && name.Length > 0 ? name : Path;
        public bool Exists => File.Exists(System.IO.Path.Combine(Path, "nx.json"));

        /// <summary>Most recently opened or added first.</summary>
        public DateTime SortKey => LastOpened is DateTime opened && opened > Added ? opened : Added;
    }

    /// <summary>The saved project list, in %APPDATA%\MfeLauncher\projects.json, so the exe can live anywhere.</summary>
    sealed class ProjectStore
    {
        static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MfeLauncher", "projects.json");

        readonly List<Project> projects = new List<Project>();

        public IReadOnlyList<Project> Projects => projects;

        /// <summary>The user's light/dark choice; null until they pick one (then Windows' app mode applies).</summary>
        public bool? DarkMode { get; private set; }

        public void SetDarkMode(bool dark)
        {
            DarkMode = dark;
            Save();
        }

        public static ProjectStore Load()
        {
            var store = new ProjectStore();
            try
            {
                if (!File.Exists(FilePath)) return store;
                var data = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath)) as Dictionary<string, object>;
                if (data == null) return store;
                if (data.TryGetValue("theme", out var theme) && theme is string mode) store.DarkMode = mode == "dark" ? true : mode == "light" ? false : (bool?)null;
                if (!(data.TryGetValue("projects", out var list) && list is object[] entries)) return store;

                foreach (var entry in entries.OfType<Dictionary<string, object>>())
                {
                    if (!(entry.TryGetValue("path", out var path) && path is string text) || store.Find(text) != null) continue;
                    store.projects.Add(new Project(text, ReadDate(entry, "added") ?? DateTime.Now, ReadDate(entry, "lastOpened")));
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException)
            {
                // An unreadable list starts empty; the file is only replaced on the next change.
            }
            return store;
        }

        /// <summary>The folder holding the nearest nx.json at or above <paramref name="dir"/>, or null.</summary>
        public static string FindWorkspaceRoot(string dir)
        {
            try
            {
                for (var d = new DirectoryInfo(Path.GetFullPath(dir)); d != null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "nx.json"))) return AppDiscovery.RealCase(d.FullName);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is NotSupportedException || ex is UnauthorizedAccessException)
            {
            }
            return null;
        }

        public Project Find(string path)
        {
            var wanted = Normalize(path);
            return projects.FirstOrDefault(p => string.Equals(Normalize(p.Path), wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Adds a workspace root, or returns the project already saved for it.</summary>
        public Project Add(string workspaceRoot)
        {
            var existing = Find(workspaceRoot);
            if (existing != null) return existing;

            var project = new Project(AppDiscovery.RealCase(workspaceRoot), DateTime.Now, null);
            projects.Add(project);
            Save();
            return project;
        }

        public void Remove(Project project)
        {
            if (projects.Remove(project)) Save();
        }

        public void MarkOpened(Project project)
        {
            project.LastOpened = DateTime.Now;
            Save();
        }

        void Save()
        {
            var data = new
            {
                theme = DarkMode == null ? null : DarkMode.Value ? "dark" : "light",
                projects = projects.Select(p => new
                {
                    path = p.Path,
                    added = p.Added.ToString("o", CultureInfo.InvariantCulture),
                    lastOpened = p.LastOpened?.ToString("o", CultureInfo.InvariantCulture)
                })
            };
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, new JavaScriptSerializer().Serialize(data));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The list still works for this session; it is written again on the next change.
            }
        }

        static DateTime? ReadDate(Dictionary<string, object> entry, string key) =>
            entry.TryGetValue(key, out var value) && value is string text
                && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                ? date.ToLocalTime()
                : (DateTime?)null;

        static string Normalize(string path)
        {
            try
            {
                return Path.GetFullPath(path).TrimEnd('\\', '/');
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                return path;
            }
        }
    }
}
