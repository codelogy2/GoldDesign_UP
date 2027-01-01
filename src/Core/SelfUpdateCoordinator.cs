using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace GoldDesign.Core
{
    public static class SelfUpdateCoordinator
    {
        public static void CompleteHelperUpdate(string updaterDirectory, int helperPid)
        {
            var here = Path.GetFullPath(updaterDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (helperPid > 0 && helperPid != Process.GetCurrentProcess().Id)
            {
                try
                {
                    using (var process = Process.GetProcessById(helperPid))
                        if (!process.WaitForExit(30000)) throw new IOException("UpdateHelper did not exit after the health handshake");
                }
                catch (ArgumentException) { }
            }

            var marker = Path.Combine(here, "helper-update.json");
            if (File.Exists(marker))
            {
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(marker));
                if (data == null || !data.ContainsKey("staged") || !data.ContainsKey("sha256"))
                    throw new InvalidDataException("Invalid helper-update marker");

                var staged = Path.GetFullPath(Convert.ToString(data["staged"]));
                var expected = Convert.ToString(data["sha256"]);
                var expectedUpdater = data.ContainsKey("updaterSha256") ? Convert.ToString(data["updaterSha256"]) : null;
                if (!Regex.IsMatch(expected ?? "", @"\A[0-9a-fA-F]{64}\z")
                    || !Regex.IsMatch(expectedUpdater ?? "", @"\A[0-9a-fA-F]{64}\z"))
                    throw new InvalidDataException("Invalid self-update SHA-256");

                var updaterTarget = Path.Combine(here, "GoldDesignLauncher.exe");
                if (!File.Exists(updaterTarget)
                    || !string.Equals(Paths.HashOf(updaterTarget), expectedUpdater, StringComparison.OrdinalIgnoreCase))
                    return; // Do not install a helper that belongs to a different Updater build.

                var stageRoot = Path.GetFullPath(Path.Combine(here, "work", "self")) + Path.DirectorySeparatorChar;
                if (!staged.StartsWith(stageRoot, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(Path.GetFileName(staged), "UpdateHelper.exe", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Helper stage path is outside the self-update workspace");

                var target = Path.Combine(here, "UpdateHelper.exe");
                if (!File.Exists(target) || !string.Equals(Paths.HashOf(target), expected, StringComparison.OrdinalIgnoreCase))
                {
                    if (!File.Exists(staged) || !string.Equals(Paths.HashOf(staged), expected, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Staged UpdateHelper failed SHA-256 verification");

                    var backup = target + ".pending.bak";
                    if (File.Exists(backup)) File.Delete(backup);
                    if (File.Exists(target)) File.Replace(staged, target, backup);
                    else File.Move(staged, target);

                    if (!File.Exists(target) || !string.Equals(Paths.HashOf(target), expected, StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(backup)) File.Replace(backup, target, null);
                        throw new InvalidDataException("Installed UpdateHelper failed SHA-256 verification");
                    }
                    if (File.Exists(backup)) File.Delete(backup);
                }
                else
                {
                    var completedBackup = target + ".pending.bak";
                    if (File.Exists(completedBackup)) File.Delete(completedBackup);
                }

                File.Delete(marker);
                var stageDirectory = Directory.GetParent(staged).FullName;
                try { if (Directory.Exists(stageDirectory)) Directory.Delete(stageDirectory, true); } catch { }
            }

            // If power was lost after GoldDesignLauncher.exe was swapped but before the helper
            // finished its handshake, the next normal launch finalizes this record.
            var dataFile = Path.Combine(here, "data.txt");
            if (File.Exists(dataFile))
            {
                var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(dataFile));
                if (data != null && data.ContainsKey("target") && data.ContainsKey("sha256"))
                {
                    var target = Path.GetFullPath(Convert.ToString(data["target"]));
                    var expected = Convert.ToString(data["sha256"]);
                    if (string.Equals(target, Path.Combine(here, "GoldDesignLauncher.exe"), StringComparison.OrdinalIgnoreCase)
                        && Regex.IsMatch(expected ?? "", @"\A[0-9a-fA-F]{64}\z")
                        && File.Exists(target)
                        && string.Equals(Paths.HashOf(target), expected, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(dataFile);
                        var backup = target + ".bak";
                        if (File.Exists(backup)) File.Delete(backup);
                    }
                }
            }
        }
    }
}