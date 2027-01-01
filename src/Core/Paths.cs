using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
namespace GoldDesign.Core
{
    public static class Paths
    {
        static readonly string[] TopFolders = { "data", "storage", "history", "logs", "log", "cache", "backup", "backups", "userdata", "user-data", "output", "exports" };
        static readonly string[] Extensions = { ".db", ".db-wal", ".db-shm", ".db-journal", ".sqlite", ".sqlite3", ".log", ".pyc" };
        static readonly string[] Names = { "settings.json", "updater.settings.json", "user.config" };

        // Returns a '/' separated relative path, or throws. Rejects Windows aliases of protected names.
        public static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new FormatException("Empty path");
            var parts = path.Replace('\\', '/').Split('/');
            foreach (var p in parts)
                if (p.Length == 0 || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ") ||
                    p.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0 || p.Any(c => c < 32) ||
                    System.Text.RegularExpressions.Regex.IsMatch(p, @"~\d"))
                    throw new FormatException("Unsafe path: " + path);
            return string.Join("/", parts);
        }
        // Hard-coded: no manifest or setting can override this.
        public static bool IsProtected(string relative)
        {
            var parts = Normalize(relative).ToLowerInvariant().Split('/');
            var name = parts[parts.Length - 1];
            var full = string.Join("/", parts);
            return parts[0] == "updater" || parts.Any(TopFolders.Contains)
                || parts.Any(p => p == "__pycache__" || p == "ebwebview" || p.EndsWith(".webview2"))
                || Names.Contains(name) || Extensions.Any(name.EndsWith)
                || Extra.Any(x => full == x || full.StartsWith(x + "/"));
        }
        static readonly System.Collections.Generic.List<string> Extra = new System.Collections.Generic.List<string>();
        // Settings may only ADD protection, never remove it.
        public static void Protect(string relative) { Extra.Add(Normalize(relative).ToLowerInvariant()); }
        public static string Under(string root, string relative)
        {
            var current = Path.GetFullPath(root);
            foreach (var part in Normalize(relative).Split('/'))
            {
                current = Path.Combine(current, part);
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Link or junction in path: " + relative);
            }
            return current;
        }
        public static string HashOf(string file)
        {
            if (!File.Exists(file)) return null;
            using (var sha = SHA256.Create())
            using (var s = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }
    }
}
