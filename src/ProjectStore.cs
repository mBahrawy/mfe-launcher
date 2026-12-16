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
            Refresh();
            DarkMode = dark;
            Save();
        }

        public static ProjectStore Load()
        {
            var store = new ProjectStore();
            store.Refresh();
            return store;
        }

        /// <summary>
        /// Re-reads the saved list, so a change made in another launcher window is kept instead of overwritten.
        /// Projects already in memory keep their identity; an unreadable file leaves the list as it is.
        /// </summary>
        public void Refresh()
        {
            Dictionary<string, object> data;
            try
            {
                if (!File.Exists(FilePath)) return;
                data = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath)) as Dictionary<string, object>;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidOperationException)
            {
                return;
            }
            if (data == null || !(data.TryGetValue("projects", out var list) && list is object[] entries)) return;

            data.TryGetValue("theme", out var theme);
            DarkMode = theme as string == "dark" ? true : theme as string == "light" ? false : (bool?)null;

            var saved = new List<Project>();
            foreach (var entry in entries.OfType<Dictionary<string, object>>())
            {
                if (!(entry.TryGetValue("path", out var path) && path is string text) || Find(saved, text) != null) continue;
                var lastOpened = ReadDate(entry, "lastOpened");
                var known = Find(projects, text);
                if (known == null)
                {
                    saved.Add(new Project(text, ReadDate(entry, "added") ?? DateTime.Now, lastOpened));
                    continue;
                }
                if (lastOpened != null && (known.LastOpened == null || lastOpened > known.LastOpened)) known.LastOpened = lastOpened;
                saved.Add(known);
            }
            projects.Clear();
            projects.AddRange(saved);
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

        public Project Find(string path) => Find(projects, path);

        static Project Find(IEnumerable<Project> list, string path)
        {
            var wanted = Normalize(path);
            return list.FirstOrDefault(p => string.Equals(Normalize(p.Path), wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Adds a workspace root, or returns the project already saved for it.</summary>
        public Project Add(string workspaceRoot)
        {
            Refresh();
            var existing = Find(workspaceRoot);
            if (existing != null) return existing;

            var project = new Project(AppDiscovery.RealCase(workspaceRoot), DateTime.Now, null);
            projects.Add(project);
            Save();
            return project;
        }

        public void Remove(Project project)
        {
            Refresh();
            var removed = Find(project.Path);
            if (removed != null && projects.Remove(removed)) Save();
        }

        public void MarkOpened(Project project)
        {
            Refresh();
            project.LastOpened = DateTime.Now;
            // Another window may have removed it meanwhile; it is being opened here, so it stays.
            if (Find(project.Path) == null) projects.Add(project);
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
                if (!File.Exists(FilePath)) File.Move(temp, FilePath);
                else
                {
                    try
                    {
                        File.Replace(temp, FilePath, null);
                    }
                    catch (IOException)
                    {
                        // Replace fails on some drives and while a scanner holds the file; a plain overwrite still saves the list.
                        File.Copy(temp, FilePath, true);
                        File.Delete(temp);
                    }
                }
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
