using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;
class Program
{
    static string Zip(Dictionary<string, object> d) { return d.ContainsKey("zip") ? (string)d["zip"] : null; }
    static int Main()
    {
        var here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        var target = Path.Combine(here, "GoldDesignLauncher.exe");
        try
        {
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(here, "data.txt")));
            var staged = Path.GetFullPath((string)d["staged"]);
            // data.txt may not redirect the helper outside the Updater folder.
            if (!staged.StartsWith(Path.Combine(here, "work") + "\\", StringComparison.OrdinalIgnoreCase)) return 2;
            try { if (!Process.GetProcessById(Convert.ToInt32(d["pid"])).WaitForExit(30000)) return 3; }
            catch (ArgumentException) { }
            var health = Path.Combine(here, "work", "health.ok");
            File.Delete(health);
            var helperPid = Process.GetCurrentProcess().Id;
            bool ok = Swap.Run(staged, target, (string)d["sha256"], () =>
            {
                var p = Process.Start(target, "--health --helper-pid " + helperPid + Swap.Arguments(Zip(d)));
                if (p == null) return false;
                for (int i = 0; i < 60 && !File.Exists(health) && !p.HasExited; i++) Thread.Sleep(1000);
                if (File.Exists(health)) return true;
                if (!p.HasExited) { p.Kill(); p.WaitForExit(); }
                return false;
            });
            if (!ok)
            {
                File.WriteAllText(Path.Combine(here, "work", "failed-" + d["sha256"]), "");
                var marker = Path.Combine(here, "helper-update.json");
                try
                {
                    if (File.Exists(marker))
                    {
                        var pending = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(marker));
                        var helperStage = Path.GetFullPath((string)pending["staged"]);
                        if (helperStage.StartsWith(Path.GetFullPath(Path.Combine(here, "work", "self")) + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase) && File.Exists(helperStage)) File.Delete(helperStage);
                        File.Delete(marker);
                    }
                }
                catch { }
            }
            else
            {
                try { if (File.Exists(target + ".bak")) File.Delete(target + ".bak"); } catch { }
            }
            File.Delete(Path.Combine(here, "data.txt"));
            if (!ok) Process.Start(target, Swap.Arguments(Zip(d)));
            return ok ? 0 : 1;
        }
        catch { if (File.Exists(target)) Process.Start(target); return 1; }
    }
}
