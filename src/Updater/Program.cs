using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using GoldDesign.Core;
[assembly: AssemblyVersion("1.0.0.0")]
public sealed class Settings
{
    public string baseUrl { get; set; }
    public string branch { get; set; }
    public string appExecutable { get; set; }
    public string[] processNames { get; set; }
    public string[] protectedPaths { get; set; }
    public int closeTimeoutSeconds { get; set; }
    public int autoLaunchDelaySeconds { get; set; }
}
class Program
{
    static string here, root;
    static Settings s;
    static bool launchScheduled, launchStarted;
    static Window window;
    static Update pending;
    static string platform;
    static T Get<T>(string name) where T : class { return window.FindName(name) as T; }
    static void Say(string title, string detail)
    {
        window.Dispatcher.Invoke(new Action(() => { Get<TextBlock>("Status").Text = title; Get<TextBlock>("Detail").Text = detail; }));
    }
    static void Buttons(bool install, bool idle)
    {
        window.Dispatcher.Invoke(new Action(() => {
            Get<Button>("Install").Visibility = install ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("Skip").IsEnabled = idle; Get<Button>("Offline").IsEnabled = idle; Get<Button>("Close").IsEnabled = idle; }));
    }
    static void Background(Action work)
    {
        Buttons(false, false);
        ThreadPool.QueueUserWorkItem(x => {
            try { work(); }
            catch (Exception e)
            {
                try { File.AppendAllText(Path.Combine(here, "updater.log"), DateTime.Now.ToString("o") + " " + e + Environment.NewLine); } catch { }
                var message = e is System.Net.WebException ? "ارتباط با سرور برقرار نشد. اینترنت را بررسی کنید یا از فایل آپدیت استفاده کنید."
                    : e is InvalidDataException || e is FormatException ? "فایل آپدیت معتبر نیست. هیچ تغییری اعمال نشد."
                    : "آپدیت انجام نشد. برنامه را ببندید و دوباره تلاش کنید. جزئیات در updater.log ثبت شد.";
                Say("آپدیت انجام نشد", message);
                Buttons(false, true);
                if (e is System.Net.WebException) ScheduleLaunch();
            }
        });
    }
    static void ScheduleLaunch()
    {
        if (launchScheduled || launchStarted || window == null) return;
        launchScheduled = true;
        window.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (launchStarted || !window.IsVisible) return;
            var seconds = s.autoLaunchDelaySeconds <= 0 ? 3 : Math.Min(15, s.autoLaunchDelaySeconds);
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (o, e) => { timer.Stop(); if (window.IsVisible) Launch(); };
            timer.Start();
        }));
    }
    static void Launch()
    {
        if (launchStarted) return;
        launchStarted = true;
        try
        {
            Transaction.Recover(root); // never start a half-updated application
            if (Running(root, here, s).Count > 0) { window.Close(); return; }
            var app = Paths.Under(root, s.appExecutable);
            if (Elevated()) Process.Start("explorer.exe", "\"" + app + "\"");
            else Process.Start(new ProcessStartInfo(app) { WorkingDirectory = root });
            window.Close();
        }
        catch (Exception e) { launchStarted = false; Say("اجرای برنامه ممکن نشد", e.Message); }
    }
    static bool Elevated()
    {
        return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
    static bool Writable()
    {
        try
        {
            foreach (var dir in new[] { root, here })
            { var probe = Path.Combine(dir, Guid.NewGuid().ToString("N")); File.WriteAllText(probe, ""); File.Delete(probe); }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
    }
    static void Check(string zip)
    {
        Say("در حال بررسی آپدیت", zip == null ? "اتصال به سرور…" : Path.GetFileName(zip));
        Background(() => {
            ISource source = zip != null ? (ISource)new ZipSource(zip) : new GitHubSource(s.baseUrl, s.branch);
            var data = Engine.PrepareSelfUpdate(root, source, Assembly.GetExecutingAssembly().GetName().Version,
                Process.GetCurrentProcess().Id, zip == null ? null : Path.GetFullPath(zip));
            if (data != null)
            {
                Process.Start(Path.Combine(here, "UpdateHelper.exe"));
                window.Dispatcher.Invoke(new Action(window.Close));
                return;
            }
            SelfUpdateCoordinator.CompleteHelperUpdate(here, -1);
            pending = Engine.Check(root, platform, source);
            if (pending == null)
            {
                Say(zip == null ? "برنامه به‌روز است" : "این فایل نسخه تازه‌تری ندارد", "می‌توانید برنامه را اجرا کنید یا فایل آپدیت دیگری انتخاب کنید.");
                Buttons(false, true);
                ScheduleLaunch();
                return;
            }
            var plan = pending.Plan;
            window.Dispatcher.Invoke(new Action(() => {
                Get<TextBlock>("Current").Text = pending.Installed ?? "نامشخص";
                Get<TextBlock>("Next").Text = pending.Release.version;
                Get<TextBlock>("Notes").Text = plan.CanApply ? pending.Release.notes
                    : "این فایل‌ها تغییر کرده‌اند و دست‌نخورده ماندند:\n" + string.Join("\n", plan.Conflicts.ToArray());
            }));
            Say(plan.CanApply ? "نسخه تازه آماده است" : "آپدیت متوقف شد",
                plan.CanApply ? (pending.Full ? "بسته کامل" : "بسته تغییرات") : "برای حفظ فایل‌های شما هیچ تغییری اعمال نشد.");
            Buttons(plan.CanApply, true);
        });
    }
    static void Install()
    {
        Say("در حال دریافت و بررسی", "فایل‌ها پیش از اعمال کنترل می‌شوند.");
        Background(() => {
            Engine.Install(root, platform, pending, () => { Say("در حال اعمال تغییرات", "برنامه را خاموش نکنید."); Close(root, here, s); },
                (i, n) => window.Dispatcher.Invoke(new Action(() => Get<ProgressBar>("Progress").Value = 100.0 * i / n)));
            Say("آپدیت کامل شد", pending.Plan.Kept.Count == 0 ? "" : pending.Plan.Kept.Count + " فایل شما بدون تغییر حفظ شد.");
            Thread.Sleep(1500);
            window.Dispatcher.Invoke(new Action(Launch));
        });
    }
    [STAThread]
    static int Main(string[] args)
    {
        here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        root = Directory.GetParent(here).FullName;
        try
        {
            s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(Path.Combine(here, "updater.settings.json")));
            foreach (var p in s.protectedPaths ?? new string[0]) Paths.Protect(p);
            var v = Environment.OSVersion.Version;
            platform = v.Major == 10 ? "windows10-11" : v.Major == 6 && v.Minor == 1 ? "windows7" : null;
            if (platform == null || !Environment.Is64BitOperatingSystem) throw new PlatformNotSupportedException("این نسخه ویندوز پشتیبانی نمی‌شود.");
            if (!Writable() && !Elevated())
            {
                Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location) { Verb = "runas", UseShellExecute = true });
                return 0;
            }
            Directory.CreateDirectory(Path.Combine(here, "work"));
            using (new FileStream(Path.Combine(here, "work", ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Transaction.Recover(root);
                using (var xaml = Assembly.GetExecutingAssembly().GetManifestResourceStream("ui.xaml"))
                    window = (Window)XamlReader.Load(xaml);
                using (var logo = Assembly.GetExecutingAssembly().GetManifestResourceStream("GoldDesignLogo.png"))
                {
                    if (logo != null)
                    {
                        var image = new System.Windows.Media.Imaging.BitmapImage();
                        image.BeginInit();
                        image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        image.StreamSource = logo;
                        image.EndInit();
                        Get<System.Windows.Controls.Image>("BrandLogo").Source = image;
                    }
                }
                window.MouseLeftButtonDown += (o, e) => window.DragMove();
                Get<Button>("Install").Click += (o, e) => Install();
                Get<Button>("Skip").Click += (o, e) => Launch();
                var zipArg = Array.IndexOf(args, "--zip");
                Get<Button>("Close").Click += (o, e) => window.Close();
                Get<Button>("Offline").Click += (o, e) => {
                    var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "بسته آپدیت (*.zip)|*.zip" };
                    if (dialog.ShowDialog() == true) Check(dialog.FileName);
                };
                window.ContentRendered += (o, e) => {
                    var dataFile = Path.Combine(here, "data.txt");
                    if (args.Contains("--health") || File.Exists(dataFile))
                        File.WriteAllText(Path.Combine(here, "work", "health.ok"), "ready");
                    int helperPid = -1;
                    var helperArg = Array.IndexOf(args, "--helper-pid");
                    if (helperArg >= 0 && helperArg + 1 < args.Length)
                        int.TryParse(args[helperArg + 1], out helperPid);
                    var zip = zipArg >= 0 && zipArg + 1 < args.Length ? args[zipArg + 1] : null;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            SelfUpdateCoordinator.CompleteHelperUpdate(here, helperPid);
                            window.Dispatcher.BeginInvoke(new Action(() => Check(zip)));
                        }
                        catch (Exception ex)
                        {
                            try { File.AppendAllText(Path.Combine(here, "updater.log"), DateTime.Now.ToString("o") + " Self-update recovery: " + ex + Environment.NewLine); } catch { }
                            window.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                Say("تکمیل به‌روزرسانی ابزار کمکی ناموفق بود", "برای جلوگیری از ناسازگاری، بررسی آپدیت جدید متوقف شد. Updater را ببندید و دوباره اجرا کنید.");
                                Buttons(false, true);
                            }));
                        }
                    });
                };
                new Application().Run(window);
            }
            return 0;
        }
        catch (Exception e) { MessageBox.Show(e.Message, "GoldDesign"); return 1; }
    }
    static List<Process> Running(string root, string here, Settings s)
    {
        var list = new List<Process>();
        foreach (var p in Process.GetProcesses().Where(x => x.Id != Process.GetCurrentProcess().Id))
        {
            string file = null;
            try { file = p.MainModule.FileName; } catch { }
            bool named = (s.processNames ?? new string[0]).Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase);
            if (file == null ? named : file.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && !file.StartsWith(here + "\\", StringComparison.OrdinalIgnoreCase))
                list.Add(p);
        }
        return list;
    }
    static void Close(string root, string here, Settings s)
    {
        foreach (var p in Running(root, here, s)) try { p.CloseMainWindow(); } catch { }
        for (int i = 0; i < Math.Max(5, s.closeTimeoutSeconds) && Running(root, here, s).Count > 0; i++) Thread.Sleep(1000);
        if (Running(root, here, s).Count > 0) throw new InvalidOperationException("GoldDesign is still running; nothing was changed");
    }
}
