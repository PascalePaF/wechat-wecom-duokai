using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using WechatDuokai.App;
using WechatDuokai.Core;

namespace WechatDuokai.Tests
{
    internal static class LaunchTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static void Temporary(Action<string> action)
        {
            var dir = Path.Combine(Path.GetTempPath(), "assistant-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try { action(dir); }
            finally { Directory.Delete(dir, true); }
        }

        private static SettingsSnapshot Read(string dir)
        {
            Check(UserPreferences.TryReadSettings(dir, out var settings), "Preferences could not be loaded.");
            return settings;
        }

        internal static void Preferences() => Temporary(dir =>
        {
            UserPreferences.SaveTargetCount(dir, 4);
            var old = Read(dir).Launch;
            Check(!old.Tray && !old.AutoFill && !old.HasSelection, "Old settings enabled automation.");
            UserPreferences.SaveLaunchPreferences(dir, new LaunchPreferences(true, true, true, false, true));
            UserPreferences.SaveAutoCheckForUpdates(dir, false);
            UserPreferences.SaveTargetCount(dir, 6);
            var next = Read(dir);
            Check(next.TargetCount == 6 && !next.AutoCheck && next.Launch.Tray && next.Launch.AutoFill &&
                  next.Launch.QQ && !next.Launch.WeChat && next.Launch.WeCom, "Settings were lost on another write.");
            var file = Path.Combine(dir, "settings.ini");
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                try
                {
                    UserPreferences.SaveLaunchPreferences(dir, new LaunchPreferences());
                    throw new InvalidOperationException("An exclusive lock did not prevent the write.");
                }
                catch (IOException) { }
            }
            Check(Read(dir).Launch.Tray && Directory.GetFiles(dir, "*.ini").Length == 1, "Failed write lost settings.");
            File.WriteAllText(file, "AutoFillOnLaunch=bad\nAutoFillQQ=True\nKeepInTray=bad\n");
            Check(!Read(dir).Launch.Tray && !LaunchPlan.Select(Array.Empty<string>(), Read(dir)).Any(),
                "Malformed flags opted the user in.");
        });

        internal static void Plans() => Temporary(dir =>
        {
            AppKind[] Plan(params string[] args) => LaunchPlan.Select(args, Read(dir)).ToArray();
            UserPreferences.SaveLaunchPreferences(dir, new LaunchPreferences(false, false, true, true, true));
            Check(!Plan().Any() && Plan("--fill-qq").SequenceEqual(new[] { AppKind.QQ }), "Disabled master or shortcut.");
            UserPreferences.SaveLaunchPreferences(dir, new LaunchPreferences(true, true, false, true, true));
            var expected = new[] { AppKind.WeChat, AppKind.WeCom };
            Check(Plan().SequenceEqual(expected) && !Plan("--autostart").Any(), "Normal and stale startup differed.");
            UserPreferences.SaveRunAtWindowsStartup(dir, true);
            Check(Plan("--autostart").SequenceEqual(expected), "Windows startup did not apply the selection.");
            foreach (var client in new[] { AppKind.QQ, AppKind.WeChat, AppKind.WeCom })
                Check(Plan(LaunchPlan.Link(client).Argument).SequenceEqual(new[] { client }), "Shortcut ran a batch.");
            Check(!LaunchPlan.Select(Array.Empty<string>(), Read(dir), true).Any() &&
                !LaunchPlan.Select(new[] { "--autostart" }, Read(dir), true).Any(), "Update recovery ran a batch.");
            Check(!Plan("--after-update").Any() && !Plan("--other").Any() &&
                !Plan("--fill-qq", "file.exe").Any() && !LaunchPlan.Select(Array.Empty<string>(), null).Any(),
                "An unknown launch or unreadable settings triggered a batch.");
            UserPreferences.SaveLaunchPreferences(dir, new LaunchPreferences(true, true));
            Check(!Plan().Any(), "Empty selection opened clients.");
            File.WriteAllText(Path.Combine(dir, "settings.ini"), "TargetInstanceCount=0\nAutoFillOnLaunch=True\nAutoFillQQ=True");
            Check(!Plan().Any() && !Plan("--fill-qq").Any(), "Invalid target used a fallback for automation.");
        });

