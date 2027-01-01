using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
namespace GoldDesign.Core
{
    public sealed class Journal { public string State { get; set; } public List<Entry> Entries { get; set; } }
    public sealed class Entry { public string Kind { get; set; } public string Path { get; set; } public string NewSha { get; set; } }

    // Caller must hold the single-instance lock and have closed GoldDesign.
    public static class Transaction
    {
        static string Work(string root) { return Path.Combine(root, "Updater", "work"); }

        public static void Apply(string root, string stage, Plan plan, Action<int> afterStep)
        {
            if (!plan.CanApply) throw new InvalidOperationException("Plan has conflicts");
            Recover(root);
            foreach (var op in plan.Operations)
            {
                if (op.Kind != Kind.Delete)
                {
                    var staged = Paths.Under(stage, op.Path);
                    if (!File.Exists(staged) || new FileInfo(staged).Length != op.NewBytes || Paths.HashOf(staged) != op.NewSha)
                        throw new InvalidDataException("Staged file failed verification: " + op.Path);
                }
                if (Paths.HashOf(Paths.Under(root, op.Path)) != op.OldSha)
                    throw new IOException("File changed after planning: " + op.Path);
            }
            var tx = Path.Combine(Work(root), Guid.NewGuid().ToString("N"));
            var journal = new Journal { State = "applying", Entries = new List<Entry>() };
            foreach (var op in plan.Operations)
            {
                if (op.Kind != Kind.Create)
                {
                    var backup = Paths.Under(Path.Combine(tx, "backup"), op.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    File.Copy(Paths.Under(root, op.Path), backup);
                    if (Paths.HashOf(backup) != op.OldSha) throw new IOException("Backup failed: " + op.Path);
                }
                journal.Entries.Add(new Entry { Kind = op.Kind.ToString(), Path = op.Path, NewSha = op.NewSha });
            }
            Directory.CreateDirectory(tx);
            Save(tx, journal);
            try
            {
                int step = 0;
                foreach (var op in plan.Operations)
                {
                    var target = Paths.Under(root, op.Path);
                    if (op.Kind == Kind.Delete) File.Delete(target);
                    else Put(Paths.Under(stage, op.Path), target, op.Kind == Kind.Replace);
                    if (afterStep != null) afterStep(++step);
                }
                journal.State = "committed";
                Save(tx, journal);
            }
            catch { Rollback(root, tx, journal); throw; }
        }
        public static void Recover(string root)
        {
            if (!Directory.Exists(Work(root))) return;
            foreach (var tx in Directory.GetDirectories(Work(root)))
            {
                var file = Path.Combine(tx, "journal.json");
                if (!File.Exists(file)) continue; // crashed before any change
                var journal = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Journal>(File.ReadAllText(file, Encoding.UTF8));
                if (journal.State == "applying") Rollback(root, tx, journal);
            }
        }
        static void Rollback(string root, string tx, Journal journal)
        {
            for (int i = journal.Entries.Count - 1; i >= 0; i--)
            {
                var e = journal.Entries[i];
                var target = Paths.Under(root, e.Path);
                if (File.Exists(target + ".gdnew")) File.Delete(target + ".gdnew");
                if (e.Kind == "Create")
                {
                    if (Paths.HashOf(target) == e.NewSha) File.Delete(target);
                }
                else Put(Paths.Under(Path.Combine(tx, "backup"), e.Path), target, File.Exists(target));
            }
            journal.State = "rolledback"; // terminal: never restored again
            Save(tx, journal);
        }
        static void Put(string source, string target, bool replace)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            var temp = target + ".gdnew";
            File.Copy(source, temp, true);
            if (replace) File.Replace(temp, target, null);
            else File.Move(temp, target); // fails if the file exists
        }
        static void Save(string tx, Journal journal)
        {
            var file = Path.Combine(tx, "journal.json");
            var bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(journal));
            using (var s = new FileStream(file + ".new", FileMode.Create)) { s.Write(bytes, 0, bytes.Length); s.Flush(true); }
            if (File.Exists(file)) File.Replace(file + ".new", file, null);
            else File.Move(file + ".new", file);
        }
    }
}
