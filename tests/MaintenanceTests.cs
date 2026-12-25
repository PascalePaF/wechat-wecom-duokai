using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using WechatDuokai.Core;
using WechatDuokai.Installer;
using WechatDuokai.App;

namespace WechatDuokai.Tests
{
    internal static class MaintenanceTests
    {
        private static void Check(bool condition, string error)
        {
            if (!condition) throw new InvalidOperationException(error);
        }

        private static string Isolated() => Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "maintenance-" + Guid.NewGuid().ToString("N"))).FullName;

        internal static void CleanupIsolation()
        {
            var root = Isolated();
            try
            {
                var a = Directory.CreateDirectory(Path.Combine(root, "安装")).FullName;
                var b = Directory.CreateDirectory(Path.Combine(root, "中文目录")).FullName;
                var other = Path.Combine(b, "请保留.txt");
                File.WriteAllText(other, "mine");
                File.WriteAllText(Path.Combine(a, InstallerEngine.InstallMarkerName), InstallerEngine.InstallMarkerValue);
                File.WriteAllText(Path.Combine(a, "wechat_duokai.exe"), "installed");
                File.WriteAllText(Path.Combine(b, InstallerEngine.PortableMarkerName), InstallerEngine.PortableMarkerValue);
                File.WriteAllText(Path.Combine(b, "wechat_duokai.exe"), "portable");
                File.WriteAllText(Path.Combine(b, "wechat_duokai-cleanup-v" + InstallerEngine.Version + ".exe"), "fixture");
                File.WriteAllText(Path.Combine(b, "wechat_duokai-cleanup-v0.0.1.exe"), "not a cleaner");
                var data = Path.Combine(b, "data");
                UserPreferences.SaveTargetCount(data, 6);
                File.WriteAllText(Path.Combine(data, "user.txt"), "mine");
                var candidates = new CleanupLocations { InstallDirectory = a, PackageRoot = b, SourceRoot = root };
                var scope = new CleanupScope(candidates, b);
                var selected = scope.Select(scope.OwnInstall, scope.OwnPortable, false, false);
                Check(InstallerEngine.ValidatePortableRoot(b) && selected.InstallDirectory == null &&
                    selected.PackageRoot == b && selected.SourceRoot == null && !CleanupScope.Preview(selected).Contains(a),
                    "A renamed copy selected the installation.");
                var external = new CleanupScope(candidates, Path.Combine(root, "other"));
                Check(!external.OwnInstall && !external.OwnPortable, "External cleaner defaulted to a different copy.");
                try { scope.Select(false, true, false, true); throw new Exception("Parent selection ignored an excluded child."); }
                catch (InvalidOperationException) { }
                var plan = new CleanupPlan { PackageRoot = selected.PackageRoot };
                CleanupScope.Validate(plan);
                var report = new List<string>();
                CleanupWorker.DeleteOwnedCopy(b, true, report);
                Check(File.ReadAllText(other) == "mine" && File.Exists(Path.Combine(data, "user.txt")) &&
                    File.Exists(Path.Combine(b, "wechat_duokai-cleanup-v0.0.1.exe")) &&
                    !File.Exists(Path.Combine(b, "wechat_duokai.exe")) && File.Exists(Path.Combine(a, "wechat_duokai.exe")) &&
                    report.Single().Contains("已保留"), "Cleanup deleted unrelated files or left its payload.");
                try { CleanupScope.Validate(plan); throw new Exception("Stale cleanup accepted."); }
                catch (IOException) { }
            }
            finally { Program.DeleteTestDirectoryWithRetries(root); }
        }

        internal static void LockedReport()
        {
            var root = Isolated();
            try
            {
                var data = Path.Combine(root, "data");
                UserPreferences.SaveTargetCount(data, 7);
                using (new FileStream(Path.Combine(data, "settings.ini"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var text = File.ReadAllText(new DiagnosticReportService().CreateReport(root, null, null, null, new InstanceManager()));
                    Check(text.Contains("每日版本检查=未读取") && text.Contains("开机自动启动设置=未读取") &&
                        text.Contains("自动启动时最小化=未读取") && text.Contains("目标窗口数=未读取") &&
                        text.Contains("设置读取=文件正被占用"), "Locked values looked disabled.");
                }
            }
            finally { Program.DeleteTestDirectoryWithRetries(root); }
        }

        internal static void ScreenAndWorker()
        {
            foreach (var scale in new[] { 1.25, 1.5, 2.0 })
            {
                var width = (scale == 2 ? 1920 : 1366) / scale;
                var height = (scale == 2 ? 1080 : 768) / scale - 48;
                var fit = MainWindow.CalculateInterfaceScale(width, height);
                Check(fit > 0 && 901 * fit <= width + 0.1 && 513 * fit <= height + 0.1, "Content would be clipped.");
            }
            var uiThread = Thread.CurrentThread.ManagedThreadId;
            var offUi = InstallWindow.RunInstallerAsync(() =>
                Thread.CurrentThread.ManagedThreadId != uiThread && Thread.CurrentThread.GetApartmentState() == ApartmentState.STA);
            Check(offUi.GetAwaiter().GetResult(), "Installer work ran on the dispatcher or lost STA.");
        }
    }
}
