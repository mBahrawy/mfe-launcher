using System;
using System.IO;
using System.Linq;

namespace MfeLauncher
{
    /// <summary>Reads git metadata straight from disk, without running git.</summary>
    static class Git
    {
        /// <summary>The work tree's git dir: a ".git" folder, or the folder a ".git" file points to (submodules, worktrees).</summary>
        public static string GitDir(string workTree)
        {
            var dotGit = Path.Combine(workTree, ".git");
            if (Directory.Exists(dotGit)) return Path.GetFullPath(dotGit);
            if (!File.Exists(dotGit)) return null;

            const string prefix = "gitdir:";
            var line = File.ReadAllLines(dotGit).FirstOrDefault(l => l.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (line == null) return null;

            var target = Path.GetFullPath(Path.Combine(workTree, line.Substring(prefix.Length).Trim()));
            return Directory.Exists(target) ? target : null;
        }

        /// <summary>A submodule (or linked worktree) has a ".git" file instead of a folder.</summary>
        public static bool IsSubmodule(string workTree) => File.Exists(Path.Combine(workTree, ".git"));

        /// <summary>The checked-out branch, "detached @abc1234", or null outside git.</summary>
        public static string Branch(string workTree)
        {
            try
            {
                var dir = GitDir(workTree);
                var head = dir == null ? null : Path.Combine(dir, "HEAD");
                if (head == null || !File.Exists(head)) return null;

                var text = File.ReadAllText(head).Trim();
                const string branchRef = "ref: refs/heads/";
                if (text.StartsWith(branchRef, StringComparison.Ordinal)) return text.Substring(branchRef.Length);
                return text.Length >= 7 ? "detached @" + text.Substring(0, 7) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
