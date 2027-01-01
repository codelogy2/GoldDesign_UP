using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;
using GoldDesign.Core;
partial class Tests
{
    static string Rec(string action, string path, string o, string n)
    {
        return new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "Action", action }, { "Path", path },
            { "BaseBytes", o == null ? null : (object)o.Length }, { "NewBytes", n == null ? null : (object)n.Length },
            { "BaseSha256", o == null ? null : Sha(o) }, { "NewSha256", n == null ? null : Sha(n) } });
    }
    static string Zip(bool full, bool delta, string payload)
    {
        var dir = Path.Combine(stage, "rel" + Guid.NewGuid().ToString("N"));
        Put(dir, "history/1.0.0/windows7.json", "[" + Rec("ADD", "app.txt", null, "v1") + "]");
        Put(dir, "full-windows7.json", "[" + Rec("ADD", "app.txt", null, "v3") + "]");
        Put(dir, "manifest-windows7.json", "[" + Rec("REPLACE", "app.txt", "v2", "v3") + "]");
        Put(dir, "windows7/app.txt", payload);
        Func<string, string> hash = f => Paths.HashOf(Path.Combine(dir, f));
        var p = new Platform { history = new List<Ref> { new Ref { version = "1.0.0", sha256 = hash("history/1.0.0/windows7.json") } } };
        if (full) p.full = new Ref { sha256 = hash("full-windows7.json") };
        if (delta) p.delta = new Ref { baseVersion = "2.0.0", sha256 = hash("manifest-windows7.json") };
        Put(dir, "release.json", new JavaScriptSerializer().Serialize(new Release { schema = 1, version = "3.0.0", commit = new string('a', 40),
            platforms = new Dictionary<string, Platform> { { "windows7", p } } }));
        var zip = dir + ".zip"; ZipFile.CreateFromDirectory(dir, zip); return zip;
    }
    static Update Run(string zip)
    {
        using (var source = new ZipSource(zip))
        {
            var u = Engine.Check(root, "windows7", source);
            if (u != null) Engine.Install(root, "windows7", u, () => { }, null);
            return u;
        }
    }
    static void EngineTests()
    {
        Check("nested data/db/history protected", Paths.IsProtected("backend/data/x.json") && Paths.IsProtected("a/b/m.db") && Paths.IsProtected("src/history/h.json") && !Paths.IsProtected("src/updater/x.py"));
        Fresh(); Put(root, "app.txt", "v2");
        Check("offline delta", !Run(Zip(false, true, "v3")).Full && Get("app.txt") == "v3" && Engine.Installed(root) == "3.0.0");
        Check("same version: nothing to do", Run(Zip(true, true, "v3")) == null);
        Fresh(); Put(root, "app.txt", "v1");
        Check("offline full from older version", Run(Zip(true, true, "v3")).Full && Get("app.txt") == "v3");
        Fresh(); Put(root, "app.txt", "v1");
        Check("delta-only ZIP on wrong base changes nothing", Throws(() => Run(Zip(false, true, "v3"))) && Get("app.txt") == "v1");
        Check("tampered payload changes nothing", Throws(() => Run(Zip(true, false, "XX"))) && Get("app.txt") == "v1" && Engine.Installed(root) == null);
        Check("app not closed: nothing changes", Throws(() => { using (var s = new ZipSource(Zip(true, false, "v3")))
            Engine.Install(root, "windows7", Engine.Check(root, "windows7", s), () => { throw new IOException(); }, null); }) && Get("app.txt") == "v1");
        Check("GitHub URL pinned and encoded", new GitHubSource("https://h/r", "main").Pin("abc").ToString() != null
            && ((GitHubSource)new GitHubSource("https://h/r", "main").Pin("abc")).UrlOf("windows7\\a b#.txt") == "https://h/r/abc/windows7/a%20b%23.txt");
    }
}
