using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GoldDesign.Core;
partial class Tests
{
    static int failed, passed;
    static string root, stage;
    static void Check(string name, bool ok) { if (ok) passed++; else failed++; Console.WriteLine((ok ? "PASS " : "FAIL ") + name); }
    static void Put(string dir, string p, string text) { var f = Path.Combine(dir, p); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, text); }
    static string Get(string p) { var f = Path.Combine(root, p); return File.Exists(f) ? File.ReadAllText(f) : null; }
    static string Sha(string text) { Put(stage, "_h", text); return Paths.HashOf(Path.Combine(stage, "_h")); }
    static Record R(string action, string path, string oldText, string newText)
    {
        if (newText != null) Put(stage, path, newText);
        return new Record { Action = action, Path = path, BaseSha256 = oldText == null ? null : Sha(oldText),
            NewSha256 = newText == null ? null : Sha(newText), NewBytes = newText == null ? (long?)null : Encoding.UTF8.GetByteCount(newText) };
    }
    static bool Throws(Action a) { try { a(); return false; } catch { return true; } }
    static void Fresh()
    {
        var t = Path.Combine(Path.GetTempPath(), "gdt-" + Guid.NewGuid().ToString("N"));
        root = Path.Combine(t, "install"); stage = Path.Combine(t, "stage");
        Directory.CreateDirectory(root); Directory.CreateDirectory(stage);
    }
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "crash") Crash(args[1], args[2]);
        var none = new Dictionary<string, HashSet<string>>();
        var h = new string('a', 64);
        var ok = "[{\"Action\":\"ADD\",\"Path\":\"a.txt\",\"BaseBytes\":null,\"NewBytes\":1,\"BaseSha256\":null,\"NewSha256\":\"" + h + "\"}]";
        Check("six-field manifest accepted", Manifest.Parse(ok).Count == 1);
        Check("extra field rejected", Throws(() => Manifest.Parse(ok.Replace("\"Path\"", "\"X\":1,\"Path\""))));
        Check("string null rejected", Throws(() => Manifest.Parse(ok.Replace("\"BaseSha256\":null", "\"BaseSha256\":\"null\""))));
        Check("traversal rejected", Throws(() => Manifest.Parse(ok.Replace("a.txt", "..\\\\a.txt"))));
        Check("alias 'data.' rejected", Throws(() => Paths.Normalize("data./m.db")));

        Fresh(); Put(root, "c.txt", "old"); Put(root, "r.txt", "gone"); Put(root, "data/materials.db", "mine"); Put(root, "logs/a.log", "log");
        var recs = new List<Record> { R("ADD", "n.txt", null, "new"), R("REPLACE", "c.txt", "old", "v2"), R("DELETE", "r.txt", "gone", null),
            R("REPLACE", "data/materials.db", "mine", "vendor"), R("DELETE", "logs/a.log", "log", null) };
        var plan = Planner.Build(root, recs, false, none);
        Transaction.Apply(root, stage, plan, null);
        Check("delta ADD/REPLACE/DELETE", Get("n.txt") == "new" && Get("c.txt") == "v2" && Get("r.txt") == null);
        Check("protected REPLACE/DELETE ignored", Get("data/materials.db") == "mine" && Get("logs/a.log") == "log" && plan.Kept.Count == 2);

        Fresh(); Put(root, "c.txt", "v1"); Put(root, "obsolete.txt", "o1"); Put(root, "mine.txt", "user");
        var history = new Dictionary<string, HashSet<string>> {
            { "c.txt", new HashSet<string> { Sha("v1"), Sha("v2") } }, { "obsolete.txt", new HashSet<string> { Sha("o1") } } };
        var fullRecs = new List<Record> { R("ADD", "c.txt", null, "v3") };
        Transaction.Apply(root, stage, Planner.Build(root, fullRecs, true, history), null);
        Check("full skips versions, removes obsolete, keeps unknown", Get("c.txt") == "v3" && Get("obsolete.txt") == null && Get("mine.txt") == "user");

        Put(root, "c.txt", "edited by user");
        var conflict = Planner.Build(root, fullRecs, true, history);
        Check("modified file is a conflict and untouched", !conflict.CanApply && Throws(() => Transaction.Apply(root, stage, conflict, null)) && Get("c.txt") == "edited by user");

        Fresh(); Put(root, "a.txt", "a1"); Put(root, "b.txt", "b1");
        recs = new List<Record> { R("REPLACE", "a.txt", "a1", "a2"), R("ADD", "n.txt", null, "n"), R("DELETE", "b.txt", "b1", null) };
        plan = Planner.Build(root, recs, false, none);
        Check("failure mid-apply rolls back", Throws(() => Transaction.Apply(root, stage, plan, s => { if (s == 3) throw new IOException("test"); }))
            && Get("a.txt") == "a1" && Get("b.txt") == "b1" && Get("n.txt") == null);
        Put(root, "a.txt", "later"); Transaction.Recover(root);
        Check("rolled-back journal is not restored again", Get("a.txt") == "later");

        Put(root, "a.txt", "a1"); Put(stage, "a.txt", "bad");
        Check("bad staged hash changes nothing", Throws(() => Transaction.Apply(root, stage, plan, null)) && Get("a.txt") == "a1" && Get("b.txt") == "b1");
        EngineTests();
        MoreTests();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
