using System;
using System.Net;
class Probe
{
    static int Main()
    {
        Console.WriteLine("OS " + Environment.OSVersion + ", x64=" + Environment.Is64BitOperatingSystem);
        using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
            Console.WriteLine(".NET release " + (k == null ? "none" : "" + k.GetValue("Release")) + " (4.8 >= 528040)");
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        bool all = true;
        foreach (var url in new[] { "https://raw.githubusercontent.com/codelogy2/GoldDesign-Release-Manager/main/README.fa.md",
                                    "https://api.github.com/repos/codelogy2/GoldDesign-Release-Manager" })
        {
            try
            {
                using (var c = new WebClient())
                {
                    c.Headers["User-Agent"] = "GoldDesign-Probe";
                    Console.WriteLine("OK   " + c.DownloadData(url).Length + " bytes  " + url);
                }
            }
            catch (Exception e) { all = false; Console.WriteLine("FAIL " + url + "\n" + e); }
        }
        return all ? 0 : 1;
    }
}
