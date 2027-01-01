using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using GoldDesign.Core;
using System.Web.Script.Serialization;
partial class Tests
{
    // Child process: applies a plan and is killed after the second file, like a power cut.
    static void Crash(string r, string st)
    {
        root = r; stage = st;
        Transaction.Apply(root, stage, CrashPlan(), n => { if (n == 2) Process.GetCurrentProcess().Kill(); });
    }
    static Plan CrashPlan()
    {
        var recs = new List<Record> { R("REPLACE", "a.txt", "a1", "a2"), R("ADD", "n.txt", null, "n"), R("DELETE", "b.txt", "b1", null) };
        return Planner.Build(root, recs, false, new Dictionary<string, HashSet<string>>());
    }
    sealed class Flaky : ISource
    {
        public int Calls; public long LastOffset;
        public Stream Open(string n) { long z = 0; return OpenAt(n, ref z); }
        public Stream OpenAt(string n, ref long offset)
        {
            LastOffset = offset;
            var all = "0123456789";
            var text = ++Calls == 1 ? all.Substring(0, 4) : all.Substring((int)offset);
            return new MemoryStream(System.Text.Encoding.ASCII.GetBytes(text));
        }
        public ISource Pin(string c) { return this; }
        public void Dispose() { }
    }
    static string SelfZip(string version, string payload)
    {
        var dir = Path.Combine(stage, "self" + Guid.NewGuid().ToString("N"));
        var manifest = "[" + Rec("ADD", "GoldDesignLauncher.exe", null, "newexe") + "," + Rec("ADD", "UpdateHelper.exe", null, "newhlp") + "]";
        Put(dir, "updater/manifest-updater.json", manifest);
        Put(dir, "updater/GoldDesignLauncher.exe", payload); Put(dir, "updater/UpdateHelper.exe", "newhlp");
        Put(dir, "release.json", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Release { schema = 1, version = "1.0.0",
            commit = new string('a', 40), updater = new Ref { version = version, sha256 = Paths.HashOf(Path.Combine(dir, "updater/manifest-updater.json")) } }));
        var zip = dir + ".zip"; System.IO.Compression.ZipFile.CreateFromDirectory(dir, zip); return zip;
    }
    static string SelfUpdate(string zip)
    {
        using (var s = new ZipSource(zip)) return Engine.PrepareSelfUpdate(root, s, new Version("1.0.0.0"), 1, zip);
    }
    static void SelfTests()
    {
        Fresh(); Put(root, "Updater/GoldDesignLauncher.exe", "oldexe"); Put(root, "Updater/UpdateHelper.exe", "oldhlp");
        Check("ZIP self update: bad hash changes nothing", Throws(() => SelfUpdate(SelfZip("2.0.0.0", "badexe")))
            && Get("Updater/GoldDesignLauncher.exe") == "oldexe" && Get("Updater/UpdateHelper.exe") == "oldhlp" && Get("Updater/data.txt") == null);
        Check("ZIP self update: older version ignored", SelfUpdate(SelfZip("0.9.0.0", "newexe")) == null);
        var zip = SelfZip("2.0.0.0", "newexe"); var data = SelfUpdate(zip);
        Check("ZIP self update: both files staged, helper not replaced before new Updater health", data != null && File.ReadAllText(data).Contains(".zip")
            && Get("Updater/GoldDesignLauncher.exe") == "oldexe" && Get("Updater/UpdateHelper.exe") == "oldhlp"
            && File.Exists(Path.Combine(root, "Updater", "helper-update.json")));
        SelfUpdateCoordinator.CompleteHelperUpdate(Path.Combine(root, "Updater"), -1);
        Check("helper replacement waits for the matching Updater build",
            Get("Updater/UpdateHelper.exe") == "oldhlp" && File.Exists(Path.Combine(root, "Updater", "helper-update.json")));
        Put(root, "Updater/GoldDesignLauncher.exe", "newexe"); // Simulate the new Updater passing its health handshake.
        SelfUpdateCoordinator.CompleteHelperUpdate(Path.Combine(root, "Updater"), -1);
        Check("helper replaced only after new Updater health and pending marker cleared",
            Get("Updater/UpdateHelper.exe") == "newhlp" && !File.Exists(Path.Combine(root, "Updater", "helper-update.json")));
        Put(root, "Updater/work/failed-" + Sha("newexe"), "");
        Check("ZIP self update: failed build not retried", SelfUpdate(zip) == null);
        Check("helper forwards zip argument", Swap.Arguments("C:\\a b\\u.zip") == " --zip \"C:\\a b\\u.zip\"" && Swap.Arguments("") == "");

        Fresh(); Put(root, "Updater/GoldDesignLauncher.exe", "updater"); Put(root, "Updater/UpdateHelper.exe", "oldhlp");
        var helperStage = Path.Combine(root, "Updater", "work", "self", "recovery", "UpdateHelper.exe");
        Put(Path.GetDirectoryName(helperStage), "UpdateHelper.exe", "tampered");
        Put(root, "Updater/helper-update.json", new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
            { "staged", helperStage }, { "sha256", Sha("expected") }, { "updaterSha256", Sha("updater") } }));
        Check("helper update rejects bad staged hash without touching installed helper",
            Throws(() => SelfUpdateCoordinator.CompleteHelperUpdate(Path.Combine(root, "Updater"), -1))
            && Get("Updater/UpdateHelper.exe") == "oldhlp");
    }
    static void MoreTests()
    {
        SelfTests();
        Fresh(); Put(root, "a.txt", "a1"); Put(root, "b.txt", "b1");
        var exe = Assembly.GetExecutingAssembly().Location;
        var mono = Type.GetType("Mono.Runtime") != null;
        var tail = " crash \"" + root + "\" \"" + stage + "\"";
        var p = Process.Start(new ProcessStartInfo(mono ? "mono" : exe, (mono ? "\"" + exe + "\"" : "") + tail) { UseShellExecute = false });
        p.WaitForExit();
        bool half = Get("a.txt") == "a2" && Get("b.txt") == "b1";
        Transaction.Recover(root);
        Check("process-kill simulation (not a power cut): next run restores files", half && Get("a.txt") == "a1" && Get("b.txt") == "b1" && Get("n.txt") == null);

        var source = new Flaky(); var target = Path.Combine(stage, "dl.bin");
        Engine.Download(root, source, "x", target, Sha("0123456789"), 10);
        Check("download resumes at offset 4", source.Calls == 2 && source.LastOffset == 4 && File.ReadAllText(target) == "0123456789");

        Put(root, "u.exe", "old"); Put(stage, "new.exe", "new");
        Check("helper swap rolls back unhealthy build", !Swap.Run(Path.Combine(stage, "new.exe"), Path.Combine(root, "u.exe"), Sha("new"), () => false) && Get("u.exe") == "old");
        Put(stage, "new.exe", "new");
        Check("helper swap keeps healthy build", Swap.Run(Path.Combine(stage, "new.exe"), Path.Combine(root, "u.exe"), Sha("new"), () => true) && Get("u.exe") == "new");
        Put(stage, "new.exe", "bad");
        Check("helper rejects wrong hash", !Swap.Run(Path.Combine(stage, "new.exe"), Path.Combine(root, "u.exe"), Sha("new"), () => true) && Get("u.exe") == "new");
    }
}