        internal static void Shortcuts() => Temporary(dir =>
        {
            var app = typeof(MainWindow).Assembly.Location;
            foreach (var client in new[] { AppKind.QQ, AppKind.WeChat, AppKind.WeCom })
            {
                var link = LaunchPlan.Link(client);
                var path = link.FilePath(dir);
                link.Create(dir, app, null);
                Check(File.Exists(path) && !link.RemoveOwned(dir, app + ".another"), "Another copy removed this link.");
                Check(link.RemoveOwned(dir, app) && !File.Exists(path), "Owned link did not round-trip.");
                WechatDuokai.Installer.Shortcut.Create(path, app, "--different", dir, app, "unrelated", "PascalePaF.WechatDuokai");
                Check(!link.RemoveOwned(dir, app), "Different arguments were ignored.");
                File.WriteAllText(path, "unrelated");
                try { link.Create(dir, app, null); } catch (IOException) { }
                Check(!link.RemoveOwned(dir, app) && File.ReadAllText(path) == "unrelated", "An unrelated file changed.");
            }
        });

        private sealed class TrayStub : IAssistantTray
        {
            internal bool Disposed;
            internal int Messages;
            public void Dispose() => Disposed = true;
            public void Notify(string message) => Messages++;
        }

        private static void WaitUntil(Func<bool> done, string message)
        {
            var elapsed = Stopwatch.StartNew();
            do
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                if (done()) return;
                Thread.Sleep(10);
            } while (elapsed.Elapsed.TotalSeconds < 12);
            throw new TimeoutException(message);
        }

        internal static void Tray() => Temporary(dir =>
        {
            var path = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var tray = new TrayStub();
            var previousContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            MainWindow window = null;
            try
            {
                UserPreferences.SaveTargetCount(3);
                UserPreferences.SaveAutoCheckForUpdates(false);
                UserPreferences.SaveLaunchPreferences(new LaunchPreferences(true, true, true));
                var qq = Path.Combine(dir, "QQ.exe");
                File.WriteAllText(qq, "");
                var env = new Program.MultiClientFakeProcessEnvironment("Weixin.exe", 0, "WXWork.exe", 0, qq, 1);
                int searches = 0;
                window = new MainWindow(new InstanceManager(env), new ReleaseUpdateChecker(), () =>
                {
                    Interlocked.Increment(ref searches);
                    return (new AppDefinition(AppKind.QQ, "QQ", qq), null, null);
                }) { ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                      Top = -10000, Left = -10000 };
                T Field<T>(string name) => (T)typeof(MainWindow).GetField(name,
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                window.ConfigureStartup(Array.Empty<string>(), () => tray);
                window.RequestFill(AppKind.QQ);
                window.Show();
                WaitUntil(() => Field<bool>("_ready") && !Field<bool>("_draining") && env.StartedPaths.Count == 2,
                    "Startup did not reach the target via the simulated QQ client.");
                var timer = Field<DispatcherTimer>("_refreshTimer");
                window.Close();
                Check(!window.IsVisible && !timer.IsEnabled && !tray.Disposed, "Close did not suspend tray sampling.");
                SingleInstanceActivation.Restore(window);
                WaitUntil(() => window.IsVisible && timer.IsEnabled, "Second activation did not restore the window.");
                window.WindowState = WindowState.Minimized;
                WaitUntil(() => !window.IsVisible && !timer.IsEnabled, "Minimize did not hide to tray.");
                window.RequestFill(AppKind.WeCom);
                WaitUntil(() => tray.Messages == 1, "Unavailable hidden client did not report a quiet failure.");
                window.RestoreLaunchSettings();
                Check(window.LaunchSettingsPanel.IsVisible && searches == 1 && env.StartedPaths.Count == 2,
                    "Restoration repeated startup work.");
                Check(window.TrayCheckBox.IsChecked == true && window.FillQQCheckBox.IsEnabled, "Switch state lost.");
                window.AutoFillCheckBox.IsChecked = false;
                Check(!window.FillQQCheckBox.IsEnabled && Read(UserPreferences.DataDirectory).Launch.QQ,
                    "Disabling automation erased explicit selections.");
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    window.TrayCheckBox.IsChecked = false;
                Check(window.TrayCheckBox.IsChecked == true && !tray.Disposed, "Failed save removed the active tray.");
                window.RequestExit();
                WaitUntil(() => tray.Disposed && !timer.IsEnabled, "Explicit exit was intercepted by the tray.");
                window = null;
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
                window?.AllowShutdown();
                window?.Close();
                if (original != null) File.WriteAllBytes(path, original);
                else File.Delete(path);
            }
        });

        internal static void MinimizedLaunch()
        {
            var path = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            MainWindow window = null;
            try
            {
                UserPreferences.SaveTargetCount(3);
                UserPreferences.SaveAutoCheckForUpdates(false);
                UserPreferences.SaveLaunchPreferences(new LaunchPreferences(true));
                window = new MainWindow(new InstanceManager(), new ReleaseUpdateChecker(), () => (null, null, null))
                    { ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                      Top = -10000, Left = -10000 };
                // Exercise the real shell integration with an isolated window and no client invocations.
                window.ConfigureStartup(new[] { "--autostart" }, () => new AssistantTray(window));
                Check(window.TrayCheckBox.IsChecked == true, "The shell icon could not be constructed.");
                window.WindowState = WindowState.Minimized;
                window.Show();
                WaitUntil(() => !window.IsVisible && window.TrayCheckBox.IsEnabled, "Startup was left minimized on the taskbar.");
                window.RestoreLaunchSettings();
                WaitUntil(() => window.IsVisible && window.WindowState == WindowState.Normal, "Hidden startup did not restore.");
                window.TrayCheckBox.IsChecked = false;
                Check(!Read(UserPreferences.DataDirectory).Launch.Tray, "Opting out of the tray was not saved.");
                bool closed = false;
                window.Closed += (_, _) => closed = true;
                window.Close();
                Check(closed, "Disabling the tray did not restore normal window close.");
                window = null;
            }
            finally
            {
                window?.AllowShutdown();
                window?.Close();
                SynchronizationContext.SetSynchronizationContext(previous);
                if (original != null) File.WriteAllBytes(path, original);
                else File.Delete(path);
            }
        }

        internal static void Signals() => Temporary(dir =>
        {
            var path = Path.Combine(dir, "test.exe");
            var name = LaunchSignals.Name(path, AppKind.WeCom);
            AppKind? received = null;
            bool quit = false;
            using (new LaunchSignals(Dispatcher.CurrentDispatcher, path, kind => received = kind, () => quit = true))
            {
                Check(!EventWaitHandle.TryOpenExisting(LaunchSignals.Name(path + ".other", AppKind.WeCom), out _),
                    "Signals crossed copy boundaries.");
                using (var handle = EventWaitHandle.OpenExisting(name)) handle.Set();
                WaitUntil(() => received == AppKind.WeCom, "Fill signal was not delivered.");
                using var process = Process.GetCurrentProcess();
                using (var handle = EventWaitHandle.OpenExisting(@"Local\WechatDuokai.Exit." + process.Id)) handle.Set();
                WaitUntil(() => quit, "Installer exit signal was not delivered.");
            }
            Check(!EventWaitHandle.TryOpenExisting(name, out _), "Signal survives disposal.");
        });
    }
}
