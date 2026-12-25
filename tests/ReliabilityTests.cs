using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using WechatDuokai.App;
using WechatDuokai.Core;
using WechatDuokai.Installer;

namespace WechatDuokai.Tests
{
    internal static class ReliabilityTests
    {
        private static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        private static string TestPath(string id) =>
            Path.Combine(Path.GetTempPath(), "wd-recovery-" + Guid.ParseExact(id, "N").ToString("N"));

        private static void Mark(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ApplicationStorage.DataMarkerName), ApplicationStorage.DataMarkerValue);
        }

        internal static void MigrationConflicts()
        {
            var root = TestPath(Guid.NewGuid().ToString("N"));
            var source = Path.Combine(root, "old");
            var target = Path.Combine(root, "current");
            try
            {
                Mark(source); Mark(target);
                File.WriteAllText(Path.Combine(source, "settings.ini"), "TargetInstanceCount=7");
                File.WriteAllText(Path.Combine(target, "settings.ini"), "TargetInstanceCount=3");
                File.WriteAllText(Path.Combine(source, "theme.ini"), "Dark");
                File.WriteAllText(Path.Combine(target, "theme.ini"), "Light");
                File.WriteAllText(Path.Combine(source, "settings.ini.new"), "pending");
                for (var i = 0; i < 2; i++)
                    Check(ApplicationStorage.MigrateLegacyFiles(source, target) &&
                        UserPreferences.LoadTargetCount(source) == 7 && UserPreferences.LoadTargetCount(target) == 3 &&
                        File.ReadAllText(Path.Combine(source, "theme.ini")) == "Dark" &&
                        File.ReadAllText(Path.Combine(target, "theme.ini")) == "Light",
                        "A migration conflict lost data.");
                File.WriteAllText(Path.Combine(target, "theme.ini"), "Dark");
                ApplicationStorage.MigrateLegacyFiles(source, target);
                Check(!File.Exists(Path.Combine(source, "theme.ini")) &&
                      File.ReadAllText(Path.Combine(source, "settings.ini.new")) == "pending",
                      "An identical copy was retained or a pending file was erased.");
            }
            finally { Program.DeleteTestDirectoryWithRetries(root); }
        }

        internal static void SettingFailures()
        {
            var file = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var original = File.Exists(file) ? File.ReadAllBytes(file) : null;
            MainWindow window = null;
            try
            {
                UserPreferences.SaveTargetCount(4);
                UserPreferences.SaveAutoCheckForUpdates(false);
                UserPreferences.SaveRunAtWindowsStartup(true);
                UserPreferences.SaveStartMinimizedOnAutoStart(false);
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Check(!UserPreferences.TryReadSettings(out _) && !UserPreferences.LoadAutoCheckForUpdates(),
                        "A locked settings file enabled scheduled checks.");
                    window = new MainWindow();
                    Check(((TextBox)window.FindName("TargetCountBox")).Text.Length == 0,
                        "A locked file was presented as first run.");
                }
                window.SetSettingsViewVisible(true);
                var count = (TextBox)window.FindName("TargetCountBox");
                var toggle = (CheckBox)window.FindName("StartMinimizedCheckBox");
                var retry = (Button)window.FindName("RetryCountButton");
                typeof(MainWindow).GetMethod("SetBusy", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(window, new object[] { false });
                Check(count.Text == "4" && toggle.IsEnabled, "Read after unlock failed.");
                File.SetAttributes(file, FileAttributes.ReadOnly);
                toggle.IsChecked = true;
                Check(toggle.IsChecked == false && !toggle.IsEnabled && !UserPreferences.LoadStartMinimizedOnAutoStart(),
                    "The failed change did not roll back.");
                window.SetSettingsViewVisible(false);
                count.Text = "7";
                window.CommitTargetCount();
                Check(UserPreferences.LoadTargetCount() == 4 && retry.Visibility == Visibility.Visible, "Missing retry state.");
                File.SetAttributes(file, FileAttributes.Normal);
                count.Text = ""; count.Text = "7";
                window.CommitTargetCount();
                Check(UserPreferences.LoadTargetCount() == 7 && retry.Visibility == Visibility.Collapsed, "Same-value retry failed.");
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                { count.Text = "8"; window.CommitTargetCount(); }
                retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(UserPreferences.LoadTargetCount() == 8 && !UserPreferences.LoadAutoCheckForUpdates() &&
                      UserPreferences.LoadRunAtWindowsStartup(), "Retry did not preserve other settings.");
            }
            finally
            {
                if (File.Exists(file)) File.SetAttributes(file, FileAttributes.Normal);
                window?.Close();
                if (original != null) File.WriteAllBytes(file, original);
                else File.Delete(file);
            }
        }

        internal static int Interrupt(string id, bool portable, int boundary)
        {
            var root = TestPath(id);
            Check(File.ReadAllText(Path.Combine(root, "fixture")) == id, "Not a test fixture.");
            InstallerEngine.ApplyPayloadTransactionForTests(root, portable, boundary, _ => Environment.Exit(42));
            return 1;
        }

        private static void WithInterrupted(bool portable, int step, Action<string> inspect)
        {
            var id = Guid.NewGuid().ToString("N");
            var root = TestPath(id);
            try
            {
                Mark(Path.Combine(root, "data"));
                File.WriteAllText(Path.Combine(root, "fixture"), id);
                File.WriteAllText(Path.Combine(root, portable ? InstallerEngine.PortableMarkerName : InstallerEngine.InstallMarkerName),
                    portable ? InstallerEngine.PortableMarkerValue : InstallerEngine.InstallMarkerValue);
                File.WriteAllText(Path.Combine(root, "data", "settings.ini"), "TargetInstanceCount=7");
                foreach (var name in new[] { "wechat_duokai.exe", "WechatDuokai.Core.dll", "wechat_duokai.exe.config", "README.md" })
                    File.WriteAllText(Path.Combine(root, name), "previous-" + name);
                using (var child = Process.Start(new ProcessStartInfo(typeof(Program).Assembly.Location,
                    "--interrupt-payload " + id + " " + portable + " " + step)
                    { UseShellExecute = false, CreateNoWindow = true }))
                    Check(child.WaitForExit(30000) && child.ExitCode == 42, "Child did not stop at the replacement boundary.");
                Check(ApplicationStorage.IsInstallationPending(root), "Interrupted payload is runnable at step " + step);
                inspect(root);
                Check(File.ReadAllText(Path.Combine(root, "data", "settings.ini")) == "TargetInstanceCount=7",
                    "Recovery touched user settings.");
            }
            finally { Program.DeleteTestDirectoryWithRetries(root); }
        }

        private static void VerifyRecovery(string root)
        {
            Check(App.Program.RecoverUpdate(root), "Pending update was ignored.");
            Check(!ApplicationStorage.IsInstallationPending(root) && !App.Program.RecoverUpdate(root), "Recovery was not idempotent.");
            foreach (var name in new[] { "wechat_duokai.exe", "WechatDuokai.Core.dll", "wechat_duokai.exe.config" })
                using (var stream = typeof(InstallerEngine).Assembly.GetManifestResourceStream("Payload." + name))
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    Check(File.ReadAllBytes(Path.Combine(root, name)).SequenceEqual(copy.ToArray()), "Mixed versions after recovery.");
                }
            Check(!Directory.EnumerateDirectories(Path.Combine(root, "data", "updates")).Any(), "Recovery left staging or backups.");
        }

        // Only executed under the disposable standard account in the Windows job.
        internal static void RegisteredRecovery()
        {
            var installed = InstallerEngine.DefaultInstallDirectory;
            Check(Environment.UserName.StartsWith("WcTest_", StringComparison.OrdinalIgnoreCase) &&
                InstallerEngine.IsRegisteredCopy(installed), "Requires the disposable installation.");
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WechatDuokai", true))
            {
                try
                {
                    key.SetValue("DisplayVersion", "0.0.1");
                    WithInterrupted(false, 1, VerifyRecovery);
                    Check((string)key.GetValue("DisplayVersion") == "0.0.1", "Other copy took over registration.");
                    WithInterrupted(false, 2, root =>
                    {
                        key.SetValue("InstallLocation", root);
                        VerifyRecovery(root);
                        Check((string)key.GetValue("DisplayVersion") == InstallerEngine.Version, "Registered version remained stale.");
                    });
                }
                finally
                {
                    key.SetValue("InstallLocation", installed);
                    key.SetValue("DisplayVersion", InstallerEngine.Version);
                }
            }
            Console.WriteLine("PASS: Interrupted update repairs only its own registered version.");
        }

        internal static void AbruptExitRecovery()
        {
            foreach (var portable in new[] { false, true })
                for (int step = 1; step <= (portable ? 12 : 11); step++)
                    WithInterrupted(portable, step, VerifyRecovery);
        }

        internal static void RecoveryVerification()
        {
            WithInterrupted(true, 2, root =>
            {
                var folder = Path.Combine(root, "data", "updates");
                var staged = Path.Combine(Directory.GetDirectories(folder, "staging-*").Single(), "WechatDuokai.Core.dll");
                var bytes = File.ReadAllBytes(staged);
                File.WriteAllText(staged, "different");
                try { App.Program.RecoverUpdate(root); throw new Exception("A modified stage was accepted."); }
                catch (InvalidDataException) { }
                Check(ApplicationStorage.IsInstallationPending(root) && Directory.GetDirectories(folder, "backup-*").Any(),
                    "An invalid stage lost recovery data.");
                File.WriteAllBytes(staged, bytes);
                using (File.Open(staged, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    try { App.Program.RecoverUpdate(root); throw new Exception("A locked stage was accepted."); }
                    catch (IOException) { }
                }
                VerifyRecovery(root);
            });
        }
    }
}
