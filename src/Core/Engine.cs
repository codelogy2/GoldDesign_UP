using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
namespace GoldDesign.Core
{
    public sealed class Release
    {
        public int schema { get; set; }
        public string version { get; set; }
        public string date { get; set; }
        public string notes { get; set; }
        public string commit { get; set; }
        public Dictionary<string, Platform> platforms { get; set; }
        public Ref updater { get; set; }
    }
    public sealed class Platform { public Ref delta { get; set; } public Ref full { get; set; } public List<Ref> history { get; set; } }
    public sealed class Ref { public string version { get; set; } public string baseVersion { get; set; } public string sha256 { get; set; } }
    public sealed class Update { public Release Release; public Plan Plan; public bool Full; public ISource Source; public string Installed; }

    public static class Engine
    {
        static string State(string root) { return Path.Combine(root, "Updater", "state.json"); }
        public static string Installed(string root)
        {
            if (!File.Exists(State(root))) return null;
            return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(State(root)))["version"];
        }
        // Returns null when there is nothing newer. Throws when a newer release cannot be applied.
        public static Update Check(string root, string platform, ISource source)
        {
            Transaction.Recover(root);
            var release = new JavaScriptSerializer().Deserialize<Release>(Text(source, "release.json", null));
            if (release == null || release.schema != 1 || release.platforms == null || !release.platforms.ContainsKey(platform)
                || !Regex.IsMatch(release.commit ?? "", @"\A[0-9a-fA-F]{40}\z")) throw new FormatException("Invalid release.json");
            var installed = Installed(root);
            if (installed != null && Version.Parse(release.version) <= Version.Parse(installed)) return null;
            var pinned = source.Pin(release.commit);
            var p = release.platforms[platform];
            var history = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var h in p.history ?? new List<Ref>())
                foreach (var r in Manifest.Parse(Text(pinned, "history/" + h.version + "/" + platform + ".json", h.sha256)))
                {
                    if (r.NewSha256 == null) continue;
                    if (!history.ContainsKey(r.Path)) history[r.Path] = new HashSet<string>();
                    history[r.Path].Add(r.NewSha256);
                }
            var update = new Update { Release = release, Source = pinned, Installed = installed };
            if (p.delta != null && (installed == null || installed == p.delta.baseVersion))
            {
                try { update.Plan = Planner.Build(root, Manifest.Parse(Text(pinned, "manifest-" + platform + ".json", p.delta.sha256)), false, history); }
                catch (FileNotFoundException) { } // full-only ZIP
            }
            if (update.Plan == null || !update.Plan.CanApply)
            {
                if (p.full == null) throw new InvalidOperationException("A Full package is required");
                update.Full = true;
                update.Plan = Planner.Build(root, Manifest.Parse(Text(pinned, "full-" + platform + ".json", p.full.sha256)), true, history);
            }
            return update;
        }
        // closeApp must throw if the application cannot be closed safely.
        public static void Install(string root, string platform, Update update, Action closeApp, Action<int, int> progress)
        {
            if (!update.Plan.CanApply) throw new InvalidOperationException("Conflicts: " + string.Join(", ", update.Plan.Conflicts.ToArray()));
            var stage = Path.Combine(root, "Updater", "work", "stage", Guid.NewGuid().ToString("N"));
            try
            {
                var files = update.Plan.Operations.Where(o => o.Kind != Kind.Delete).ToList();
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(root)));
                if (drive.AvailableFreeSpace < 2 * files.Sum(o => o.NewBytes) + 50000000) throw new IOException("Not enough disk space");
                for (int i = 0; i < files.Count; i++)
                {
                    var target = Paths.Under(stage, files[i].Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    Download(root, update.Source, platform + "/" + files[i].Path, target, files[i].NewSha, files[i].NewBytes);
                    if (progress != null) progress(i + 1, files.Count);
                }
                closeApp();
                Transaction.Apply(root, stage, update.Plan, null);
                Directory.CreateDirectory(Path.GetDirectoryName(State(root)));
                File.WriteAllText(State(root), new JavaScriptSerializer().Serialize(new Dictionary<string, string> { { "version", update.Release.version } }));
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        }
        // A partial file is kept between attempts and runs, and named by the expected hash.
        public static void Download(string root, ISource source, string name, string target, string sha, long size)
        {
            var part = Path.Combine(root, "Updater", "work", "download", sha + ".part");
            Directory.CreateDirectory(Path.GetDirectoryName(part));
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    long offset = File.Exists(part) ? new FileInfo(part).Length : 0;
                    if (offset > size) { File.Delete(part); offset = 0; }
                    if (offset < size || !File.Exists(part))
                        using (var input = source.OpenAt(name, ref offset))
                        using (var output = new FileStream(part, offset > 0 ? FileMode.Append : FileMode.Create))
                        {
                            var buffer = new byte[81920]; int n;
                            while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                if (output.Length + n > size) throw new InvalidDataException("File too large: " + name);
                                output.Write(buffer, 0, n);
                            }
                        }
                    if (new FileInfo(part).Length < size) throw new IOException("Connection lost: " + name);
                    if (Paths.HashOf(part) != sha) throw new InvalidDataException("Verification failed: " + name);
                    break;
                }
                catch (InvalidDataException) { File.Delete(part); throw; }
                catch (IOException) { if (attempt == 3) throw; }
                catch (System.Net.WebException) { if (attempt == 3) throw; }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Move(part, target);
        }
        // Returns the data.txt path when UpdateHelper must replace GoldDesignLauncher.exe; null when nothing to do.
        public static string PrepareSelfUpdate(string root, ISource source, Version running, int processId, string zipPath)
        {
            var release = new JavaScriptSerializer().Deserialize<Release>(Text(source, "release.json", null));
            if (release == null || release.updater == null || Version.Parse(release.updater.version) <= running) return null;
            if (!Regex.IsMatch(release.commit ?? "", @"\A[0-9a-fA-F]{40}\z")) throw new FormatException("Invalid release.json");
            var pinned = source.Pin(release.commit);
            var records = Manifest.Parse(Text(pinned, "updater/manifest-updater.json", release.updater.sha256));
            var here = Path.Combine(root, "Updater");
            var stage = Path.Combine(here, "work", "self", Guid.NewGuid().ToString("N"));
            var exe = records.Single(r => r.Path == "GoldDesignLauncher.exe" && r.Action == "ADD");
            var helper = records.Single(r => r.Path == "UpdateHelper.exe" && r.Action == "ADD");
            if (File.Exists(Path.Combine(here, "work", "failed-" + exe.NewSha256))) return null; // no update loop
            foreach (var r in new[] { exe, helper })
                Download(root, pinned, "updater/" + r.Path, Path.Combine(stage, r.Path), r.NewSha256, r.NewBytes.Value);
            var installedHelper = Path.Combine(here, "UpdateHelper.exe");
            var helperMarker = Path.Combine(here, "helper-update.json");
            if (File.Exists(helperMarker))
            {
                try
                {
                    var previous = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(helperMarker));
                    if (previous != null && previous.ContainsKey("staged"))
                    {
                        var previousStage = Path.GetFullPath(Convert.ToString(previous["staged"]));
                        var selfRoot = Path.GetFullPath(Path.Combine(here, "work", "self")) + Path.DirectorySeparatorChar;
                        if (previousStage.StartsWith(selfRoot, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(Path.GetFileName(previousStage), "UpdateHelper.exe", StringComparison.OrdinalIgnoreCase)
                            && File.Exists(previousStage)) File.Delete(previousStage);
                    }
                }
                catch { }
                File.Delete(helperMarker);
            }
            if (!File.Exists(installedHelper) || Paths.HashOf(installedHelper) != helper.NewSha256)
            {
                var markerTemp = helperMarker + ".tmp";
                File.WriteAllText(markerTemp, new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
                    { "staged", Path.Combine(stage, "UpdateHelper.exe") }, { "sha256", helper.NewSha256 },
                    { "updaterSha256", exe.NewSha256 } }));
                File.Move(markerTemp, helperMarker);
            }
            if (File.Exists(Path.Combine(here, "GoldDesignLauncher.exe")) && Paths.HashOf(Path.Combine(here, "GoldDesignLauncher.exe")) == exe.NewSha256) return null;
            var data = Path.Combine(here, "data.txt");
            File.WriteAllText(data, new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
                { "pid", processId }, { "target", Path.Combine(here, "GoldDesignLauncher.exe") },
                { "staged", Path.Combine(stage, "GoldDesignLauncher.exe") }, { "sha256", exe.NewSha256 }, { "zip", zipPath ?? "" } }));
            return data;
        }
        static string Text(ISource source, string name, string sha)
        {
            using (var input = source.Open(name))
            using (var memory = new MemoryStream())
            {
                input.CopyTo(memory);
                var bytes = memory.ToArray();
                if (sha != null)
                    using (var h = SHA256.Create())
                        if (!string.Equals(BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", ""), sha, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Hash mismatch: " + name);
                return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            }
        }
    }
}
