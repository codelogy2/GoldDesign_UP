using System;
using System.IO;
using System.Security.Cryptography;
public static class Swap
{
    public static string Arguments(string zip) { return string.IsNullOrEmpty(zip) ? "" : " --zip \"" + zip + "\""; }
    // start() launches the target and returns true only when it reports healthy.
    public static bool Run(string staged, string target, string sha256, Func<bool> start)
    {
        using (var h = SHA256.Create())
        using (var s = File.OpenRead(staged))
            if (!string.Equals(BitConverter.ToString(h.ComputeHash(s)).Replace("-", ""), sha256, StringComparison.OrdinalIgnoreCase)) return false;
        var backup = target + ".bak";
        if (File.Exists(backup)) File.Delete(backup);
        File.Replace(staged, target, backup);
        bool healthy;
        try { healthy = start(); } catch { healthy = false; }
        if (healthy) return true;
        File.Replace(backup, target, null);
        return false;
    }
}
