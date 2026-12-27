using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WechatDuokai.App;
using WechatDuokai.Core;
using WechatDuokai.Installer;

namespace WechatDuokai.Tests
{
    internal static class Program
    {
        private const string MutexName = "_WeChat_App_Instance_Identity_Mutex_Name";
        private static readonly string CurrentVersion = InstallerEngine.Version;
        private static readonly string NextVersion = IncrementPatchVersion(CurrentVersion);

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "--interrupt-payload")
                return ReliabilityTests.Interrupt(args[1], bool.Parse(args[2]), int.Parse(args[3]));
            if (args.Length == 2 && args[0] == "--hold-mutex") return HoldMutex(args[1]);
            if (args.Length == 2 && args[0] == "--hold-file") return HoldFile(args[1]);
            if (args.Length == 5 && args[0] == "--abandon-wecom-registry")
                return AbandonWeComRegistrySession(args[1], args[2], args[3], int.Parse(args[4]));
            if (args.Length >= 4 && args[0] == "--snapshot")
                return SaveUiSnapshot(args[1], args[2], args[3], args.Length >= 6 ? args[4] : null, args.Length >= 6 ? args[5] : null);
            if (args.Length == 1 && args[0] == "--idle") { Thread.Sleep(30000); return 0; }
            if (args.Length == 1 && args[0] == "--test-standard-account")
            {
                try
                {
                    PrepareStandardUserProfile();
                    Console.WriteLine("Standard user profile ready. Installing.");
                    TestInstall();
                    TestUpgrade();
                    ReliabilityTests.RegisteredRecovery();
                    Assert(InstallerEngine.IsRegisteredCopy(InstallerEngine.DefaultInstallDirectory), "Missing user registration.");
                    CleanupTestInstall();
                    Assert(!InstallerEngine.IsRegisteredCopy(InstallerEngine.DefaultInstallDirectory) &&
                        !File.Exists(Path.Combine(InstallerEngine.StartMenuDirectory, "微窗助手.lnk")) &&
                        !File.Exists(Path.Combine(InstallerEngine.StartMenuDirectory, "完全卸载.lnk")), "User integration remains.");
                    return 0;
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine(error);
                    return 1;
                }
            }
            if (args.Length == 1 && args[0] == "--test-install") return TestInstall();
            if (args.Length == 1 && args[0] == "--test-upgrade") return TestUpgrade();
            if (args.Length == 1 && args[0] == "--cleanup-test-install") return CleanupTestInstall();
            if (args.Length == 3 && args[0] == "--verify-published-update")
                return SecurityRegressionTests.VerifyPublishedUpdate(args[1], args[2]);

            try
            {
                BootstrapWpf(typeof(MainWindow), "Light");
                Run("Launch preferences default off and survive atomic updates", LaunchTests.Preferences);
                Run("Only intentional startup and fixed shortcut arguments trigger fill", LaunchTests.Plans);
                Run("Desktop links preserve unrelated files, arguments and other copies", LaunchTests.Shortcuts);
                Run("Tray hides, restores and exits without re-running startup requests", LaunchTests.Tray);
                Run("Minimized startup integrates with the real tray and restores normal close on opt-out", LaunchTests.MinimizedLaunch);
                Run("Process signals route only the selected client to the matching copy", LaunchTests.Signals);
                Run("Restart shows the cached release and HTTP 503 disables stale install", TestUpdateUiCache);
            Run("Cleanup selects one exact copy and preserves unknown files", MaintenanceTests.CleanupIsolation);
            Run("Small work areas and installer STA remain responsive", MaintenanceTests.ScreenAndWorker);
            Run("Locked diagnostics identify unreadable settings", MaintenanceTests.LockedReport);
            Run("Each client keeps an independent pending exit", ShutdownRegressionTests.PendingExits);
            Run("Null application has zero instances", () =>
                    Assert(new InstanceManager().GetInstanceCount(null) == 0, "Expected zero."));
            Run("Settings tolerate invalid flags without changing startup or target", TestIndependentSettings);
            Run("Unverified snapshots and late launches never send an extra start", TestGuardedCounts);
                Run("Shared target count migrates V1.0.6 preferences and survives a restart", TestPreferenceRoundTrip);
                Run("Settings replace atomically in one file and preserve data on write failure", TestSingleSettingsFile);
                Run("A reopened main window restores the last valid target without writing during startup", TestTargetCountWindowReopen);
                Run("Conflicting settings and themes stay in the marked legacy directory", ReliabilityTests.MigrationConflicts);
                Run("Settings locks, same-value retry and read-only controls preserve choices", ReliabilityTests.SettingFailures);
                Run("Interrupted updates recover at every file boundary in both modes", ReliabilityTests.AbruptExitRecovery);
                Run("Recovery stops on changed files and resumes after unlock", ReliabilityTests.RecoveryVerification);
                Run("Per-user startup registration distinguishes moved and separate copies", TestWindowsStartupIntegration);
                Run("A second launch restores the minimized control window", TestSingleInstanceActivation);
                Run("Footer counts and settings navigation stay live and visible", TestFooterCountsAndSettings);
                Run("Split list computes deficits, preserves over-target windows and keeps background exit", TestSplitList);
                Run("Footer switches views and status expiry preserves errors", TestStatusFeedback);
                Run("QQ launches through its official executable and counts independent roots", TestQQDirectLaunch);
                Run("All themes fit ready-to-install actions and manual completion at minimum size", ThemeRegressionTests.ReadyToInstallLayouts);
                Run("Shared dialogs and pickers use the active theme", TestSharedDialogTheme);
                Run("Dark theme uses a restrained palette and theme-aware icon surfaces", TestDarkThemeComfortPalette);
                Run("Classic and seasonal preferences round-trip across the app and both helpers", ThemeRegressionTests.SharedThemeRoundTrip);
                Run("Five theme families retain independent system, light and dark modes", ThemeRegressionTests.FamilyModes);
                Run("Christmas day and night retain contrast and survive installer handoff", ThemeRegressionTests.ChristmasPalette);
                Run("New Year day and night retain contrast and survive installer handoff", ThemeRegressionTests.NewYearPalette);
                Run("Spring Festival retains its red packet, readable labels and installer handoff", ThemeRegressionTests.SpringFestivalPalette);
                Run("Spring Festival street yields to controls and live status messages", ThemeRegressionTests.SpringStreetAndGreeting);
                Run("Halloween day palette remains readable and toggles within the seasonal pair", ThemeRegressionTests.HalloweenDayPalette);
                Run("Seasonal artwork, native window icons and classic resources switch together", ThemeRegressionTests.SeasonalArtworkRoundTrip);
                Run("Seasonal layouts keep decoration passive and button labels inside controls", ThemeRegressionTests.SeasonalLayoutMatrix);
                Run("Theme choices have a dedicated responsive and accessible settings tab", ThemeRegressionTests.ThemePageNavigation);
                Run("Header theme button opens the theme page and returns to the main window", ThemeRegressionTests.HeaderThemeNavigation);
                Run("Oversized local configuration fails safely and theme write failures are reported", ThemeRegressionTests.BoundedLocalState);
                Run("Closing during startup recovery cannot revive timers or access disposed cancellation", ThemeRegressionTests.CloseDuringStartupRecovery);
                Run("Renamed executables cannot impersonate an official client", TestClientExecutableValidation);
                Run("Publisher identity rejects lookalike and missing legal organizations", SecurityRegressionTests.PublisherIdentity);
                Run("Update response bodies honor deadlines and caller cancellation", SecurityRegressionTests.StreamingTimeouts);
                Run("GitHub API metadata cannot exceed the bounded response limit", SecurityRegressionTests.ApiResponseLimit);
                Run("Local storage refuses directory and file redirection", SecurityRegressionTests.LocalStorageBoundary);
                Run("Shared themes and update plans refuse redirected persistence", SecurityRegressionTests.SharedPersistenceBoundary);
                Run("Process environment groups roots and supports deterministic launch tests", TestProcessEnvironmentAbstraction);
                Run("Exit-all closes only exact-path processes in the current Windows session", TestSafeExitAll);
                Run("Windows exit layer revalidates and closes the exact requested process", TestWindowsProcessExitBoundary);
                Run("Shutdown family selection rejects unrelated accounts, sessions and executable identities", ShutdownRegressionTests.FamilyScope);
                Run("Shutdown ancestry keeps orphan proof but rejects reused process identifiers", ShutdownRegressionTests.AncestryIdentity);
                Run("Shutdown helper trust requires an allowed image and preserves its file lease", ShutdownRegressionTests.HelperTrustBoundary);
                Run("Shutdown waits for stable emptiness and closes short-lived restarts", ShutdownRegressionTests.ConvergentShutdown);
                Run("Late exit and transient inspection errors use the settled result", ShutdownRegressionTests.LateShutdownResults);
                Run("Shutdown distinguishes hidden background, denied access and failed inspection", ShutdownRegressionTests.PreciseShutdownResults);
                Run("Shutdown honors cancellation and does not retain stale success", ShutdownRegressionTests.Cancellation);
                Run("Native process handles reject stale birth time, path and account identity", ShutdownRegressionTests.NativeIdentityBoundary);
                Run("Native shutdown closes its verified family and preserves an unrelated same-named helper", ShutdownRegressionTests.NativeFamilyExit);
                Run("Native shutdown captures a child spawned as its parent closes", ShutdownRegressionTests.NativeLateChild);
                Run("Startup recovery exceptions fail closed without crashing or changing registry state", ShutdownRegressionTests.RecoveryFailure);
                Run("WeCom extended launch policy is temporary and reaches three instances", TestWeComExtendedLaunchPolicy);
                Run("WeCom registry journal recovers crashes and preserves external changes", TestWeComCrashRecovery);
                Run("Diagnostics stay inside the selected local application directory", TestLocalDiagnostics);
                Run("Settings diagnostics detect missing, writable, read-only and locked files without changing settings", TestSettingsFileStatus);
                Run("All persistent runtime data stays below the application directory", TestApplicationStorageLayout);
                Run("Legacy AppData settings migrate into the application directory", TestLegacyStorageMigration);
                Run("GitHub release metadata exposes only verified one-click update assets", TestReleaseMetadataParsing);
                Run("Static Release manifests provide quota-free verified update metadata", TestStaticUpdateManifest);
                Run("Update checks survive an exhausted unauthenticated GitHub API quota", TestRateLimitedUpdateFallback);
                Run("Automatic update checks cache, stagger and back off locally", TestUpdateCheckSchedule);
                Run("Automatic checks continue after startup and honor setting changes", TestAutomaticUpdateCoordinator);
                Run("Verified update downloads reuse only an untampered local cache", TestVerifiedUpdateCache);
                Run("GitHub networking safely honors explicit HTTP proxy environments", TestNetworkProxyPolicy);
                Run("Update mode detection accepts only marked install and portable roots", TestUpdateModeDetection);
                Run("Transactional update preserves data and rolls back interrupted replacement", TestUpdateTransaction);
                Run("Manual installation rolls back interrupted payload replacement", TestManualInstallTransaction);
                Run("Locked fresh-install staging retains a safe retryable recovery marker", ShutdownRegressionTests.LockedInstallRecovery);
                Run("Cleanup refuses drive roots", () =>
                    Assert(!InstallerEngine.ValidateSourceRoot(Path.GetPathRoot(Environment.SystemDirectory)),
                        "A drive root must never be accepted as a source directory."));
                Run("Project source marker is recognized", () =>
                    Assert(InstallerEngine.ValidateSourceRoot(FindProjectRoot()), "Expected marked source root."));
                Run("Custom installation paths are validated safely", TestCustomInstallPathValidation);
                Run("Installer identifies only the exact running target before overwrite", TestRunningInstallDetection);
                Run("Project, manifests and release binaries share one product version", TestVersionIdentity);
                Run("All release windows use native movable title bars", TestNativeWindowChrome);
                Run("Taskbar and executable icons use the current green-blue product mark", TestProductIconIdentity);
                Run("Installer shortcuts carry the same stable taskbar identity as their processes", TestShortcutTaskbarIdentity);
                Run("Main window responds from minimum size through maximized layouts", TestResponsiveLayoutMatrix);
                Run("Install cannot launch before explicit confirmation", TestExplicitLaunchPolicy);
                Run("Installer embeds the exact application and core payload", TestEmbeddedPayloads);
                Run("Setup and cleanup are separate compiled identities", TestSeparateInstallerIdentities);
                Run("Known WeChat mutex can be released without terminating its process", TestMutexRelease);
                Run("Modern WeChat lock file can be released without terminating its process", TestFileLockRelease);
                Console.WriteLine("All smoke tests passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        private static int HoldMutex(string readyFile)
        {
            var mutex = new Mutex(true, MutexName, out var created);
            File.WriteAllText(readyFile, created ? "ready" : "not-created");
            Thread.Sleep(30000);
            GC.KeepAlive(mutex);
            return 0;
        }

        private static int HoldFile(string filePath)
        {
            var stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            File.WriteAllText(filePath + ".ready", "ready");
            Thread.Sleep(30000);
            GC.KeepAlive(stream);
            return 0;
        }

        private static int AbandonWeComRegistrySession(string registryPath, string gateName,
            string dataDirectory, int targetCount)
        {
            var policy = new WindowsWeComLaunchPolicy(registryPath, gateName, dataDirectory);
            var scope = policy.BeginLaunchSession(targetCount);
            GC.KeepAlive(scope);
            // Deliberately do not dispose: process exit models a crash or sudden power loss.
            return 0;
        }

        internal static void BootstrapWpf(Type anchorType, string themeName)
        {
            if (Application.Current == null)
            {
                _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            }

            Application.Current.Resources.MergedDictionaries.Clear();
            Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/" + anchorType.Assembly.GetName().Name +
                                 ";component/Themes/ThemeResources.xaml", UriKind.Absolute)
            });
            SetAssemblyTheme(anchorType, themeName);
        }

        private static void SetAssemblyTheme(Type anchorType, string themeName)
        {
            var managerType = anchorType.Assembly.GetType("WechatDuokai.Presentation.ThemeManager", true);
            var themeType = anchorType.Assembly.GetType("WechatDuokai.Presentation.AppTheme", true);
            var themeValue = Enum.Parse(themeType, themeName);
            var method = managerType.GetMethod("SetTheme", BindingFlags.Static | BindingFlags.NonPublic);
            Assert(method != null, "Theme manager entry point is missing.");
            method.Invoke(null, new[] { themeValue, (object)false });
        }

        private static int SaveUiSnapshot(string windowName, string outputPath, string themeName, string requestedWidth, string requestedHeight)
        {
            Type windowType;
            var showInstallerCompletion = false;
            var showMainSettings = false;
            var showMainAbout = false;
            var showMainThemes = false;
            bool? previousAutoCheck = null;
            switch (windowName.ToLowerInvariant())
            {
                case "main": windowType = typeof(MainWindow); break;
                case "main-launch":
                case "main-settings":
                    windowType = typeof(MainWindow);
                    showMainSettings = true;
                    break;
                case "main-about":
                    windowType = typeof(MainWindow);
                    showMainSettings = true;
                    showMainAbout = true;
                    break;
                case "main-themes":
                    windowType = typeof(MainWindow);
                    showMainSettings = true;
                    showMainThemes = true;
                    break;
                case "installer": windowType = typeof(InstallWindow); break;
                case "installer-complete":
                    windowType = typeof(InstallWindow);
                    showInstallerCompletion = true;
                    break;
                case "uninstaller": windowType = LoadCleanupWindowType(); break;
                case "dialog":
                case "dialog-confirm":
                case "exit-confirm":
                case "exit-result": windowType = FindPresentationType(typeof(MainWindow), "ThemedDialogWindow"); break;
                case "picker-file":
                case "picker-folder": windowType = FindPresentationType(typeof(MainWindow), "ThemedPathPicker"); break;
                default: throw new ArgumentException("Unknown window: " + windowName);
            }

            BootstrapWpf(windowType, themeName);
            if (windowType == typeof(MainWindow))
            {
                previousAutoCheck = UserPreferences.LoadAutoCheckForUpdates();
                UserPreferences.SaveAutoCheckForUpdates(false);
            }
            Window window;
            switch (windowName.ToLowerInvariant())
            {
                case "dialog":
                    window = CreateThemedDialog("安装完成", "微窗助手已安装完成。确认后可启动应用。", false, false);
                    break;
                case "dialog-confirm":
                    window = CreateThemedDialog("关闭正在运行的程序？",
                        "安装时检测到微窗助手正在运行。确认关闭后继续安装，新版本会保留已有设置。", true, true, "关闭并继续");
                    break;
                case "exit-confirm":
                    window = CreateThemedDialog("退出全部微信窗口？",
                        "将关闭 3 个微信窗口和相关后台进程。", true, true, "全部退出");
                    break;
                case "exit-result":
                    window = CreateThemedDialog("退出结果", ClientShutdownWorkflow.FormatResult("微信",
                        new ExitAllResult { AfterCount = 0, RemainingProcessCount = 2, AccessDeniedProcessCount = 2 }, true), false, true);
                    break;
                case "picker-file":
                    window = CreateThemedPicker("File", "选择官方程序",
                        FindProjectRoot(), new[] { "QQ.exe", "Weixin.exe", "WXWork.exe" });
                    break;
                case "picker-folder":
                    window = CreateThemedPicker("Folder", "选择安装位置",
                        FindProjectRoot(), null);
                    break;
                default:
                    window = (Window)Activator.CreateInstance(windowType);
                    break;
            }
            try
            {
                double width;
                double height;
                if (double.TryParse(requestedWidth, out width)) window.Width = Math.Max(window.MinWidth, width);
                if (double.TryParse(requestedHeight, out height)) window.Height = Math.Max(window.MinHeight, height);
                if (showInstallerCompletion)
                {
                    var method = typeof(InstallWindow).GetMethod("EnterCompletedState",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert(method != null, "Installer completion state is missing.");
                    method.Invoke(window, null);
                }
                if (showMainSettings)
                {
                    ((MainWindow)window).SetSettingsViewVisible(true);
                    if (showMainAbout)
                    {
                        ((MainWindow)window).SetSettingsSection(true);
                    }
                    if (showMainThemes) ((MainWindow)window).SetSettingsSection(MainWindow.SettingsSection.Themes);
                    if (windowName == "main-launch") ((MainWindow)window).SetSettingsSection(MainWindow.SettingsSection.Launch);
                }
                window.ShowInTaskbar = false;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -10000;
                window.Top = -10000;
                window.Show();
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                Thread.Sleep(250);
                ApplySnapshotPrivacy(window, windowName);
                window.UpdateLayout();
                AssertSnapshotPrivacy(window);
                var visual = window.Content as FrameworkElement ?? window;
                var renderedWidth = Math.Max(1, (int)Math.Ceiling(visual.ActualWidth));
                var renderedHeight = Math.Max(1, (int)Math.Ceiling(visual.ActualHeight));
                var bitmap = new RenderTargetBitmap(renderedWidth, renderedHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    encoder.Save(output);
                }
            }
            finally
            {
                window.Close();
                if (previousAutoCheck.HasValue)
                {
                    UserPreferences.SaveAutoCheckForUpdates(previousAutoCheck.Value);
                }
                Application.Current.Shutdown();
            }
            return 0;
        }

        private static void TestIndependentSettings()
        {
            var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "fields-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                UserPreferences.SaveTargetCount(dir, 7);
                var file = Path.Combine(dir, "settings.ini");
                File.WriteAllText(file, " TargetInstanceCount = 7 \nAutoDownloadUpdates=0\nRunAtWindowsStartup=bad\nStartupExecutableBase64=!");
                Assert(UserPreferences.TryReadSettings(dir, out var snapshot) && snapshot.HasSavedCount &&
                    snapshot.TargetCount == 7 && !snapshot.StartupValid && snapshot.InvalidFields.Count == 2 &&
                    !snapshot.AutoDownload, "A single invalid preference blocked unrelated settings.");
                File.WriteAllText(file, "TargetInstanceCount=20\nAutoCheckForUpdates=bad");
                Assert(UserPreferences.TryReadSettings(dir, out snapshot) && !snapshot.HasSavedCount &&
                    snapshot.TargetCount == 2 && !snapshot.AutoCheck, "Invalid values looked saved.");
            }
            finally { Directory.Delete(dir, true); }
        }

        private static void TestGuardedCounts()
        {
            var app = new AppDefinition(AppKind.QQ, "QQ", Process.GetCurrentProcess().MainModule.FileName);
            var environment = new LaunchingFakeProcessEnvironment(app.ExecutablePath, 1) { MissingParents = true };
            var manager = new InstanceManager(environment);
            Assert(manager.GetInstanceCount(app) < 0, "Unknown parent table reported a window count.");
            environment.MissingParents = false;
            environment.Unavailable = true;
            var unavailable = manager.EnsureTargetCountAsync(app, 2, null, CancellationToken.None).GetAwaiter().GetResult();
            Assert(!unavailable.Success && unavailable.StartedCount == 0, "An unverified process was treated as absent.");
            environment = new LaunchingFakeProcessEnvironment(app.ExecutablePath, 0) { AppearsOnRead = 4 };
            manager = new InstanceManager(environment);
            var late = manager.EnsureTargetCountAsync(app, 1, null, CancellationToken.None).GetAwaiter().GetResult();
            Assert(late.Success && late.StartedCount == 0 && late.AfterCount == 1, "A late launch exceeded the target.");
        }

        private static void ApplySnapshotPrivacy(Window window, string scenario)
        {
            Action<string, string> setText = (name, value) =>
            {
                var element = window.FindName(name);
                if (element is TextBlock text) text.Text = value;
                else if (element is TextBox box) box.Text = value;
            };
            if (window is MainWindow)
            {
                var main = (MainWindow)window;
                SetPrivateField(main, "_loadingTargetCount", true);
                setText("TargetCountBox", "3");
                SetPrivateField(main, "_targetCount", 3);
                SetPrivateField(main, "_loadingTargetCount", false);
                if (scenario == "main-launch")
                {
                    SetPrivateField(main, "_initializingSettings", true);
                    main.TrayCheckBox.IsChecked = main.AutoFillCheckBox.IsChecked = true;
                    main.FillQQCheckBox.IsChecked = false;
                    main.FillWeChatCheckBox.IsChecked = main.FillWeComCheckBox.IsChecked = true;
                    SetPrivateField(main, "_initializingSettings", false);
                }
                InvokePrivate(main, "SetBusy", false);
                main.PresentCounts(new ClientReading(2), new ClientReading(3), new ClientReading(0));
                foreach (var button in new[] { main.QQButton, main.WeChatButton, main.WeComButton })
                    button.BeginAnimation(UIElement.OpacityProperty, null);
                setText("CountSaveHint", "✓  已自动保存");
                setText("FooterStatus", string.Empty);
                setText("UpdateScheduleText", "自动检查已关闭");
                setText("UpdateStatusText", "可手动检查更新");
            }
            setText("InstallPathText", @"C:\Apps\WechatDuokai");
            setText("PortablePathText", @"D:\Apps\微窗助手绿色版");
            setText("ArtifactPathText", "未关联");
            setText("SourcePathText", "未关联");
            if (window.FindName("InstallOption") is CheckBox installed)
            {
                installed.IsEnabled = true;
                installed.IsChecked = true;
                ((CheckBox)window.FindName("PortableOption")).IsEnabled = true;
                ((CheckBox)window.FindName("SourceOption")).IsEnabled = false;
                ((CheckBox)window.FindName("ArtifactOption")).IsEnabled = false;
                setText("ScopeSummary", "已选择 1 项 · 下一步核对完整路径");
            }
            if (!scenario.StartsWith("picker-", StringComparison.OrdinalIgnoreCase)) return;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var pathBox = (TextBox)window.GetType().GetField("_pathBox", flags).GetValue(window);
            var entries = (StackPanel)window.GetType().GetField("_entriesPanel", flags).GetValue(window);
            pathBox.Text = @"C:\Apps\Tencent";
            entries.Children.Clear();
            foreach (var name in new[] { "QQ", "Weixin", "WXWork" })
                entries.Children.Add(new Button { Content = "▸   " + name, Height = 38,
                    Margin = new Thickness(0, 0, 0, 3), Padding = new Thickness(12, 0, 12, 0),
                    Style = (Style)Application.Current.FindResource("PickerRowButtonStyle") });
            ((TextBlock)window.GetType().GetField("_pageText", flags).GetValue(window)).Text = "第 1 / 1 页";
            ((Button)window.GetType().GetField("_previousPage", flags).GetValue(window)).IsEnabled = false;
            ((Button)window.GetType().GetField("_nextPage", flags).GetValue(window)).IsEnabled = false;
        }

        private static void AssertSnapshotPrivacy(DependencyObject element)
        {
            var text = element is TextBlock block ? block.Text : element is TextBox box ? box.Text : null;
            if (text != null)
                Assert(!System.Text.RegularExpressions.Regex.IsMatch(text,
                    @"(?i)[a-z]:\\(?:Users\\(?!Public\\|Default\\|runneradmin\\)|Acode\\|中文安装地址\\|EnglishDownloadInstallPath\\)"),
                    "Screenshot contains a non-demo local path.");
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
                AssertSnapshotPrivacy(VisualTreeHelper.GetChild(element, index));
        }

        private static Type FindPresentationType(Type anchor, string name)
        {
            return anchor.Assembly.GetType("WechatDuokai.Presentation." + name, true);
        }

        private static Window CreateThemedDialog(string title, string message,
            bool confirmation, bool warning, string confirmText = "确定", Type anchor = null)
        {
            return (Window)Activator.CreateInstance(
                FindPresentationType(anchor ?? typeof(MainWindow), "ThemedDialogWindow"),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object[] { title, message, confirmation, warning, confirmText }, null);
        }

        private static Window CreateThemedPicker(string modeName, string title,
            string initialDirectory, string[] allowedFiles, Type anchor = null)
        {
            var typeAnchor = anchor ?? typeof(MainWindow);
            var pickerMode = FindPresentationType(typeAnchor, "PickerMode");
            return (Window)Activator.CreateInstance(
                FindPresentationType(typeAnchor, "ThemedPathPicker"),
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null, new object[] { Enum.Parse(pickerMode, modeName), title,
                    initialDirectory, allowedFiles }, null);
        }

        private static void TestPreferenceRoundTrip()
        {
            var testDirectory = Path.Combine(Path.GetTempPath(), "wechat-duokai-preferences-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.WeChat) == 2,
                    "Missing WeChat target should default to 2.");
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.WeCom) == 2,
                    "Missing WeCom target should default to 2.");
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.QQ) == 2,
                    "Missing QQ target should default to the shared value of 2.");
                Assert(UserPreferences.LoadAutoCheckForUpdates(testDirectory),
                    "Missing update preference should preserve the safe historical default.");
                Assert(!UserPreferences.LoadAutoDownloadUpdates(testDirectory) &&
                       !UserPreferences.LoadRunAtWindowsStartup(testDirectory) &&
                       !UserPreferences.LoadStartMinimizedOnAutoStart(testDirectory),
                    "New startup/update preferences do not have safe first-run defaults.");

                Directory.CreateDirectory(testDirectory);
                File.WriteAllText(Path.Combine(testDirectory, UserPreferences.DataMarkerName),
                    UserPreferences.DataMarkerValue, Encoding.UTF8);
                File.WriteAllText(Path.Combine(testDirectory, "settings.ini"),
                    "WeChatTargetInstanceCount=7\r\nWeComTargetInstanceCount=4\r\n", Encoding.UTF8);
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.WeChat) == 7,
                    "The V1.0.6 WeChat target should take migration priority.");
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.WeCom) == 7,
                    "Both clients must use the same migrated target count.");

                UserPreferences.SaveTargetCount(testDirectory, 5);
                Assert(UserPreferences.LoadTargetCount(testDirectory, AppKind.WeChat) == 5 &&
                       UserPreferences.LoadTargetCount(testDirectory, AppKind.WeCom) == 5 &&
                       UserPreferences.LoadTargetCount(testDirectory, AppKind.QQ) == 5,
                    "The shared target count was not preserved for all three clients.");
                UserPreferences.SaveAutoCheckForUpdates(testDirectory, false);
                Assert(!UserPreferences.LoadAutoCheckForUpdates(testDirectory),
                    "Automatic version-check preference was not preserved.");
                UserPreferences.SaveAutoDownloadUpdates(testDirectory, true);
                UserPreferences.SaveRunAtWindowsStartup(testDirectory, true);
                UserPreferences.SaveStartMinimizedOnAutoStart(testDirectory, false);
                Assert(UserPreferences.LoadAutoDownloadUpdates(testDirectory) &&
                       UserPreferences.LoadRunAtWindowsStartup(testDirectory) &&
                       !UserPreferences.LoadStartMinimizedOnAutoStart(testDirectory),
                    "Startup and verified-download preferences were not preserved.");
                var custom = Path.Combine(testDirectory, "Weixin.exe");
                UserPreferences.SaveCustomClientPath(testDirectory, AppKind.WeChat, custom);
                Assert(UserPreferences.LoadCustomClientPath(testDirectory, AppKind.WeChat) == Path.GetFullPath(custom),
                    "Custom client path was not preserved.");
                var qqCustom = Path.Combine(testDirectory, "QQ.exe");
                UserPreferences.SaveCustomClientPath(testDirectory, AppKind.QQ, qqCustom);
                Assert(UserPreferences.LoadCustomClientPath(testDirectory, AppKind.QQ) == Path.GetFullPath(qqCustom),
                    "Custom QQ path was not preserved independently.");
                Assert(UserPreferences.HasValidMarker(testDirectory), "User-data marker is invalid.");

                var settings = File.ReadAllText(Path.Combine(testDirectory, "settings.ini"));
                Assert(settings.Contains("TargetInstanceCount=5") &&
                       !settings.Contains("WeChatTargetInstanceCount") &&
                       !settings.Contains("WeComTargetInstanceCount"),
                    "V1.0.6's separate target keys were not canonicalized to one shared value.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(testDirectory);
            }
        }

        private static void TestSingleSettingsFile()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-settings-recovery-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, UserPreferences.DataMarkerName),
                    UserPreferences.DataMarkerValue, Encoding.UTF8);
                UserPreferences.SaveTargetCount(root, 4);
                using (var markerReader = new FileStream(
                           Path.Combine(root, UserPreferences.DataMarkerName), FileMode.Open,
                           FileAccess.Read, FileShare.Read))
                {
                    UserPreferences.SaveAutoCheckForUpdates(root, false);
                }
                var settings = Path.Combine(root, "settings.ini");
                var backup = settings + ".bak";
                Assert(Directory.GetFiles(root, "settings.ini*").SequenceEqual(new[] { settings }),
                    "Saving preferences created an additional settings file.");
                File.WriteAllText(backup, "TargetInstanceCount=9");
                using (var reader = new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    try
                    {
                        UserPreferences.SaveTargetCount(root, 6);
                        throw new Exception("A locked settings file was replaced.");
                    }
                    catch (IOException) { }
                    Assert(UserPreferences.LoadTargetCount(root) == 4 &&
                           !UserPreferences.LoadAutoCheckForUpdates(root),
                        "A failed save changed the last complete settings.");
                }
                UserPreferences.SaveTargetCount(root, 6);
                Assert(UserPreferences.LoadTargetCount(root) == 6, "Retried count was not read from the current file.");
                Assert(!UserPreferences.LoadAutoCheckForUpdates(root), "Retried save changed the update preference.");
                Assert(File.ReadAllText(backup) == "TargetInstanceCount=9", "Retried save changed the old backup.");
                var written = Directory.GetFiles(root, "settings.ini*");
                Assert(written.Length == 2 && written.Contains(settings) && written.Contains(backup),
                    "Unexpected settings entries after save: " + string.Join(", ", written.Select(Path.GetFileName)));

                var executable = Path.Combine(root, "wechat_duokai.exe");
                UserPreferences.SaveStartupRegistration(root, true, executable);
                Assert(UserPreferences.LoadRunAtWindowsStartup(root) &&
                       UserPreferences.LoadStartupRegisteredPath(root) == executable,
                    "The current copy's startup path was not persisted with its setting.");
                UserPreferences.SaveStartupRegistration(root, false, null);
                Assert(!UserPreferences.LoadRunAtWindowsStartup(root) &&
                       UserPreferences.LoadStartupRegisteredPath(root) == null,
                    "Disabling startup left an ownership path in preferences.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestTargetCountWindowReopen()
        {
            var settings = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var previous = File.Exists(settings) ? File.ReadAllBytes(settings) : null;
            try
            {
                UserPreferences.SaveTargetCount(7);
                var savedAt = File.GetLastWriteTimeUtc(settings);
                var first = new MainWindow();
                try
                {
                    var countBox = (TextBox)first.FindName("TargetCountBox");
                    Assert(countBox.Text == "7" && File.GetLastWriteTimeUtc(settings) == savedAt,
                        "Opening the UI changed the stored target.");
                    ((Button)first.FindName("IncreaseButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(countBox.Text == "8" && UserPreferences.LoadTargetCount() == 8,
                        "The plus button did not save the changed target.");
                    foreach (var invalid in new[] { "11", "20", "" })
                    {
                        if (invalid.Length > 0) countBox.Text = invalid.Substring(0, 1);
                        countBox.Text = invalid;
                        first.CommitTargetCount();
                        Assert(countBox.Text == "8" && UserPreferences.LoadTargetCount() == 8,
                            "An incomplete target was persisted.");
                    }
                    countBox.Text = "1";
                    Assert(UserPreferences.LoadTargetCount() == 8, "A partial keystroke was saved.");
                    countBox.Text = "10";
                    first.CommitTargetCount();
                    countBox.Text = "11";
                    first.CommitTargetCount();
                    Assert(UserPreferences.LoadTargetCount() == 10,
                        "A valid typed target was not saved or was overwritten by invalid input.");
                }
                finally { first.Close(); }

                var reopened = new MainWindow();
                try
                {
                    Assert(((TextBox)reopened.FindName("TargetCountBox")).Text == "10",
                        "The reopened window did not restore the last valid target.");
                }
                finally { reopened.Close(); }
            }
            finally
            {
                if (previous == null) File.Delete(settings);
                else File.WriteAllBytes(settings, previous);
            }
        }

        private static void TestWindowsStartupIntegration()
        {
            Assert(WechatDuokai.App.Program.HasArgument(
                       new[] { "--theme=dark", "--AUTOSTART" }, "--autostart") &&
                   !WechatDuokai.App.Program.HasArgument(
                       new[] { "--autostart-extra" }, "--autostart"),
                "The automatic-start argument was not matched exactly.");

            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-startup-" + Guid.NewGuid().ToString("N"));
            var registryPath = @"Software\WechatDuokai.Tests\" + Guid.NewGuid().ToString("N");
            const string valueName = "WechatDuokaiTest";
            try
            {
                var first = Path.Combine(root, "first", "wechat_duokai.exe");
                var second = Path.Combine(root, "second", "wechat_duokai.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(first));
                Directory.CreateDirectory(Path.GetDirectoryName(second));
                File.WriteAllText(first, "first");
                File.WriteAllText(second, "second");

                var startupType = typeof(MainWindow).Assembly.GetType(
                    "WechatDuokai.Presentation.WindowsStartupIntegration", true);
                var synchronize = startupType.GetMethod("SynchronizeCore",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var remove = startupType.GetMethod("RemoveIfOwnedByExactExecutablesCore",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var replaceOwned = startupType.GetMethod("ReplaceOwnedStartupIfUnchangedCore",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var build = startupType.GetMethod("BuildCommand",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert(synchronize != null && remove != null && replaceOwned != null &&
                       build != null,
                    "Startup integration test hooks are unavailable.");

                var created = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, true, first, null });
                Assert(GetInternalBoolean(created, "Succeeded") &&
                       GetInternalBoolean(created, "Enabled") &&
                       GetInternalBoolean(created, "Changed"),
                    "A valid current-user startup entry was not created.");

                var separateCopy = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, true, second, null });
                var separateCopyDisabled = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, false, second, null });
                var expectedFirst = (string)build.Invoke(null, new object[] { first });
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, false))
                {
                    Assert(!GetInternalBoolean(separateCopy, "Succeeded") &&
                           GetInternalBoolean(separateCopy, "Conflict") &&
                           GetInternalBoolean(separateCopyDisabled, "Conflict") &&
                           string.Equals(key?.GetValue(valueName) as string, expectedFirst,
                               StringComparison.Ordinal),
                        "A second portable copy changed the first copy's startup registration.");
                }

                var observedCommand = separateCopy.GetType().GetProperty("ExistingOwnedCommand",
                    BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(separateCopy) as string;
                Assert(string.Equals(observedCommand, expectedFirst, StringComparison.Ordinal),
                    "A same-product startup conflict did not retain the observed value for consent.");
                var approvedSwitch = replaceOwned.Invoke(null,
                    new object[] { registryPath, valueName, observedCommand, second });
                var expectedSecond = (string)build.Invoke(null, new object[] { second });
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    Assert(GetInternalBoolean(approvedSwitch, "Succeeded") &&
                           string.Equals(key?.GetValue(valueName) as string, expectedSecond,
                               StringComparison.Ordinal),
                        "Explicitly approved startup switching did not target the current copy.");
                    var staleSwitch = replaceOwned.Invoke(null,
                        new object[] { registryPath, valueName, observedCommand, first });
                    Assert(!GetInternalBoolean(staleSwitch, "Succeeded") &&
                           string.Equals(key?.GetValue(valueName) as string, expectedSecond,
                               StringComparison.Ordinal),
                        "A changed startup value was overwritten after an outdated confirmation.");
                    key?.SetValue(valueName, expectedFirst, RegistryValueKind.String);
                }

                var repaired = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, true, second, first });
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, false))
                {
                    Assert(GetInternalBoolean(repaired, "Succeeded") &&
                           GetInternalBoolean(repaired, "Changed") &&
                           string.Equals(key?.GetValue(valueName) as string, expectedSecond,
                               StringComparison.Ordinal),
                        "A moved portable executable did not repair its startup path.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key?.SetValue(valueName, "\"C:\\Windows\\notepad.exe\" --autostart",
                        RegistryValueKind.String);
                }
                var conflict = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, true, second, first });
                Assert(!GetInternalBoolean(conflict, "Succeeded") &&
                       GetInternalBoolean(conflict, "Conflict"),
                    "An unrelated same-name startup entry was overwritten.");
                var disabledConflict = synchronize.Invoke(null,
                    new object[] { registryPath, valueName, false, second, first });
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, false))
                {
                    Assert(GetInternalBoolean(disabledConflict, "Succeeded") &&
                           GetInternalBoolean(disabledConflict, "Conflict") &&
                           (key?.GetValue(valueName) as string)?.Contains("notepad.exe") == true,
                        "Disabling the app removed an external conflicting startup entry.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key?.SetValue(valueName,
                        (string)build.Invoke(null, new object[] { second }),
                        RegistryValueKind.String);
                }
                var wrongTargetRemoved = (bool)remove.Invoke(null,
                    new object[] { registryPath, valueName, new[] { first } });
                var exactTargetRemoved = (bool)remove.Invoke(null,
                    new object[] { registryPath, valueName, new[] { second } });
                Assert(!wrongTargetRemoved && exactTargetRemoved,
                    "Cleanup did not enforce exact executable ownership for the startup entry.");
            }
            finally
            {
                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(registryPath, false);
                }
                catch (Exception)
                {
                    // The isolated test key may already be absent.
                }
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static bool GetInternalBoolean(object target, string propertyName)
        {
            var property = target?.GetType().GetProperty(propertyName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            return property != null && (bool)property.GetValue(target);
        }

        private static void TestSingleInstanceActivation()
        {
            var window = new Window
            {
                Width = 300,
                Height = 200,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false
            };
            try
            {
                window.Show();
                window.WindowState = WindowState.Minimized;
                var eventName = "Local\\WechatDuokai.Tests.Activate." +
                                Guid.NewGuid().ToString("N");
                using (var firstCopy = new EventWaitHandle(false,
                           EventResetMode.AutoReset, eventName))
                {
                    var listener = WechatDuokai.App.SingleInstanceActivation.Register(
                        firstCopy, window.Dispatcher, window);
                    try
                    {
                        using (var secondCopy = EventWaitHandle.OpenExisting(eventName))
                            secondCopy.Set();
                        var deadline = DateTime.UtcNow.AddSeconds(3);
                        while (window.WindowState == WindowState.Minimized &&
                               DateTime.UtcNow < deadline)
                        {
                            var frame = new DispatcherFrame();
                            window.Dispatcher.BeginInvoke(new Action(() =>
                                frame.Continue = false), DispatcherPriority.ApplicationIdle);
                            Dispatcher.PushFrame(frame);
                            Thread.Sleep(10);
                        }
                        Assert(window.WindowState == WindowState.Normal && window.IsVisible,
                            "A second launch signal did not restore the already-running window.");
                    }
                    finally
                    {
                        listener.Unregister(null);
                    }
                }
            }
            finally
            {
                window.Close();
            }
        }

        private static void TestFooterCountsAndSettings()
        {
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-footer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var weChatPath = Path.Combine(folder, "Weixin.exe");
            var weComPath = Path.Combine(folder, "WXWork.exe");
            var qqPath = Path.Combine(folder, "QQ.exe");
            File.WriteAllText(weChatPath, string.Empty);
            File.WriteAllText(weComPath, string.Empty);
            File.WriteAllText(qqPath, string.Empty);
            var environment = new MultiClientFakeProcessEnvironment(weChatPath, 2, weComPath, 3, qqPath, 1);
            var window = new MainWindow(new InstanceManager(environment), new ReleaseUpdateChecker());
            try
            {
                SetPrivateField(window, "_weChat", new AppDefinition(AppKind.WeChat, "微信", weChatPath));
                SetPrivateField(window, "_weCom", new AppDefinition(AppKind.WeCom, "企业微信", weComPath));
                SetPrivateField(window, "_qq", new AppDefinition(AppKind.QQ, "QQ", qqPath));
                var samples = window.SampleClients(new AppDefinition(AppKind.QQ, "QQ", qqPath),
                    new AppDefinition(AppKind.WeChat, "微信", weChatPath), new AppDefinition(AppKind.WeCom, "企业微信", weComPath));
                window.PresentCounts(samples[0], samples[1], samples[2]);
                Assert(environment.Enumerations == 1 && environment.ParentMaps == 1, "Clients were sampled separately.");

                var qqCount = (TextBlock)window.FindName("FooterQQCount");
                var weChatCount = (TextBlock)window.FindName("FooterWeChatCount");
                var weComCount = (TextBlock)window.FindName("FooterWeComCount");
                var footerCountsPanel = (FrameworkElement)window.FindName("FooterCountsPanel");
                var weChatCountLine = (FrameworkElement)window.FindName("FooterWeChatCountLine");
                var weComCountLine = (FrameworkElement)window.FindName("FooterWeComCountLine");
                var qqCountLine = (FrameworkElement)window.FindName("FooterQQCountLine");
                Assert(qqCount.Text == "1" &&
                       AutomationProperties.GetName(qqCountLine) == "当前 QQ 窗口 1 个",
                    "QQ footer count is not live or accessible.");
                Assert(weChatCount.Text == "2" &&
                       AutomationProperties.GetName(weChatCountLine) == "当前微信窗口 2 个",
                    "WeChat footer count is not live or accessible.");
                Assert(weComCount.Text == "3" &&
                       AutomationProperties.GetName(weComCountLine) == "当前企业微信窗口 3 个",
                    "WeCom footer count is not live or accessible.");
                Assert(qqCount.FontWeight == FontWeights.Bold && weChatCount.FontWeight == FontWeights.Bold &&
                       weComCount.FontWeight == FontWeights.Bold &&
                       qqCount.Margin.Left >= 8 && weChatCount.Margin.Left >= 8 && weComCount.Margin.Left >= 8,
                    "Footer numbers must use bold colored emphasis with visible breathing room.");
                Assert(((SolidColorBrush)weChatCount.Foreground).Color == GetThemeColor("SuccessBrush") &&
                       ((SolidColorBrush)weComCount.Foreground).Color == GetThemeColor("InfoBrush"),
                    "Footer numbers must distinguish WeChat green from WeCom blue.");
                Assert(footerCountsPanel != null && footerCountsPanel.MinWidth >= 158,
                    "Footer count labels must reserve enough width in every view.");

                var settingsButton = (Button)window.FindName("SettingsButton");
                var brandLogo = (Image)window.FindName("BrandLogo");
                Assert(window.Title.StartsWith("微窗助手", StringComparison.Ordinal) &&
                        brandLogo != null && brandLogo.Source != null,
                    "The current product name and formal logo must be present on the main window.");
                Assert(Grid.GetColumn(settingsButton) == 3,
                    "Settings must remain the right-most footer action.");
                Assert(window.FindName("QQExitButton") is Button &&
                       window.FindName("WeChatExitButton") is Button &&
                       window.FindName("WeComExitButton") is Button,
                    "Each client card must expose its own compact exit-all action.");
                var mainXaml = File.ReadAllText(Path.Combine(FindProjectRoot(), "duokai", "MainWindow.xaml"));
                Assert(!mainXaml.Contains("Text=\"微信 · 企业微信\""),
                    "The redundant product subtitle must not remain in the header.");
                Assert(window.FindName("ReleaseButton") == null,
                    "The main footer must not expose a separate release action.");
                window.SetSettingsViewVisible(true);
                Assert(((FrameworkElement)window.FindName("SettingsWorkspace")).Visibility == Visibility.Visible &&
                       ((FrameworkElement)window.FindName("WorkspaceGrid")).Visibility == Visibility.Collapsed,
                    "Settings did not replace the main workspace.");
                Assert(window.FindName("AutoUpdateCheckBox") != null &&
                       window.FindName("AutoDownloadUpdatesCheckBox") != null &&
                       window.FindName("RunAtStartupCheckBox") != null &&
                       window.FindName("StartMinimizedCheckBox") != null &&
                       window.FindName("UpdateScheduleText") != null &&
                       window.FindName("CheckUpdateButton") != null &&
                       window.FindName("UpdateNowButton") != null &&
                       window.FindName("UpdateProgressBar") != null &&
                       window.FindName("SystemModeRadio") != null &&
                       window.FindName("ChristmasThemeRadio") != null &&
                       window.FindName("NewYearThemeRadio") != null &&
                       window.FindName("SpringFestivalThemeRadio") != null &&
                       window.FindName("LightThemeRadio") != null &&
                       window.FindName("DarkThemeRadio") != null &&
                        window.FindName("DiagnosticsButton") != null &&
                        window.FindName("OpenDataDirectoryButton") is Button &&
                        ((TextBlock)window.FindName("SettingsFileStatusText")).Text ==
                            "设置文件 · " + UserPreferences.GetSettingsFileStatus() &&
                        window.FindName("SettingsReleaseButton") != null &&
                        window.FindName("GeneralSettingsTabButton") != null &&
                        window.FindName("AboutSettingsTabButton") != null,
                    "Settings must expose startup, diagnostics, release/update actions and three-way theme preferences.");
                window.SetSettingsSection(true);
                Assert(((FrameworkElement)window.FindName("AboutSettingsPanel")).Visibility == Visibility.Visible &&
                       ((FrameworkElement)window.FindName("GeneralSettingsPanel")).Visibility == Visibility.Collapsed,
                    "Software introduction must be available inside Settings.");
                Assert(((TextBlock)window.FindName("AboutSmartFillText")).Text.Contains("只补回一个") &&
                       ((TextBlock)window.FindName("AboutClientLocationText")).Text.Contains("手动指定安装位置") &&
                       ((TextBlock)window.FindName("AboutRestoreText")).Text.Contains("1–10"),
                    "Removed main-screen guidance must remain available in Software Introduction.");
                Assert(((FrameworkElement)window.FindName("UpdateNowButton")).Visibility == Visibility.Collapsed,
                    "One-click update must stay hidden until trusted update metadata is available.");
                var target = (TextBox)window.FindName("TargetCountBox");
                Assert(target != null &&
                       window.FindName("WeChatTargetCountBox") == null &&
                       window.FindName("WeComTargetCountBox") == null &&
                       window.FindName("DecreaseButton") != null &&
                       window.FindName("IncreaseButton") != null,
                    "The two clients must share one target-count control.");
            }
            finally
            {
                window.Close();
                DeleteTestDirectoryWithRetries(folder);
            }
        }

        private static void TestDarkThemeComfortPalette()
        {
            SetAssemblyTheme(typeof(MainWindow), "Dark");
            var window = new MainWindow();
            try
            {
                var success = GetThemeColor("SuccessBrush");
                var accent = GetThemeColor("AccentBrush");
                var info = GetThemeColor("InfoBrush");
                var text = GetThemeColor("TextBrush");
                var surface = GetThemeColor("SurfaceRaisedBrush");
                var weChatSurface = GetThemeColor("WeChatIconSurfaceBrush");
                var weComSurface = GetThemeColor("WeComIconSurfaceBrush");

                Assert(success.G <= 160 && Math.Max(success.R, Math.Max(success.G, success.B)) <= 170,
                    "Dark-theme green is too bright or saturated.");
                Assert(accent.R <= 185 && accent.G <= 160 && info.B <= 180,
                    "Dark-theme accent/status colors are too bright.");
                Assert(accent.G > accent.R + 30 && accent.G > accent.B &&
                       info.B > info.G + 30 && info.B > info.R,
                    "The current theme must use a green primary accent and blue secondary accent.");
                Assert(GetLuminance(text) >= 0.70 && GetLuminance(surface) <= 0.04,
                    "Dark-theme text/surface contrast is outside the comfortable readable range.");
                Assert(GetLuminance(weChatSurface) <= 0.035 && GetLuminance(weComSurface) <= 0.035,
                    "Client icon surroundings must stay dark in the night theme.");

                var weChatIcon = (Border)window.FindName("WeChatIconSurface");
                var weComIcon = (Border)window.FindName("WeComIconSurface");
                Assert(((SolidColorBrush)weChatIcon.Background).Color == weChatSurface &&
                       ((SolidColorBrush)weComIcon.Background).Color == weComSurface,
                    "Client icon surfaces are not bound to the live theme resources.");
            }
            finally
            {
                window.Close();
                SetAssemblyTheme(typeof(MainWindow), "Light");
            }
        }

        internal static Color GetThemeColor(string resourceKey)
        {
            var brush = Application.Current.Resources[resourceKey] as SolidColorBrush;
            Assert(brush != null, "Missing theme brush: " + resourceKey);
            return brush.Color;
        }

        internal static double GetLuminance(Color color)
        {
            Func<byte, double> linear = value =>
            {
                var channel = value / 255d;
                return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
            };
            return (0.2126 * linear(color.R)) + (0.7152 * linear(color.G)) + (0.0722 * linear(color.B));
        }

        private static void SetPrivateField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(field != null, "Missing test field: " + name);
            field.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string name, params object[] arguments)
        {
            var method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(method != null, "Missing test method: " + name);
            method.Invoke(target, arguments);
        }

        private static void TestSplitList()
        {
            var settings = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var before = File.Exists(settings) ? File.ReadAllBytes(settings) : null;
            var window = new MainWindow();
            try
            {
                InvokePrivate(window, "SetBusy", false);
                var qq = (Button)window.FindName("QQButton");
                var wx = (Button)window.FindName("WeChatButton");
                var work = (Button)window.FindName("WeComButton");
                var exit = (Button)window.FindName("WeComExitButton");
                var target = (TextBox)window.FindName("TargetCountBox");
                target.Text = "3";
                window.CommitTargetCount();
                window.PresentCounts(new ClientReading(2), new ClientReading(3), new ClientReading(0));
                Assert(qq.IsEnabled && Equals(qq.Content, "补开 1 个") && !wx.IsEnabled &&
                       Equals(wx.Content, "已达目标") && work.IsEnabled && Equals(work.Content, "启动 3 个"),
                    "All three launch states must be derived from the same target.");
                Assert(exit.Visibility == Visibility.Hidden && !exit.IsEnabled, "An idle client retained an exit action.");
                target.Text = "1";
                window.CommitTargetCount();
                Assert(!wx.IsEnabled && Equals(wx.Content, "无需补开") &&
                       !((Button)window.FindName("DecreaseButton")).IsEnabled &&
                       ((TextBlock)window.FindName("FooterTotal")).Text == "5",
                    "Lowering the target must not reduce the displayed running count.");
                target.Text = "10";
                window.CommitTargetCount();
                Assert(Equals(work.Content, "启动 10 个") && Equals(qq.Content, "补开 8 个") &&
                       !((Button)window.FindName("IncreaseButton")).IsEnabled, "Target changes must update immediately.");
                window.PresentCounts(default, new ClientReading(-1), new ClientReading(0, 2));
                Assert(!qq.IsEnabled && !wx.IsEnabled && exit.IsEnabled && exit.Visibility == Visibility.Visible &&
                       ((TextBlock)window.FindName("WeComStatus")).Text.Contains("后台") &&
                       ((TextBlock)window.FindName("FooterTotal")).Text == "—",
                    "Missing clients, failed inspection and background-only clients must remain distinct.");
                SetPrivateField(window, "_activeKind", AppKind.WeCom);
                SetPrivateField(window, "_operation", "启动中…");
                InvokePrivate(window, "SetBusy", true);
                Assert(!work.IsEnabled && !exit.IsEnabled && Equals(work.Content, "启动中…"),
                    "The active row did not preserve its busy state.");
                InvokePrivate(window, "SetBusy", false);
                Assert(work.IsEnabled && Equals(work.Content, "启动 10 个"), "The action was not restored.");
            }
            finally
            {
                window.Close();
                if (before == null) File.Delete(settings); else File.WriteAllBytes(settings, before);
            }
        }

        private static void TestStatusFeedback()
        {
            var window = new MainWindow();
            try
            {
                var counter = (Button)window.FindName("CounterButton");
                var parts = (FrameworkElement)window.FindName("FooterCountsPanel");
                var total = (TextBlock)window.FindName("FooterTotal");
                window.PresentCounts(new ClientReading(2), new ClientReading(3), new ClientReading(0));
                Assert(total.Text == "5" && parts.Visibility == Visibility.Collapsed, "Total is not the default.");
                counter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(parts.Visibility == Visibility.Visible && AutomationProperties.GetName(counter).Contains("微信 3 个"),
                    "Breakdown unavailable to screen readers.");
                window.PresentCounts(new ClientReading(0), new ClientReading(3), new ClientReading(0));
                counter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(total.Text == "3" && parts.Visibility == Visibility.Collapsed, "Stale total on toggle.");
                var timer = (DispatcherTimer)typeof(MainWindow).GetField("_statusTimer",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                InvokePrivate(window, "SetStatus", "已完成", "SuccessBrush");
                Assert(timer.IsEnabled && timer.Interval.TotalSeconds == 4, "Success expiry missing.");
                InvokePrivate(window, "SetStatus", "未保存", "WarningBrush");
                Assert(!timer.IsEnabled && ((TextBlock)window.FindName("FooterStatus")).Text == "未保存",
                    "A stale success timeout would clear a new alert.");
            }
            finally { window.Close(); }
        }

        private static void TestNativeWindowChrome()
        {
            var windows = new Window[]
            {
                new MainWindow(),
                new InstallWindow(),
                (Window)Activator.CreateInstance(LoadCleanupWindowType())
            };
            try
            {
                foreach (var window in windows)
                {
                    Assert(window.WindowStyle != WindowStyle.None, window.GetType().Name + " must use a native title bar.");
                    Assert(window.ResizeMode == ResizeMode.CanResize,
                        window.GetType().Name + " must support move, minimize, maximize and resize.");
                    Assert(window.Icon != null,
                        window.GetType().Name + " must explicitly bind the product icon for its title bar and taskbar button.");
                    var themeButton = window.FindName("ThemeButton") as DependencyObject;
                    Assert(themeButton != null &&
                           string.Equals(AutomationProperties.GetName(themeButton), window is MainWindow
                               ? "打开主题页面" : "切换日间或夜间主题", StringComparison.Ordinal),
                        window.GetType().Name + " theme switch is missing.");
                    var logoName = window is MainWindow ? "BrandLogo" : "HeaderLogo";
                    var logo = window.FindName(logoName) as Image;
                    Assert(window.Title.IndexOf("微窗助手", StringComparison.Ordinal) >= 0 &&
                           logo != null && logo.Source != null,
                        window.GetType().Name + " must use the current brand name and logo.");
                }
            }
            finally
            {
                foreach (var window in windows) window.Close();
            }
        }

        private static void TestVersionIdentity()
        {
            var root = FindProjectRoot();
            var expectedFileVersion = CurrentVersion + ".0";
            var centralProperties = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
            Assert(centralProperties.Contains("<WechatDuokaiVersion>" + CurrentVersion + "</WechatDuokaiVersion>"),
                "Directory.Build.props is not the current version source.");

            foreach (var manifest in new[]
            {
                Path.Combine(root, "duokai", "app.manifest"),
                Path.Combine(root, "installer", "app.manifest"),
                Path.Combine(root, "cleanup", "app.manifest")
            })
            {
                Assert(File.ReadAllText(manifest).Contains("assemblyIdentity version=\"" + expectedFileVersion + "\""),
                    "Manifest version drifted from the current product version: " + manifest);
            }

            foreach (var binary in new[]
            {
                Path.Combine(root, "duokai", "bin", "Release", "net48", "wechat_duokai.exe"),
                Path.Combine(root, "duokai", "bin", "Release", "net48", "WechatDuokai.Core.dll"),
                Path.Combine(root, "installer", "bin", "Release", "net48",
                    "wechat_duokai-setup-v" + CurrentVersion + ".exe"),
                Path.Combine(root, "cleanup", "bin", "Release", "net48",
                    "wechat_duokai-cleanup-v" + CurrentVersion + ".exe")
            })
            {
                Assert(File.Exists(binary), "Version validation target is missing: " + binary);
                var actual = FileVersionInfo.GetVersionInfo(binary).FileVersion;
                Assert(string.Equals(actual, expectedFileVersion, StringComparison.Ordinal),
                    "Binary version drifted from the current product version: " + binary + " = " + actual);
            }
        }

        private static void TestProductIconIdentity()
        {
            var root = FindProjectRoot();
            var paths = new[]
            {
                Path.Combine(root, "duokai", "bin", "Release", "net48", "wechat_duokai.exe"),
                Path.Combine(root, "installer", "bin", "Release", "net48",
                    "wechat_duokai-setup-v" + CurrentVersion + ".exe"),
                Path.Combine(root, "cleanup", "bin", "Release", "net48",
                    "wechat_duokai-cleanup-v" + CurrentVersion + ".exe")
            };

            foreach (var path in paths)
            {
                Assert(File.Exists(path), "Icon validation target is missing: " + path);
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    Assert(icon != null, "No native Windows icon was embedded in " + path + ".");
                    using (var bitmap = icon.ToBitmap())
                    {
                        var greenPixels = 0;
                        var bluePixels = 0;
                        for (var y = 0; y < bitmap.Height; y++)
                        {
                            for (var x = 0; x < bitmap.Width; x++)
                            {
                                var pixel = bitmap.GetPixel(x, y);
                                if (pixel.A < 32) continue;
                                if (pixel.G >= pixel.R + 18 && pixel.G >= pixel.B + 10) greenPixels++;
                                if (pixel.B >= pixel.R + 18 && pixel.B >= pixel.G + 18) bluePixels++;
                            }
                        }

                        Assert(greenPixels >= 8 && bluePixels >= 8,
                            "The embedded icon does not contain both WeChat-adjacent green and WeCom-adjacent blue: " + path);
                    }
                }
            }
        }

        private static void TestShortcutTaskbarIdentity()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-shortcut-identity-" + Guid.NewGuid().ToString("N"));
            var appPath = Path.Combine(FindProjectRoot(), "duokai", "bin", "Release", "net48",
                "wechat_duokai.exe");
            var shortcutPath = Path.Combine(root, "微窗助手.lnk");
            var cleanupPath = Path.Combine(FindProjectRoot(), "cleanup", "bin", "Release", "net48",
                "wechat_duokai-cleanup-v" + CurrentVersion + ".exe");
            var cleanupShortcutPath = Path.Combine(root, "完全卸载.lnk");
            const string appUserModelId = "PascalePaF.WechatDuokai";
            const string cleanupAppUserModelId = "PascalePaF.WechatDuokai.Cleanup";
            try
            {
                Shortcut.Create(shortcutPath, appPath, string.Empty, Path.GetDirectoryName(appPath),
                    appPath, "微窗助手", appUserModelId);
                Assert(File.Exists(shortcutPath), "The installer did not create the shortcut.");
                Assert(string.Equals(Shortcut.ReadAppUserModelId(shortcutPath), appUserModelId,
                        StringComparison.Ordinal),
                    "The shortcut AppUserModelID does not match the running application identity.");
                Shortcut.Create(cleanupShortcutPath, cleanupPath, "/uninstall", Path.GetDirectoryName(cleanupPath),
                    cleanupPath, "完全卸载", cleanupAppUserModelId);
                Assert(string.Equals(Shortcut.ReadAppUserModelId(cleanupShortcutPath), cleanupAppUserModelId,
                        StringComparison.Ordinal),
                    "The cleanup shortcut AppUserModelID does not match the cleanup process identity.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestResponsiveLayoutMatrix()
        {
            var window = new MainWindow();
            try
            {
                Assert(Math.Abs(window.MinWidth - 901d) < 0.01 && Math.Abs(window.MinHeight - 513d) < 0.01,
                    "The reference 901x513 interface must be the exact minimum window size.");
                Assert(double.IsPositiveInfinity(window.MaxWidth) && double.IsPositiveInfinity(window.MaxHeight),
                    "Main window must not impose a fixed maximum size.");
                var panel = (FrameworkElement)window.FindName("CountPanel");
                var applicationsPanel = (FrameworkElement)window.FindName("ApplicationsPanel");
                var applicationsLayout = (Grid)window.FindName("ApplicationsLayout");
                var countLayout = (Grid)window.FindName("CountLayout");
                var countHeader = (FrameworkElement)window.FindName("CountSectionHeader");
                var countScope = (TextBlock)window.FindName("CountScopeText");
                var countSaveHint = (TextBlock)window.FindName("CountSaveHint");
                var viewport = (FrameworkElement)window.FindName("ScaleViewport");
                var scaledRoot = (FrameworkElement)window.FindName("ScaledRoot");
                var workspace = (FrameworkElement)window.FindName("WorkspaceGrid");
                var qqCard = (FrameworkElement)window.FindName("QQClientCard");
                var weChatCard = (FrameworkElement)window.FindName("WeChatClientCard");
                var weComCard = (FrameworkElement)window.FindName("WeComClientCard");
                var transform = (ScaleTransform)window.FindName("InterfaceScaleTransform");
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -10000;
                window.Top = -10000;
                window.ShowInTaskbar = false;
                window.Show();
                foreach (var size in new[]
                {
                    new System.Windows.Size(901, 513), new System.Windows.Size(1280, 720),
                    new System.Windows.Size(1920, 1080)
                })
                {
                    window.Width = size.Width;
                    window.Height = size.Height;
                    window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                    window.UpdateLayout();
                    Assert(panel.ActualWidth > 0 && panel.ActualHeight > 0,
                        "Count panel disappeared at " + size.Width + "x" + size.Height + ".");
                    var applicationsOrigin = applicationsPanel.TranslatePoint(new Point(0, 0), workspace);
                    var countOrigin = panel.TranslatePoint(new Point(0, 0), workspace);
                    Assert(Math.Abs(applicationsOrigin.Y - countOrigin.Y) < 0.1 &&
                           Math.Abs(applicationsPanel.ActualHeight - panel.ActualHeight) < 0.1,
                        "The two main cards are not aligned at " + size.Width + "x" + size.Height + ".");
                    var countHeaderOrigin = countHeader.TranslatePoint(new Point(0, 0), workspace);
                    Assert(countHeaderOrigin.Y >= 0 &&
                           countHeaderOrigin.Y < panel.ActualHeight,
                        "A main card title was placed outside its panel.");
                    Assert(qqCard.ActualHeight >= 64d && weChatCard.ActualHeight >= 64d &&
                           weComCard.ActualHeight >= 64d,
                        "An application card was clipped at " + size.Width + "x" + size.Height + ".");
                    Assert(Math.Abs(transform.ScaleX - transform.ScaleY) < 0.001 && transform.ScaleX >= 1d,
                        "The interface must use one non-shrinking uniform scale.");
                    Assert(Math.Abs(scaledRoot.ActualWidth * transform.ScaleX - viewport.ActualWidth) < 2d &&
                           Math.Abs(scaledRoot.ActualHeight * transform.ScaleY - viewport.ActualHeight) < 2d,
                        "The scaled interface did not fill the available window.");
                }

                Assert(Grid.GetRow(panel) == 0 && Grid.GetColumn(panel) == 2 && Grid.GetColumnSpan(panel) == 1,
                    "The count panel must stay on the right at every supported size.");
                Assert(applicationsLayout.RowDefinitions.Count == 5 &&
                       Grid.GetRow(qqCard) == 0 && Grid.GetRow(weChatCard) == 2 && Grid.GetRow(weComCard) == 4,
                    "The split list must keep QQ, WeChat and WeCom in order with dividers.");
                Assert(countLayout.RowDefinitions.Count == 5 && countLayout.VerticalAlignment == VerticalAlignment.Center &&
                       countLayout.RowDefinitions[2].Height.Value >= 76 &&
                       ((TextBox)window.FindName("TargetCountBox")).FontSize >= 50,
                    "The target stepper must be centered with space for two digits.");
                Assert(countScope.Text == "三个应用共用" && (countSaveHint.Text.Contains("已自动保存") || countSaveHint.Text == "默认 2 个") &&
                       countSaveHint.FontSize >= 13, "The shared target and saved state must be legible.");
                Assert(window.FindName("HeaderVersionText") == null && window.FindName("ApplicationSectionHeader") == null,
                    "The split view must omit redundant title elements.");
                foreach (var id in new[] { "QQ", "WeChat", "WeCom" })
                {
                    Assert(window.FindName(id + "Path") == null && window.FindName(id + "SelectButton") is Button,
                        "Client paths must be accessible only through the location action.");
                    var action = (Button)window.FindName(id + "Button");
                    var anchor = (Button)window.FindName("QQButton");
                    Assert(Math.Abs(action.TranslatePoint(new Point(), workspace).X -
                                    anchor.TranslatePoint(new Point(), workspace).X) < 0.5,
                        "All launch actions must stay in the same column.");
                }
                Assert(ReferenceEquals(VisualTreeHelper.GetParent(workspace), scaledRoot),
                    "The workspace must be placed directly in the scaled root without an outer ScrollViewer.");
                var ultraWideScale = MainWindow.CalculateInterfaceScale(3440d, 1392d);
                Assert(ultraWideScale > 2.7d && ultraWideScale < 2.72d,
                    "The 3440x1392 layout must proportionally enlarge all controls.");
            }
            finally
            {
                window.Close();
            }
        }

        private static void TestProcessEnvironmentAbstraction()
        {
            var path = Path.Combine(Path.GetTempPath(), "Weixin.exe");
            var environment = new FakeProcessEnvironment(path);
            var manager = new InstanceManager(environment);
            var app = new AppDefinition(AppKind.WeChat, "微信", path);
            Assert(manager.GetApplicationProcessIds(app).Count == 3, "Exact-path processes were not selected.");
            Assert(manager.GetInstanceCount(app) == 2, "Parent/child process roots were not grouped correctly.");
        }

        private static void TestQQDirectLaunch()
        {
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-qq-launch-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var qqPath = Path.Combine(folder, "QQ.exe");
                File.WriteAllText(qqPath, string.Empty);
                var environment = new MultiClientFakeProcessEnvironment(
                    Path.Combine(folder, "Weixin.exe"), 0,
                    Path.Combine(folder, "WXWork.exe"), 0, qqPath, 1);
                var manager = new InstanceManager(environment);
                var app = new AppDefinition(AppKind.QQ, "QQ", qqPath);
                Assert(manager.GetInstanceCount(app) == 1, "The first QQ root was not counted.");
                var result = manager.EnsureTargetCountAsync(app, 3, null, CancellationToken.None)
                    .GetAwaiter().GetResult();
                Assert(result.Success && result.BeforeCount == 1 && result.AfterCount == 3 &&
                       result.StartedCount == 2 && result.ReleasedLockCount == 0,
                    "QQ must reach the shared target without touching client locks or registry state.");
                Assert(environment.StartedPaths.Count == 2 &&
                       environment.StartedPaths.All(path => string.Equals(path, qqPath, StringComparison.OrdinalIgnoreCase)),
                    "Only the selected official QQ executable may be launched.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(folder);
            }
        }

        private static void TestSharedDialogTheme()
        {
            foreach (var anchor in new[] { typeof(MainWindow), typeof(InstallWindow), LoadCleanupWindowType() })
            {
                foreach (var theme in new[] { "Light", "Dark", "Halloween", "HalloweenLight", "ChristmasLight", "Christmas", "NewYearLight", "NewYear",
                    "SpringFestivalLight", "SpringFestival" })
                {
                    BootstrapWpf(anchor, theme);
                    Assert(Application.Current.FindResource(typeof(ToolTip)) is Style &&
                           Application.Current.FindResource("PremiumProgressBarStyle") is Style,
                        "Secondary controls must share the active theme's tooltip and progress styles.");
                    foreach (var window in new Window[]
                    {
                        CreateThemedDialog("检查", "确认后继续。", false, false, anchor: anchor),
                        CreateThemedDialog("确认", "安装前关闭应用？", true, true, anchor: anchor),
                        CreateThemedPicker("File", "选择程序", FindProjectRoot(), new[] { "QQ.exe" }, anchor),
                        CreateThemedPicker("Folder", "选择文件夹", FindProjectRoot(), null, anchor)
                    })
                    {
                        try
                        {
                            Assert(window.Background is SolidColorBrush &&
                                   ((SolidColorBrush)window.Background).Color == GetThemeColor("WindowBackgroundBrush"),
                                "A secondary window does not use the active window palette.");
                            Assert(window.WindowStyle == WindowStyle.SingleBorderWindow && window.Content is Grid,
                                "A secondary window lost its movable title bar or themed layout.");
                            window.WindowStartupLocation = WindowStartupLocation.Manual;
                            window.Left = -10000; window.Top = -10000; window.ShowInTaskbar = false;
                            window.Show();
                            window.UpdateLayout();
                            ThemeRegressionTests.CheckRenderedButtonLabels(window);
                            ThemeRegressionTests.CheckButtonBounds(window);
                        }
                        finally
                        {
                            window.Close();
                        }
                    }
                }
            }
            BootstrapWpf(typeof(MainWindow), "Light");
        }

        private static void TestSafeExitAll()
        {
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-exit-all-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "Weixin.exe");
            File.WriteAllText(path, string.Empty);
            try
            {
                var environment = new FakeProcessEnvironment(path);
                var manager = new InstanceManager(environment);
                var app = new AppDefinition(AppKind.WeChat, "微信", path);
                var statuses = new List<string>();
                var result = manager.ExitAllInstancesAsync(app, statuses.Add, CancellationToken.None)
                    .GetAwaiter().GetResult();

                Assert(result.Success && result.BeforeCount == 2 && result.AfterCount == 0,
                    "Exit-all did not close every detected root instance.");
                Assert(environment.ClosedProcessIds.SetEquals(new[] { 10, 11, 20 }),
                    "Exit-all must exclude processes from other Windows sessions.");
                Assert(string.Equals(environment.ClosedExecutablePath, path, StringComparison.OrdinalIgnoreCase),
                    "Exit-all did not preserve the exact verified executable path.");
                Assert(result.GracefulProcessCount == 3 && result.ForcedProcessCount == 0,
                    "The deterministic graceful-close summary is incorrect.");
                Assert(statuses.Count == 1 && statuses[0].Contains("正在退出微信"),
                    "Exit-all did not report its in-progress state.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(folder);
            }
        }

        private static void TestWindowsProcessExitBoundary()
        {
            var executablePath = Process.GetCurrentProcess().MainModule.FileName;
            var child = Process.Start(new ProcessStartInfo
            {
                FileName = executablePath,
                Arguments = "--idle",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            try
            {
                Assert(child != null, "The exact-path exit helper did not start.");
                var environment = new WindowsProcessEnvironment();
                var result = environment.CloseProcesses(new[] { child.Id }, executablePath,
                    TimeSpan.Zero, CancellationToken.None);
                Assert(result.EligibleProcessCount == 1 && result.ForcedExitCount == 1 &&
                       result.RemainingProcessCount == 0,
                    "The Windows exit layer did not close the exact-path helper deterministically.");
                Assert(child.WaitForExit(3000), "The exact-path exit helper is still running.");
            }
            finally
            {
                if (child != null && !child.HasExited) child.Kill();
                child?.Dispose();
            }
        }

        private static void TestWeComExtendedLaunchPolicy()
        {
            var registryPath = @"SOFTWARE\WechatDuokai\Tests\" + Guid.NewGuid().ToString("N");
            var gateName = @"Local\WechatDuokai.Tests." + Guid.NewGuid().ToString("N");
            var recoveryDirectory = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-registry-policy-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
                {
                    key.SetValue("multi_instances", "keep-original-kind", RegistryValueKind.String);
                }

                var policy = new WindowsWeComLaunchPolicy(registryPath, gateName, recoveryDirectory);
                using (policy.BeginLaunchSession(3))
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(key != null && !key.GetValueNames().Contains("multi_instances"),
                        "The two-instance registry hint must be absent only during an extended launch.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert((string)key.GetValue("multi_instances") == "keep-original-kind" &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.String,
                        "The original WeCom registry value and kind were not restored.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key.DeleteValue("multi_instances", false);
                }

                using (policy.BeginLaunchSession(2))
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 2 &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.DWord,
                        "The official two-instance registry hint was not applied temporarily.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(key != null && !key.GetValueNames().Contains("multi_instances"),
                        "A registry value that did not exist before launch must not remain afterwards.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key.SetValue("multi_instances", "owner-before-two", RegistryValueKind.String);
                }
                var twoWindowScope = policy.BeginLaunchSession(2);
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 2,
                        "The two-instance temporary state was not applied.");
                    key.SetValue("multi_instances", 7, RegistryValueKind.DWord);
                }
                twoWindowScope.Dispose();
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 7 &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.DWord,
                        "Restore overwrote a newer third-party value during two-instance mode.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key.SetValue("multi_instances", "owner-before-extended", RegistryValueKind.String);
                }
                var extendedScope = policy.BeginLaunchSession(3);
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    Assert(!key.GetValueNames().Contains("multi_instances"),
                        "Extended mode must temporarily remove the registry hint.");
                    key.SetValue("multi_instances", "external-owner", RegistryValueKind.String);
                }
                extendedScope.Dispose();
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert((string)key.GetValue("multi_instances") == "external-owner",
                        "Restore overwrote a newer third-party value during extended mode.");
                }

                var environment = new LaunchingFakeProcessEnvironment(Process.GetCurrentProcess().MainModule.FileName, 1);
                var trackingPolicy = new TrackingWeComLaunchPolicy();
                var manager = new InstanceManager(environment, trackingPolicy);
                var application = new AppDefinition(AppKind.WeCom, "企业微信", environment.ExecutablePath);
                var result = manager.EnsureTargetCountAsync(application, 3, null, CancellationToken.None)
                    .GetAwaiter().GetResult();
                Assert(result.Success && result.BeforeCount == 1 && result.AfterCount == 3 && result.StartedCount == 2,
                    "The deterministic WeCom launch loop did not reach three root instances.");
                Assert(trackingPolicy.RequestedTarget == 3 && trackingPolicy.DisposeCount == 1,
                    "The temporary WeCom launch session was not entered and disposed exactly once.");
                Assert(environment.Delays.Any(delay => delay == TimeSpan.FromMilliseconds(100)) &&
                       environment.Delays.Any(delay => delay == TimeSpan.FromMilliseconds(800)),
                    "The verified WeCom unlock and settle timings are missing.");
                Assert(!File.Exists(policy.JournalPath),
                    "A normally disposed registry session left a stale journal.");
                Assert(File.Exists(policy.AuditLogPath),
                    "Registry recovery audit evidence was not written locally.");
            }
            finally
            {
                try
                {
                    Registry.CurrentUser.DeleteSubKeyTree(registryPath, false);
                }
                catch (Exception)
                {
                }
                DeleteTestDirectoryWithRetries(recoveryDirectory);
            }
        }

        private static void TestWeComCrashRecovery()
        {
            var registryPath = @"SOFTWARE\WechatDuokai\CrashTests\" + Guid.NewGuid().ToString("N");
            var gateName = @"Local\WechatDuokai.CrashTests." + Guid.NewGuid().ToString("N");
            var dataDirectory = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-crash-recovery-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
                {
                    key.SetValue("multi_instances", "before-power-loss", RegistryValueKind.String);
                }

                RunAbandonedRegistrySession(registryPath, gateName, dataDirectory, 2);
                var policy = new WindowsWeComLaunchPolicy(registryPath, gateName, dataDirectory);
                Assert(File.Exists(policy.JournalPath),
                    "Abrupt process exit did not leave a durable recovery journal.");
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 2,
                        "Crash fixture did not leave the expected temporary registry state.");
                }

                var restored = policy.RecoverPendingSession();
                Assert(restored.Outcome == WeComRegistryRecoveryOutcome.Restored,
                    "Startup recovery did not restore the interrupted registry transaction.");
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert((string)key.GetValue("multi_instances") == "before-power-loss" &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.String,
                        "Crash recovery did not preserve the original registry value and kind.");
                }
                Assert(!File.Exists(policy.JournalPath),
                    "Successful crash recovery did not clear its transaction journal.");

                using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
                {
                    key.SetValue("multi_instances", "before-external-change", RegistryValueKind.String);
                }
                RunAbandonedRegistrySession(registryPath, gateName, dataDirectory, 2);
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key.SetValue("multi_instances", 9, RegistryValueKind.DWord);
                }
                var conflict = policy.RecoverPendingSession();
                Assert(conflict.Outcome == WeComRegistryRecoveryOutcome.ExternalStatePreserved,
                    "Recovery did not report a newer external registry value.");
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 9 &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.DWord,
                        "Crash recovery overwrote a third-party registry change.");
                }
                Assert(!File.Exists(policy.JournalPath),
                    "Resolved external conflict left a stale recovery journal.");

                using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
                {
                    key.SetValue("multi_instances", new[] { "one", "二" }, RegistryValueKind.MultiString);
                }
                RunAbandonedRegistrySession(registryPath, gateName, dataDirectory, 3);
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(!key.GetValueNames().Contains("multi_instances"),
                        "Extended crash fixture did not remove the temporary registry hint.");
                }
                var restoredMultiString = policy.RecoverPendingSession();
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    var value = (string[])key.GetValue("multi_instances");
                    Assert(restoredMultiString.Outcome == WeComRegistryRecoveryOutcome.Restored &&
                           value.SequenceEqual(new[] { "one", "二" }) &&
                           key.GetValueKind("multi_instances") == RegistryValueKind.MultiString,
                        "Crash recovery did not round-trip a multi-string registry value.");
                }

                using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
                {
                    key.SetValue("multi_instances", 11, RegistryValueKind.DWord);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(policy.JournalPath));
                File.WriteAllText(policy.JournalPath, "Format=untrusted\r\nRegistryPath=invalid");
                var invalid = policy.RecoverPendingSession();
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(invalid.Outcome == WeComRegistryRecoveryOutcome.InvalidJournal &&
                           Convert.ToInt32(key.GetValue("multi_instances")) == 11,
                        "An invalid recovery journal was allowed to modify the registry.");
                }
                Assert(Directory.EnumerateFiles(Path.GetDirectoryName(policy.JournalPath),
                           Path.GetFileName(policy.JournalPath) + ".invalid-*").Any(),
                    "Invalid recovery journal was not quarantined locally.");
                using (policy.BeginLaunchSession(2)) { }
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    Assert(Convert.ToInt32(key.GetValue("multi_instances")) == 11 &&
                           !File.Exists(policy.JournalPath),
                        "A quarantined recovery journal did not block a new temporary registry session.");
                }

                var audit = File.ReadAllText(policy.AuditLogPath, Encoding.UTF8);
                Assert(audit.Contains("REGISTRY_RESTORED") &&
                       audit.Contains("EXTERNAL_STATE_PRESERVED") &&
                       audit.Contains("RECOVERY_INVALID") &&
                       !audit.Contains("before-power-loss"),
                    "Recovery audit is incomplete or leaked the original registry value.");
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(registryPath, false); }
                catch (Exception) { }
                DeleteTestDirectoryWithRetries(dataDirectory);
            }
        }

        private static void RunAbandonedRegistrySession(string registryPath, string gateName,
            string dataDirectory, int targetCount)
        {
            using (var process = Process.Start(new ProcessStartInfo
            {
                FileName = Process.GetCurrentProcess().MainModule.FileName,
                Arguments = "--abandon-wecom-registry " + QuoteArgument(registryPath) + " " +
                            QuoteArgument(gateName) + " " + QuoteArgument(dataDirectory) + " " + targetCount,
                UseShellExecute = false,
                CreateNoWindow = true
            }))
            {
                Assert(process != null && process.WaitForExit(10000) && process.ExitCode == 0,
                    "Crash recovery helper did not complete.");
            }
        }

        private static string QuoteArgument(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", string.Empty) + "\"";
        }

        private static void TestClientExecutableValidation()
        {
            var qqProductCheck = typeof(ClientExecutableValidator).GetMethod("IsQQProduct",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert(qqProductCheck != null &&
                   (bool)qqProductCheck.Invoke(null, new object[] { "QQ" }) &&
                   !(bool)qqProductCheck.Invoke(null, new object[] { "QQMusic" }) &&
                   !(bool)qqProductCheck.Invoke(null, new object[] { "QQ Browser" }),
                "A different Tencent product could impersonate QQ after being renamed.");
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-client-validation-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var renamed = Path.Combine(folder, "Weixin.exe");
                File.Copy(Process.GetCurrentProcess().MainModule.FileName, renamed);
                var validation = ClientExecutableValidator.Validate(renamed, AppKind.WeChat);
                Assert(!validation.IsValid, "A renamed unsigned test executable was accepted as WeChat.");
                var fakeQQ = Path.Combine(folder, "QQ.exe");
                File.Copy(Process.GetCurrentProcess().MainModule.FileName, fakeQQ);
                Assert(!ClientExecutableValidator.Validate(fakeQQ, AppKind.QQ).IsValid,
                    "A renamed test executable was accepted as Tencent-signed QQ.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(folder);
            }
        }

        private static void TestSettingsFileStatus()
        {
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-settings-status-" + Guid.NewGuid().ToString("N"));
            var settings = Path.Combine(folder, "settings.ini");
            try
            {
                Assert(UserPreferences.GetSettingsFileStatus(folder) == "数据目录不可用" && !Directory.Exists(folder),
                    "Status initialized a directory instead of reporting it unavailable.");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, UserPreferences.DataMarkerName), UserPreferences.DataMarkerValue);
                Assert(UserPreferences.GetSettingsFileStatus(folder) == "尚未创建 / 可写" &&
                       Directory.GetFiles(folder).Length == 1,
                    "Status created settings or left a write probe for a fresh copy.");

                const string saved = "TargetInstanceCount=7";
                File.WriteAllText(settings, saved);
                var savedAt = File.GetLastWriteTimeUtc(settings);
                Assert(UserPreferences.GetSettingsFileStatus(folder) == "可读 / 可写" &&
                       File.GetLastWriteTimeUtc(settings) == savedAt && File.ReadAllText(settings) == saved,
                    "Status modified settings or failed to recognize an ordinary writable file.");
                File.SetAttributes(settings, FileAttributes.ReadOnly);
                try
                {
                    Assert(UserPreferences.GetSettingsFileStatus(folder) == "可读 / 不可写",
                        "Read-only settings were reported writable.");
                }
                finally { File.SetAttributes(settings, FileAttributes.Normal); }
                using (new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Assert(UserPreferences.GetSettingsFileStatus(folder) == "可读 / 不可写",
                        "A shared reader blocked replacement but status reported writable.");
                using (new FileStream(settings, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Assert(UserPreferences.GetSettingsFileStatus(folder) == "不可读 / 不可写",
                        "An exclusively locked file was reported accessible.");
                File.WriteAllText(settings, new string('x', 65537));
                Assert(UserPreferences.GetSettingsFileStatus(folder) == "文件过大 / 不可写" &&
                       Directory.GetFiles(folder).Length == 2,
                    "Status overlooked the settings size limit or left a write probe.");
            }
            finally { DeleteTestDirectoryWithRetries(folder); }
        }

        private static void TestLocalDiagnostics()
        {
            var folder = Path.Combine(Path.GetTempPath(), "wechat-duokai-diagnostics-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(folder);
                var report = new DiagnosticReportService().CreateReport(folder, null, null, new InstanceManager());
                var expectedRoot = Path.Combine(Path.GetFullPath(folder), ApplicationStorage.DataFolderName,
                    DiagnosticReportService.FolderName) + Path.DirectorySeparatorChar;
                Assert(Path.GetFullPath(report).StartsWith(expectedRoot, StringComparison.OrdinalIgnoreCase),
                    "Diagnostic report escaped the application directory.");
                var text = File.ReadAllText(report);
                Assert(text.Contains("不会自动上传") && text.Contains("QQ") && !text.Contains("UserName="),
                    "Diagnostic privacy statement is missing or a user name field was added.");
                Assert(!text.Contains(folder) && text.Contains("[安装目录]") && text.Contains("已隐藏本机完整路径"),
                    "Shared diagnostics exposed the full local application path.");
                var second = new DiagnosticReportService().CreateReport(folder, null, null, new InstanceManager());
                Assert(report != second && File.Exists(report) && File.Exists(second),
                    "Repeated diagnostics overwrote an existing report.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(folder);
            }
        }

        private static void TestApplicationStorageLayout()
        {
            ApplicationStorage.EnsureReady();
            var applicationRoot = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var dataRoot = Path.GetFullPath(ApplicationStorage.DataDirectory)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            Assert(dataRoot.StartsWith(applicationRoot, StringComparison.OrdinalIgnoreCase),
                "Application data escaped the executable directory.");
            Assert(UserPreferences.DataDirectory == ApplicationStorage.DataDirectory &&
                   UserPreferences.HasValidMarker(),
                "Preferences are not using the marked in-directory data folder.");

            var policy = new WindowsWeComLaunchPolicy();
            Assert(Path.GetFullPath(policy.JournalPath).StartsWith(dataRoot, StringComparison.OrdinalIgnoreCase) &&
                   Path.GetFullPath(policy.AuditLogPath).StartsWith(dataRoot, StringComparison.OrdinalIgnoreCase),
                "Registry recovery evidence escaped the in-directory data folder.");

            var themeManager = typeof(MainWindow).Assembly.GetType(
                "WechatDuokai.Presentation.ThemeManager", true);
            var themeDataProperty = themeManager.GetProperty("DataDirectory",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert(themeDataProperty != null &&
                   string.Equals(Path.GetFullPath((string)themeDataProperty.GetValue(null)),
                       Path.GetFullPath(ApplicationStorage.DataDirectory), StringComparison.OrdinalIgnoreCase),
                "Theme preference is not stored with the application data.");

            var installSample = Path.Combine(Path.GetTempPath(), "sample-wechat-duokai-install");
            Assert(string.Equals(InstallerEngine.GetInstalledDataDirectory(installSample),
                    Path.Combine(installSample, "data"), StringComparison.OrdinalIgnoreCase),
                "Installer data path is not below the selected installation directory.");
        }

        private static void TestLegacyStorageMigration()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-storage-migration-" + Guid.NewGuid().ToString("N"));
            var legacy = Path.Combine(root, "legacy");
            var destination = Path.Combine(root, "application", "data");
            try
            {
                Directory.CreateDirectory(legacy);
                File.WriteAllText(Path.Combine(legacy, ApplicationStorage.DataMarkerName),
                    ApplicationStorage.DataMarkerValue, Encoding.UTF8);
                File.WriteAllText(Path.Combine(legacy, "settings.ini"),
                    "TargetInstanceCount=6", Encoding.UTF8);
                File.WriteAllText(Path.Combine(legacy, "theme.ini"), "Dark", Encoding.UTF8);

                ApplicationStorage.MigrateLegacyFiles(legacy, destination);
                Assert(File.Exists(Path.Combine(destination, "settings.ini")) &&
                       File.Exists(Path.Combine(destination, "theme.ini")) &&
                       ApplicationStorage.HasValidMarker(destination),
                    "Known legacy preferences were not migrated to the new data directory.");
                Assert(!Directory.Exists(legacy),
                    "Empty marked legacy directory was not removed after successful migration.");
                Assert(UserPreferences.LoadTargetCount(destination, AppKind.WeChat) == 6 &&
                       UserPreferences.LoadTargetCount(destination, AppKind.WeCom) == 6,
                    "Legacy single target was not preserved as the shared initial value.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestReleaseMetadataParsing()
        {
            var setupHash = new string('a', 64);
            var sumsHash = new string('b', 64);
            var newer = ReleaseUpdateChecker.ParseResponse(
                BuildReleaseJson(NextVersion, setupHash, sumsHash, null), CurrentVersion);
            Assert(newer.CheckSucceeded && newer.IsUpdateAvailable && newer.LatestVersion == NextVersion &&
                   newer.CanInstallUpdate && newer.SetupAsset.Sha256 == setupHash &&
                   newer.ChecksumAsset.Sha256 == sumsHash && newer.HasGitHubAssetDigests,
                "Newer release and its update assets were not recognized.");

            var redirect = ReleaseUpdateChecker.ParseLatestReleaseLocation(
                "https://github.com/PascalePaF/wechat-wecom-duokai/releases/tag/v" + NextVersion,
                CurrentVersion);
            Assert(redirect.CheckSucceeded && redirect.IsUpdateAvailable &&
                   redirect.LatestVersion == NextVersion,
                "The quota-free GitHub latest-release redirect was not recognized.");
            var untrustedRedirect = ReleaseUpdateChecker.ParseLatestReleaseLocation(
                "https://example.com/PascalePaF/wechat-wecom-duokai/releases/tag/v" + NextVersion,
                CurrentVersion);
            Assert(!untrustedRedirect.CheckSucceeded,
                "A latest-release redirect outside github.com was trusted.");

            var malicious = ReleaseUpdateChecker.ParseResponse(
                BuildReleaseJson(NextVersion, setupHash, sumsHash,
                    "https://example.com/PascalePaF/wechat-wecom-duokai/releases/download/v" + NextVersion + "/" +
                    "wechat_duokai-setup-v" + NextVersion + ".exe"), CurrentVersion);
            Assert(malicious.CheckSucceeded && malicious.IsUpdateAvailable && !malicious.CanInstallUpdate &&
                   !string.IsNullOrWhiteSpace(malicious.OneClickUpdateError),
                "A non-GitHub update asset was accepted for execution.");

            var nestedPath = ReleaseUpdateChecker.ParseResponse(
                BuildReleaseJson(NextVersion, setupHash, sumsHash,
                    "https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v" + NextVersion + "/extra/" +
                    "wechat_duokai-setup-v" + NextVersion + ".exe"), CurrentVersion);
            Assert(!nestedPath.CanInstallUpdate,
                "A non-canonical GitHub Release asset path was accepted for execution.");

            var duplicateAsset = ReleaseUpdateChecker.ParseResponse(
                BuildReleaseJson(NextVersion, setupHash, sumsHash, null, true), CurrentVersion);
            Assert(!duplicateAsset.CanInstallUpdate &&
                   duplicateAsset.OneClickUpdateError.IndexOf("重名", StringComparison.Ordinal) >= 0,
                "Ambiguous duplicate GitHub Release assets were accepted.");

            var same = ReleaseUpdateChecker.ParseResponse(
                BuildReleaseJson(CurrentVersion, setupHash, sumsHash, null), CurrentVersion);
            Assert(same.CheckSucceeded && !same.IsUpdateAvailable,
                "Current version must not be presented as an update.");
            var parsedHash = ApplicationUpdateService.ParseChecksum(
                setupHash + "  installer/wechat_duokai-setup-v" + CurrentVersion + ".exe\r\n" +
                sumsHash + "  portable/other.zip", "wechat_duokai-setup-v" + CurrentVersion + ".exe");
            Assert(parsedHash == setupHash, "The setup checksum was not selected exactly.");
            var duplicateRejected = false;
            try
            {
                ApplicationUpdateService.ParseChecksum(
                    setupHash + "  installer/wechat_duokai-setup-v" + CurrentVersion + ".exe\n" +
                    sumsHash + "  wechat_duokai-setup-v" + CurrentVersion + ".exe",
                    "wechat_duokai-setup-v" + CurrentVersion + ".exe");
            }
            catch (InvalidDataException)
            {
                duplicateRejected = true;
            }
            Assert(duplicateRejected, "Ambiguous duplicate setup hashes were accepted.");
            Assert(ReleaseUpdateChecker.ReleasesUrl.StartsWith("https://github.com/", StringComparison.Ordinal),
                "Release action must remain an HTTPS GitHub page.");
            Assert(ReleaseUpdateChecker.IsTrustedAssetDeliveryUri(
                       new Uri("https://release-assets.githubusercontent.com/example")) &&
                   !ReleaseUpdateChecker.IsTrustedAssetDeliveryUri(
                       new Uri("https://example.com/release-assets/file")),
                 "The final update download domain boundary is incorrect.");
        }

        private static void TestStaticUpdateManifest()
        {
            var setupHash = new string('c', 64);
            var sumsHash = new string('d', 64);
            var manifestJson = BuildUpdateManifestJson(NextVersion, setupHash, sumsHash, null);
            var parsed = ReleaseUpdateChecker.ParseUpdateManifest(
                Encoding.UTF8.GetBytes(manifestJson), "v" + NextVersion, CurrentVersion);
            Assert(parsed.CheckSucceeded && parsed.IsUpdateAvailable && parsed.CanInstallUpdate &&
                   parsed.HasReleaseManifestHashes && !parsed.HasGitHubAssetDigests &&
                   parsed.SetupAsset.Sha256 == setupHash &&
                   parsed.ChecksumAsset.Sha256 == sumsHash,
                "A valid static update manifest was not accepted.");

            var location = ReleaseUpdateChecker.ParseManifestLocation(
                "https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v" +
                NextVersion + "/update-manifest.json", CurrentVersion);
            Assert(location.CheckSucceeded && location.IsUpdateAvailable &&
                   location.LatestVersion == NextVersion,
                "The canonical latest-manifest redirect was not recognized.");
            var maliciousLocation = ReleaseUpdateChecker.ParseManifestLocation(
                "https://example.com/PascalePaF/wechat-wecom-duokai/releases/download/v" +
                NextVersion + "/update-manifest.json", CurrentVersion);
            Assert(!maliciousLocation.CheckSucceeded,
                "A static manifest redirect outside github.com was accepted.");

            var maliciousJson = BuildUpdateManifestJson(NextVersion, setupHash, sumsHash,
                "https://example.com/wechat_duokai-setup-v" + NextVersion + ".exe");
            var malicious = ReleaseUpdateChecker.ParseUpdateManifest(
                Encoding.UTF8.GetBytes(maliciousJson), "v" + NextVersion, CurrentVersion);
            Assert(malicious.CheckSucceeded && malicious.IsUpdateAvailable &&
                   !malicious.CanInstallUpdate &&
                   !string.IsNullOrWhiteSpace(malicious.OneClickUpdateError),
                "A non-canonical URL inside the static manifest was accepted.");

            var requests = new List<string>();
            var checker = new ReleaseUpdateChecker(allowAutoRedirect =>
                new StaticManifestReleaseHandler(allowAutoRedirect, requests,
                    manifestJson));
            var result = checker.CheckAsync(CurrentVersion, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert(result.CheckSucceeded && result.IsUpdateAvailable && result.CanInstallUpdate &&
                   result.HasReleaseManifestHashes && !result.HasGitHubAssetDigests,
                "An exhausted optional API prevented static-manifest one-click updates.");
            Assert(requests.Any(value => string.Equals(value,
                       ReleaseUpdateChecker.LatestUpdateManifest,
                       StringComparison.OrdinalIgnoreCase)) &&
                   requests.Any(value => value.IndexOf("api.github.com",
                       StringComparison.OrdinalIgnoreCase) >= 0) &&
                   !requests.Any(value => string.Equals(value,
                       ReleaseUpdateChecker.LatestReleasePage,
                       StringComparison.OrdinalIgnoreCase)),
                "The update checker did not prefer the static manifest path.");
        }

        private static void TestUpdateCheckSchedule()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-update-schedule-" + Guid.NewGuid().ToString("N"));
            var now = new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);
            try
            {
                Directory.CreateDirectory(root);
                Assert(UpdateCheckSchedule.ShouldCheckAutomatically(root, now),
                    "A first-run automatic check was suppressed.");

                UpdateCheckSchedule.RecordSuccess(root, now, CurrentVersion);
                Assert(!UpdateCheckSchedule.ShouldCheckAutomatically(root,
                           now.AddHours(23).AddMinutes(59)) &&
                       UpdateCheckSchedule.ShouldCheckAutomatically(root, now.AddHours(24)),
                    "The successful-check cache did not enforce the 24-hour interval.");
                var successState = UpdateCheckSchedule.Load(root);
                Assert(successState.ConsecutiveFailures == 0 &&
                       successState.LastSuccessUtc == now &&
                       successState.LatestVersion == CurrentVersion,
                    "Successful update-check state was not persisted.");
                var scheduleSummary = UpdateCheckSchedule.GetDisplaySummary(root, now);
                Assert(scheduleSummary.Contains("上次成功") &&
                       scheduleSummary.Contains("下次检查"),
                    "The settings summary does not expose the local update schedule.");

                var firstFailure = now.AddHours(24);
                UpdateCheckSchedule.RecordFailure(root, firstFailure, null);
                var firstState = UpdateCheckSchedule.Load(root);
                Assert(firstState.ConsecutiveFailures == 1 &&
                       firstState.NextAutomaticCheckUtc == firstFailure.AddHours(1),
                    "The first failed check did not back off for one hour.");

                var secondFailure = firstFailure.AddHours(1);
                UpdateCheckSchedule.RecordFailure(root, secondFailure, null);
                var secondState = UpdateCheckSchedule.Load(root);
                Assert(secondState.ConsecutiveFailures == 2 &&
                       secondState.NextAutomaticCheckUtc == secondFailure.AddHours(6),
                    "The second failed check did not back off for six hours.");

                var thirdFailure = secondFailure.AddHours(6);
                UpdateCheckSchedule.RecordFailure(root, thirdFailure,
                    thirdFailure.AddDays(7));
                var thirdState = UpdateCheckSchedule.Load(root);
                Assert(thirdState.ConsecutiveFailures == 3 &&
                       thirdState.NextAutomaticCheckUtc == thirdFailure.AddHours(24),
                    "The retry delay was not capped at 24 hours.");

                var delay = UpdateCheckSchedule.CalculateStartupDelay(
                    @"C:\Program Files\WechatDuokai");
                Assert(delay >= TimeSpan.FromSeconds(30) &&
                       delay <= TimeSpan.FromMinutes(5) &&
                       delay == UpdateCheckSchedule.CalculateStartupDelay(
                           @"C:\Program Files\WechatDuokai"),
                    "The per-installation startup stagger is not stable or bounded.");

                using (var response = new HttpResponseMessage((HttpStatusCode)429))
                {
                    response.Headers.RetryAfter =
                        new System.Net.Http.Headers.RetryConditionHeaderValue(
                            TimeSpan.FromMinutes(45));
                    Assert(ReleaseUpdateChecker.ParseRetryAfter(response, now) ==
                           now.AddMinutes(45),
                        "Retry-After was not honored.");
                }

                File.WriteAllText(Path.Combine(root, UpdateCheckSchedule.StateFileName),
                    "NextAutomaticCheckUtc=" + now.AddDays(30).ToString("O"), Encoding.UTF8);
                Assert(UpdateCheckSchedule.ShouldCheckAutomatically(root, now),
                    "A damaged far-future cache suppressed checks indefinitely.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestAutomaticUpdateCoordinator()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-long-running-update-" + Guid.NewGuid().ToString("N"));
            var now = new DateTimeOffset(2026, 9, 23, 0, 0, 0, TimeSpan.Zero);
            var enabled = true;
            var checks = 0;
            try
            {
                Directory.CreateDirectory(root);
                var coordinator = new AutomaticUpdateCoordinator(
                    () => enabled,
                    () => UpdateCheckSchedule.ShouldCheckAutomatically(root, now),
                    () =>
                    {
                        checks++;
                        UpdateCheckSchedule.RecordSuccess(root, now, CurrentVersion);
                        return Task.CompletedTask;
                    });

                Assert(!coordinator.CheckIfDueAsync().GetAwaiter().GetResult() && checks == 0,
                    "An update check ran before the startup stagger elapsed.");
                coordinator.CompleteStartupDelay();
                Assert(coordinator.CheckIfDueAsync().GetAwaiter().GetResult() && checks == 1,
                    "The first due update check did not run.");
                now = now.AddHours(23);
                Assert(!coordinator.CheckIfDueAsync().GetAwaiter().GetResult(),
                    "A long-running process ignored the 24-hour interval.");
                now = now.AddHours(1);
                enabled = false;
                Assert(!coordinator.CheckIfDueAsync().GetAwaiter().GetResult() && checks == 1,
                    "Disabling automatic updates did not cancel a due check.");
                enabled = true;
                Assert(coordinator.CheckIfDueAsync().GetAwaiter().GetResult() && checks == 2,
                    "Re-enabling automatic updates did not start an overdue check.");
                now = now.AddHours(24);
                Assert(coordinator.CheckIfDueAsync().GetAwaiter().GetResult() && checks == 3,
                    "A continuously running process did not check on the following day.");

                var completion = new TaskCompletionSource<bool>();
                var overlapping = new AutomaticUpdateCoordinator(() => true, () => true,
                    async () => await completion.Task);
                overlapping.CompleteStartupDelay();
                var pending = overlapping.CheckIfDueAsync();
                Assert(!overlapping.CheckIfDueAsync().GetAwaiter().GetResult(),
                    "Overlapping automatic checks were not rejected.");
                completion.SetResult(true);
                pending.GetAwaiter().GetResult();
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestVerifiedUpdateCache()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-update-cache-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var setupName = "wechat_duokai-setup-v" + NextVersion + ".exe";
                var setupPath = Path.Combine(root, setupName);
                var checksumPath = Path.Combine(root, "SHA256SUMS-v" + NextVersion + ".txt");
                var setupBytes = Encoding.UTF8.GetBytes("verified update payload");
                var setupHash = ComputeTestSha256(setupBytes);
                var checksumBytes = Encoding.UTF8.GetBytes(setupHash + "  " + setupName + "\r\n");
                var checksumHash = ComputeTestSha256(checksumBytes);
                File.WriteAllBytes(setupPath, setupBytes);
                File.WriteAllBytes(checksumPath, checksumBytes);

                var release = new ReleaseUpdateResult
                {
                    CheckSucceeded = true,
                    IsUpdateAvailable = true,
                    LatestVersion = NextVersion,
                    HasReleaseManifestHashes = true,
                    SetupAsset = new ReleaseAssetInfo
                    {
                        Name = setupName,
                        Size = setupBytes.Length,
                        Sha256 = setupHash,
                        DownloadUrl = "https://github.com/example/setup"
                    },
                    ChecksumAsset = new ReleaseAssetInfo
                    {
                        Name = "SHA256SUMS.txt",
                        Size = checksumBytes.Length,
                        Sha256 = checksumHash,
                        DownloadUrl = "https://github.com/example/sums"
                    }
                };

                PreparedUpdatePackage cached;
                Assert(ApplicationUpdateService.TryUseCachedPackage(release,
                           ApplicationInstallMode.Portable, checksumPath, setupPath,
                           null, out cached) && cached != null &&
                       cached.Sha256 == setupHash && cached.Size == setupBytes.Length,
                    "An intact locally verified update package was not reused.");

                var tampered = (byte[])setupBytes.Clone();
                tampered[0] ^= 0x5a;
                File.WriteAllBytes(setupPath, tampered);
                PreparedUpdatePackage rejected;
                Assert(!ApplicationUpdateService.TryUseCachedPackage(release,
                           ApplicationInstallMode.Portable, checksumPath, setupPath,
                           null, out rejected) && rejected == null &&
                       !File.Exists(setupPath) && !File.Exists(checksumPath),
                    "A tampered cached update was reused or left eligible for execution.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static string ComputeTestSha256(byte[] bytes)
        {
            using (var sha256 = SHA256.Create())
            {
                return string.Concat(sha256.ComputeHash(bytes)
                    .Select(value => value.ToString("x2")));
            }
        }

        private static void TestNetworkProxyPolicy()
        {
            var proxy = NetworkProxyPolicy.TryCreateEnvironmentProxy(
                "http://example-user:example-pass@127.0.0.1:7897");
            Assert(proxy != null && proxy.GetProxy(new Uri("https://github.com/")).Host ==
                   "127.0.0.1" && proxy.GetProxy(new Uri("https://github.com/")).Port == 7897,
                "A valid HTTPS_PROXY-style URL was not accepted.");
            var credentials = proxy.Credentials.GetCredential(
                new Uri("http://127.0.0.1:7897/"), "Basic");
            Assert(credentials != null && credentials.UserName == "example-user" &&
                   credentials.Password == "example-pass",
                "Proxy credentials were not decoded for the proxy endpoint.");
            Assert(NetworkProxyPolicy.TryCreateEnvironmentProxy(
                       "file:///C:/proxy") == null &&
                   NetworkProxyPolicy.TryCreateEnvironmentProxy(
                       "http://127.0.0.1:7897/untrusted-path") == null &&
                   NetworkProxyPolicy.TryCreateEnvironmentProxy(
                       "http://127.0.0.1:7897/?token=secret") == null,
                "An invalid or path-bearing proxy URL was accepted.");
        }

        internal static void DeleteTestDirectoryWithRetries(string path)
        {
            for (var attempt = 0; attempt < 50; attempt++)
            {
                if (!Directory.Exists(path)) return;
                try
                {
                    Directory.Delete(path, true);
                    return;
                }
                catch (IOException) when (attempt < 49)
                {
                    // Real-time security scanners can briefly hold their own temporary file
                    // after a durable-state test. Wait for the handle instead of making an
                    // otherwise successful regression test nondeterministic.
                    Thread.Sleep(100);
                }
                catch (UnauthorizedAccessException) when (attempt < 49)
                {
                    Thread.Sleep(100);
                }
            }
        }

        private static void TestRateLimitedUpdateFallback()
        {
            var requests = new List<string>();
            var checker = new ReleaseUpdateChecker(allowAutoRedirect =>
                new RateLimitedReleaseHandler(allowAutoRedirect, requests));
            var result = checker.CheckAsync(CurrentVersion, CancellationToken.None)
                .GetAwaiter().GetResult();

            Assert(result.CheckSucceeded && result.IsUpdateAvailable &&
                   result.LatestVersion == NextVersion,
                "A GitHub API 403 prevented the quota-free release check.");
            Assert(result.CanInstallUpdate && !result.HasGitHubAssetDigests &&
                   result.SetupAsset.Size == 481792 && result.ChecksumAsset.Size == 580,
                "The canonical Release fallback did not preserve one-click update metadata.");
            Assert(requests.Any(value => value.IndexOf("api.github.com", StringComparison.OrdinalIgnoreCase) >= 0),
                "The regression test did not exercise the exhausted API path.");
            Assert(requests.Any(value => value.EndsWith("/releases/latest", StringComparison.OrdinalIgnoreCase)),
                "The quota-free latest Release endpoint was not used.");
        }

        private static string BuildReleaseJson(string version, string setupHash,
            string sumsHash, string setupUrlOverride, bool duplicateSetup = false)
        {
            var setupName = "wechat_duokai-setup-v" + version + ".exe";
            var setupUrl = setupUrlOverride ??
                           "https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v" +
                           version + "/" + setupName;
            var setupAsset = "{\"name\":\"" + setupName + "\",\"state\":\"uploaded\"," +
                             "\"browser_download_url\":\"" + setupUrl + "\",\"size\":481792," +
                             "\"digest\":\"sha256:" + setupHash + "\"}";
            return "{\"tag_name\":\"v" + version + "\",\"html_url\":" +
                   "\"https://github.com/PascalePaF/wechat-wecom-duokai/releases/tag/v" + version + "\"," +
                   "\"draft\":false,\"prerelease\":false,\"assets\":[" +
                   setupAsset + "," + (duplicateSetup ? setupAsset + "," : string.Empty) +
                   "{\"name\":\"SHA256SUMS.txt\",\"state\":\"uploaded\"," +
                   "\"browser_download_url\":" +
                   "\"https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v" +
                    version + "/SHA256SUMS.txt\",\"size\":580," +
                    "\"digest\":\"sha256:" + sumsHash + "\"}]}";
        }

        private static string BuildUpdateManifestJson(string version, string setupHash,
            string sumsHash, string setupUrlOverride)
        {
            var tag = "v" + version;
            var setupName = "wechat_duokai-setup-v" + version + ".exe";
            var assetBase =
                "https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/" +
                tag + "/";
            var setupUrl = setupUrlOverride ?? assetBase + setupName;
            return "{\"schemaVersion\":1,\"product\":\"wechat-duokai\"," +
                   "\"version\":\"" + version + "\",\"tag\":\"" + tag + "\"," +
                   "\"releasePage\":\"https://github.com/PascalePaF/wechat-wecom-duokai/releases/tag/" +
                   tag + "\",\"minimumUpdaterVersion\":\"1.1.1\"," +
                   "\"setup\":{\"name\":\"" + setupName + "\",\"downloadUrl\":\"" +
                   setupUrl + "\",\"size\":481792,\"sha256\":\"" + setupHash + "\"}," +
                   "\"checksums\":{\"name\":\"SHA256SUMS.txt\",\"downloadUrl\":\"" +
                   assetBase + "SHA256SUMS.txt\",\"size\":580,\"sha256\":\"" +
                   sumsHash + "\"}}";
        }

        private static void TestUpdateModeDetection()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-update-mode-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "wechat_duokai.exe"), "placeholder");
                Assert(ApplicationUpdateService.DetectMode(root) == ApplicationInstallMode.Unknown,
                    "An unmarked directory was accepted for automatic replacement.");

                File.WriteAllText(Path.Combine(root, ApplicationUpdateService.InstallMarkerName),
                    ApplicationUpdateService.InstallMarkerValue, Encoding.UTF8);
                Assert(ApplicationUpdateService.DetectMode(root) == ApplicationInstallMode.Installed,
                    "A marked installation was not recognized.");

                File.Delete(Path.Combine(root, ApplicationUpdateService.InstallMarkerName));
                File.WriteAllText(Path.Combine(root, ApplicationUpdateService.PortableMarkerName),
                    ApplicationUpdateService.PortableMarkerValue, Encoding.UTF8);
                Assert(ApplicationUpdateService.DetectMode(root) == ApplicationInstallMode.Portable,
                    "A marked portable directory was not recognized.");

                File.WriteAllText(Path.Combine(root, ApplicationUpdateService.InstallMarkerName),
                    ApplicationUpdateService.InstallMarkerValue, Encoding.UTF8);
                Assert(ApplicationUpdateService.DetectMode(root) == ApplicationInstallMode.Unknown,
                    "An ambiguous directory with two identities was accepted.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestUpdateTransaction()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-update-transaction-" + Guid.NewGuid().ToString("N"));
            var portableRoot = root + "-portable";
            var data = Path.Combine(root, "data");
            var originalFiles = new[]
            {
                "wechat_duokai.exe",
                "wechat_duokai.exe.config",
                "WechatDuokai.Core.dll",
                "LICENSE.txt",
                "wechat_duokai-uninstall.exe"
            };
            try
            {
                Directory.CreateDirectory(data);
                File.WriteAllText(Path.Combine(data, ApplicationStorage.DataMarkerName),
                    ApplicationStorage.DataMarkerValue, Encoding.UTF8);
                File.WriteAllText(Path.Combine(data, "settings.ini"), "sentinel-settings", Encoding.UTF8);
                foreach (var name in originalFiles)
                {
                    File.WriteAllText(Path.Combine(root, name), "old-" + name, Encoding.UTF8);
                }

                var interrupted = false;
                try
                {
                    InstallerEngine.ApplyPayloadTransactionForTests(root, false, 2);
                }
                catch (IOException)
                {
                    interrupted = true;
                }
                Assert(interrupted, "The simulated interrupted update did not fail.");
                foreach (var name in originalFiles)
                {
                    Assert(File.ReadAllText(Path.Combine(root, name), Encoding.UTF8) == "old-" + name,
                        "Rollback did not restore " + name + ".");
                }
                Assert(File.ReadAllText(Path.Combine(data, "settings.ini"), Encoding.UTF8) ==
                       "sentinel-settings", "Rollback changed persistent user data.");

                InstallerEngine.ApplyPayloadTransactionForTests(root, false, 0);
                Assert(FileVersionInfo.GetVersionInfo(Path.Combine(root, "wechat_duokai.exe"))
                            .FileVersion.StartsWith(CurrentVersion, StringComparison.Ordinal),
                    "Successful transaction did not install the current application payload.");
                Assert(File.Exists(Path.Combine(root, "README.md")) &&
                       File.Exists(Path.Combine(root, "完整安全审计与卡巴斯基告警调查报告.txt")) &&
                       File.Exists(Path.Combine(root, "全项目自查报告.md")),
                    "Installed-mode update did not keep the release and audit documents with the application.");
                Assert(File.ReadAllText(Path.Combine(data, "settings.ini"), Encoding.UTF8) ==
                       "sentinel-settings", "Successful update changed persistent user data.");

                var portableData = Path.Combine(portableRoot, "data");
                Directory.CreateDirectory(portableData);
                File.WriteAllText(Path.Combine(portableData, ApplicationStorage.DataMarkerName),
                    ApplicationStorage.DataMarkerValue, Encoding.UTF8);
                File.WriteAllText(Path.Combine(portableData, "settings.ini"),
                    "portable-sentinel-settings", Encoding.UTF8);
                File.WriteAllText(Path.Combine(portableRoot, "wechat_duokai.exe"),
                    "old-portable-application", Encoding.UTF8);
                File.WriteAllText(Path.Combine(portableRoot, "README.md"),
                    "old-portable-readme", Encoding.UTF8);

                InstallerEngine.ApplyPayloadTransactionForTests(portableRoot, true, 0);
                Assert(FileVersionInfo.GetVersionInfo(Path.Combine(portableRoot, "wechat_duokai.exe"))
                            .FileVersion.StartsWith(CurrentVersion, StringComparison.Ordinal),
                    "Portable transaction did not install the current application payload.");
                Assert(File.Exists(Path.Combine(portableRoot, "wechat_duokai-cleanup-v" + CurrentVersion + ".exe")) &&
                       File.Exists(Path.Combine(portableRoot, "README.md")) &&
                       File.Exists(Path.Combine(portableRoot, "版本说明.md")) &&
                       File.Exists(Path.Combine(portableRoot, "一键更新安全验证报告.md")) &&
                       File.Exists(Path.Combine(portableRoot, "全项目自查报告.md")),
                    "Portable transaction did not install its cleanup tool and release documents.");
                Assert(File.ReadAllText(Path.Combine(portableData, "settings.ini"), Encoding.UTF8) ==
                       "portable-sentinel-settings", "Portable update changed persistent user data.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
                DeleteTestDirectoryWithRetries(portableRoot);
            }
        }

        private static void TestManualInstallTransaction()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "wechat-duokai-manual-install-" + Guid.NewGuid().ToString("N"));
            try
            {
                var interruptedFreshInstall = false;
                try
                {
                    InstallerEngine.ApplyInstallPayloadTransactionForTests(root, 1);
                }
                catch (IOException)
                {
                    interruptedFreshInstall = true;
                }
                Assert(interruptedFreshInstall &&
                       !File.Exists(Path.Combine(root, InstallerEngine.InstallMarkerName)) &&
                       (!Directory.Exists(root) || InstallerEngine.ValidateInstallTarget(root, out _)),
                    "A failed fresh install left a falsely marked or non-retryable directory.");

                Assert(InstallerEngine.PendingInstallMarkerName ==
                           ApplicationStorage.PendingInstallMarkerName &&
                       InstallerEngine.PendingInstallMarkerValue ==
                           ApplicationStorage.PendingInstallMarkerValue,
                    "The installer and application disagree on the interrupted-install marker.");
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, InstallerEngine.PendingInstallMarkerName),
                    InstallerEngine.PendingInstallMarkerValue, Encoding.UTF8);
                File.WriteAllText(Path.Combine(root, "wechat_duokai.exe"),
                    "partially-installed", Encoding.UTF8);
                Assert(ApplicationStorage.IsInstallationPending(root) &&
                       InstallerEngine.ValidateInstallTarget(root, out _),
                    "An interrupted fresh install cannot be safely retried.");
                InstallerEngine.ApplyInstallPayloadTransactionForTests(root, 0);
                Assert(InstallerEngine.ValidateInstallDirectory(root) &&
                       !ApplicationStorage.IsInstallationPending(root),
                    "The successful manual install did not become a valid installation.");
                var executable = Path.Combine(root, "wechat_duokai.exe");
                var core = Path.Combine(root, "WechatDuokai.Core.dll");
                File.WriteAllText(executable, "old-application", Encoding.UTF8);
                File.WriteAllText(core, "old-core", Encoding.UTF8);
                var settings = Path.Combine(root, "data", "settings.ini");
                File.WriteAllText(settings, "existing-settings", Encoding.UTF8);
                foreach (var failAfter in new[] { 1, 2, 5 })
                {
                    var interruptedUpgrade = false;
                    try
                    {
                        InstallerEngine.ApplyInstallPayloadTransactionForTests(root, failAfter);
                    }
                    catch (IOException)
                    {
                        interruptedUpgrade = true;
                    }
                    Assert(interruptedUpgrade &&
                           File.ReadAllText(executable, Encoding.UTF8) == "old-application" &&
                           File.ReadAllText(core, Encoding.UTF8) == "old-core" &&
                           File.ReadAllText(settings, Encoding.UTF8) == "existing-settings" &&
                           InstallerEngine.ValidateInstallDirectory(root),
                        "Manual upgrade did not restore the old payload and settings after step " +
                        failAfter + ".");
                }
            }
            finally
            {
                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void TestExplicitLaunchPolicy()
        {
            Assert(InstallFlowPolicy.RequiresExplicitLaunchConfirmation, "Explicit confirmation policy must be enabled.");
            Assert(!InstallFlowPolicy.CanLaunch(false, false), "Launch must be blocked before installation.");
            Assert(!InstallFlowPolicy.CanLaunch(true, false), "Launch must be blocked until confirmation.");
            Assert(InstallFlowPolicy.CanLaunch(true, true), "Launch should be allowed after confirmation.");
        }

        private static void TestEmbeddedPayloads()
        {
            var root = FindProjectRoot();
            AssertEmbeddedEquals("Payload.wechat_duokai.exe",
                Path.Combine(root, "duokai", "bin", "Release", "net48", "wechat_duokai.exe"));
            AssertEmbeddedEquals("Payload.WechatDuokai.Core.dll",
                Path.Combine(root, "duokai", "bin", "Release", "net48", "WechatDuokai.Core.dll"));
            AssertEmbeddedEquals("Payload.wechat_duokai-cleanup.exe",
                Path.Combine(root, "cleanup", "bin", "Release", "net48",
                    "wechat_duokai-cleanup-v" + CurrentVersion + ".exe"));
        }

        private static void TestSeparateInstallerIdentities()
        {
            var root = FindProjectRoot();
            var setup = Path.Combine(root, "installer", "bin", "Release", "net48",
                "wechat_duokai-setup-v" + CurrentVersion + ".exe");
            var cleanup = Path.Combine(root, "cleanup", "bin", "Release", "net48",
                "wechat_duokai-cleanup-v" + CurrentVersion + ".exe");
            Assert(File.Exists(setup) && File.Exists(cleanup), "Setup or cleanup output is missing.");
            Assert(!File.ReadAllBytes(setup).SequenceEqual(File.ReadAllBytes(cleanup)),
                "Setup and cleanup must not be byte-identical copies.");
            Assert(FileVersionInfo.GetVersionInfo(setup).ProductName.IndexOf("安装", StringComparison.Ordinal) >= 0,
                "Setup product identity is incorrect.");
            Assert(FileVersionInfo.GetVersionInfo(cleanup).ProductName.IndexOf("清理", StringComparison.Ordinal) >= 0,
                "Cleanup product identity is incorrect.");
            Assert(FileVersionInfo.GetVersionInfo(setup).ProductName.StartsWith("微窗助手", StringComparison.Ordinal) &&
                   FileVersionInfo.GetVersionInfo(cleanup).ProductName.StartsWith("微窗助手", StringComparison.Ordinal),
                "Release binaries must expose the new product name.");
            Assert(Path.GetFileName(InstallerEngine.DesktopShortcut) == "微窗助手.lnk" &&
                   new DirectoryInfo(InstallerEngine.StartMenuDirectory).Name == "微窗助手" &&
                   Path.GetFileName(InstallerEngine.PreviousDesktopShortcut) == "开开助手.lnk" &&
                   Path.GetFileName(InstallerEngine.LegacyDesktopShortcut) == "微信企业微信多开助手.lnk",
                "Shortcut identity or legacy migration target is incorrect.");
        }

        internal static Type LoadCleanupWindowType()
        {
            var path = Path.Combine(FindProjectRoot(), "cleanup", "bin", "Release", "net48",
                "wechat_duokai-cleanup-v" + CurrentVersion + ".exe");
            var assembly = Assembly.LoadFrom(path);
            return assembly.GetType("WechatDuokai.Installer.UninstallWindow", true);
        }

        private static void AssertEmbeddedEquals(string resourceName, string builtPath)
        {
            using (var embedded = typeof(InstallerEngine).Assembly.GetManifestResourceStream(resourceName))
            using (var built = File.OpenRead(builtPath))
            using (var sha = SHA256.Create())
            {
                Assert(embedded != null, "Installer resource is missing: " + resourceName);
                var embeddedHash = Convert.ToBase64String(sha.ComputeHash(embedded));
                var builtHash = Convert.ToBase64String(sha.ComputeHash(built));
                Assert(embeddedHash == builtHash, resourceName + " differs from the Release output.");
            }
        }

        private static void TestCustomInstallPathValidation()
        {
            Assert(!InstallerEngine.ValidateInstallTarget(Path.GetPathRoot(Environment.SystemDirectory), out _),
                "A drive root must never be accepted.");
            var testRoot = Path.Combine(Path.GetTempPath(), "wechat-duokai-install-target-" + Guid.NewGuid().ToString("N"));
            var target = Path.Combine(testRoot, "custom-app");
            try
            {
                Directory.CreateDirectory(target);
                Assert(InstallerEngine.ValidateInstallTarget(target, out var error), "Empty custom folder rejected: " + error);
                File.WriteAllText(Path.Combine(target, "unrelated.txt"), "belongs to the user");
                Assert(!InstallerEngine.ValidateInstallTarget(target, out _), "Unmarked non-empty folder must be rejected.");
                File.WriteAllText(Path.Combine(target, InstallerEngine.InstallMarkerName), InstallerEngine.InstallMarkerValue);
                File.WriteAllText(Path.Combine(target, "wechat_duokai.exe"), string.Empty);
                Assert(InstallerEngine.ValidateInstallTarget(target, out _), "Marked installation should be updateable.");
                Assert(InstallerEngine.ValidateInstallDirectory(target), "Marked install directory should validate.");
            }
            finally
            {
                DeleteTestDirectoryWithRetries(testRoot);
            }
        }

        private static void TestRunningInstallDetection()
        {
            var root = Path.Combine(Path.GetTempPath(), "wechat-duokai-running-install-" + Guid.NewGuid().ToString("N"));
            Process child = null;
            try
            {
                Directory.CreateDirectory(root);
                foreach (var file in Directory.EnumerateFiles(AppDomain.CurrentDomain.BaseDirectory))
                {
                    var extension = Path.GetExtension(file);
                    if (string.Equals(extension, ".dll", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(extension, ".config", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(file, Path.Combine(root, Path.GetFileName(file)), true);
                    }
                }

                var target = InstallerEngine.GetInstalledExecutable(root);
                File.Copy(Process.GetCurrentProcess().MainModule.FileName, target, true);
                var sourceConfig = Process.GetCurrentProcess().MainModule.FileName + ".config";
                if (File.Exists(sourceConfig)) File.Copy(sourceConfig, target + ".config", true);
                File.WriteAllText(Path.Combine(root, InstallerEngine.InstallMarkerName),
                    InstallerEngine.InstallMarkerValue);
                child = Process.Start(new ProcessStartInfo
                {
                    FileName = target,
                    Arguments = "--idle",
                    WorkingDirectory = root,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                Assert(child != null, "Idle helper process did not start.");

                IReadOnlyList<RunningApplicationInfo> running = null;
                for (var attempt = 0; attempt < 40; attempt++)
                {
                    running = InstallerEngine.FindRunningApplications(root);
                    if (running.Count > 0) break;
                    Thread.Sleep(50);
                }
                Assert(running != null && running.Count == 1 && running[0].ProcessId == child.Id,
                    "Installer did not identify the exact target process.");

                var unrelatedRoot = Path.Combine(Path.GetTempPath(), "wechat-duokai-unrelated-" + Guid.NewGuid().ToString("N"));
                Assert(InstallerEngine.FindRunningApplications(unrelatedRoot).Count == 0,
                    "Installer must not target a helper running from another directory.");

                var remaining = InstallerEngine.CloseRunningApplications(root, running, true);
                Assert(remaining.Count == 0, "Confirmed force-close did not release the exact target.");
                child.WaitForExit(3000);
            }
            finally
            {
                if (child != null)
                {
                    if (!child.HasExited)
                    {
                        child.Kill();
                        child.WaitForExit(10000);
                    }

                    child.Dispose();
                }

                DeleteTestDirectoryWithRetries(root);
            }
        }

        private static void PrepareStandardUserProfile()
        {
            // Secondary logon can inherit the runner's environment even with LoadUserProfile enabled.
            // Resolve the disposable account's actual profile by SID before using any shell folders.
            string profile;
            using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
            {
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                if (!Environment.UserName.StartsWith("WcTest_", StringComparison.OrdinalIgnoreCase) ||
                    principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                    throw new InvalidOperationException("A disposable non-administrator test account is required.");
                using (var key = Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + identity.User.Value))
                    profile = key?.GetValue("ProfileImagePath") as string;
            }
            if (string.IsNullOrWhiteSpace(profile) || !Directory.Exists(profile) ||
                !new DirectoryInfo(profile).Name.StartsWith(Environment.UserName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("No matching disposable Windows profile registered.");
            Directory.CreateDirectory(Path.Combine(profile, "Desktop"));
            var local = Directory.CreateDirectory(Path.Combine(profile, "AppData", "Local")).FullName;
            var roaming = Directory.CreateDirectory(Path.Combine(profile, "AppData", "Roaming")).FullName;
            var temp = Directory.CreateDirectory(Path.Combine(local, "Temp")).FullName;
            var inherited = Environment.GetEnvironmentVariable("USERPROFILE");
            Console.WriteLine("Inherited USERPROFILE matches logon: " +
                string.Equals(inherited, profile, StringComparison.OrdinalIgnoreCase));
            Environment.SetEnvironmentVariable("USERPROFILE", profile);
            Environment.SetEnvironmentVariable("APPDATA", roaming);
            Environment.SetEnvironmentVariable("LOCALAPPDATA", local);
            Environment.SetEnvironmentVariable("TEMP", temp);
            Environment.SetEnvironmentVariable("TMP", temp);
            foreach (var target in new[] { InstallerEngine.DefaultInstallDirectory, InstallerEngine.StartMenuDirectory,
                InstallerEngine.DesktopShortcut, Path.GetTempPath() })
                if (!Path.GetFullPath(target).StartsWith(profile.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Shell directory is outside the standard profile: " + Path.GetFileName(target));
        }

        private static int TestInstall()
        {
            if (Directory.Exists(InstallerEngine.InstallDirectory))
                throw new InvalidOperationException("Install test requires an unused default installation directory.");
            var result = InstallerEngine.Install(false);
            Assert(File.Exists(result.ExecutablePath), "Installed application is missing.");
            Assert(File.Exists(Path.Combine(result.InstallDirectory, "WechatDuokai.Core.dll")), "Installed core DLL is missing.");
            Assert(File.Exists(result.UninstallerPath), "Installed uninstaller is missing.");
            Assert(File.Exists(Path.Combine(result.InstallDirectory, "README.md")) &&
                   File.Exists(Path.Combine(result.InstallDirectory, "全项目自查报告.md")),
                "Installed release documentation is missing.");
            var dataDirectory = InstallerEngine.GetInstalledDataDirectory(result.InstallDirectory);
            Assert(Directory.Exists(dataDirectory) &&
                   File.Exists(Path.Combine(dataDirectory, InstallerEngine.UserDataMarkerName)) &&
                   !File.Exists(Path.Combine(result.InstallDirectory,
                       InstallerEngine.PendingInstallMarkerName)),
                "Installer did not create the marked in-directory data folder.");
            Console.WriteLine("PASS: Installer writes the complete application without launching it");
            return 0;
        }

        private static int TestUpgrade()
        {
            var target = InstallerEngine.DefaultInstallDirectory;
            Assert(InstallerEngine.ValidateInstallDirectory(target),
                "Upgrade test requires the verified fresh test installation.");
            var settings = Path.Combine(target, "data", "settings.ini");
            const string savedSettings = "TargetInstanceCount=7\r\nAutoCheckForUpdates=False\r\n";
            File.WriteAllText(settings, savedSettings, Encoding.UTF8);
            var core = Path.Combine(target, "WechatDuokai.Core.dll");
            File.WriteAllText(core, "old-core-payload", Encoding.UTF8);
            var upgraded = InstallerEngine.Install(false);
            Assert(InstallerEngine.ValidateInstallDirectory(upgraded.InstallDirectory) &&
                   FileVersionInfo.GetVersionInfo(core).FileVersion.StartsWith(CurrentVersion,
                       StringComparison.Ordinal) &&
                   File.ReadAllText(settings, Encoding.UTF8) == savedSettings &&
                   UserPreferences.LoadTargetCount(Path.GetDirectoryName(settings)) == 7 &&
                   !File.Exists(Path.Combine(target, InstallerEngine.PendingInstallMarkerName)),
                "Manual upgrade did not replace the payload and preserve settings.");
            Console.WriteLine("PASS: Manual upgrade preserves settings and commits the full payload");
            return 0;
        }

        private static int CleanupTestInstall()
        {
            var locations = InstallerEngine.GetCleanupLocations();
            Assert(InstallerEngine.ValidateInstallDirectory(locations.InstallDirectory), "No marked test installation found.");
            Assert(string.Equals(Path.GetFullPath(locations.InstallDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(InstallerEngine.DefaultInstallDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase), "Cleanup test accepts only the exact default directory.");
            var planPath = Path.Combine(Path.GetTempPath(), "wechat-duokai-cleanup-test-" + Guid.NewGuid().ToString("N") + ".plan");
            var plan = new CleanupPlan
            {
                ParentProcessId = 0,
                DeleteSource = false,
                InstallDirectory = locations.InstallDirectory,
                SourceRoot = null,
                ArtifactRoot = null,
                PackageRoot = null,
                DesktopShortcut = InstallerEngine.DesktopShortcut,
                StartMenuDirectory = InstallerEngine.StartMenuDirectory,
                UserDataDirectory = null,
                WorkerPath = null,
                PlanPath = planPath
            };
            plan.Write(planPath);
            CleanupWorker.ExecuteForTests(planPath);
            Assert(!Directory.Exists(InstallerEngine.DefaultInstallDirectory), "Test installation was not removed.");
            Console.WriteLine("PASS: Cleanup removes the verified test installation");
            return 0;
        }

        private static void TestMutexRelease()
        {
            var readyFile = Path.Combine(Path.GetTempPath(), "wechat-duokai-test-" + Guid.NewGuid().ToString("N") + ".ready");
            var child = StartHelper("--hold-mutex", readyFile);
            try
            {
                WaitForFile(readyFile);
                Assert(File.ReadAllText(readyFile) == "ready", "Test mutex was already present.");
                var unlock = WindowsHandleUnlocker.ReleaseSingleInstanceLocks(AppKind.WeChat, new[] { child.Id });
                Assert(unlock.ClosedHandleCount > 0, "No matching mutex handle was closed.");
                var stillExists = Mutex.TryOpenExisting(MutexName, out var opened);
                opened?.Dispose();
                Assert(!stillExists, "Named mutex still exists after release.");
                Assert(!child.HasExited, "Holder process was terminated.");
            }
            finally
            {
                StopHelper(child);
                if (File.Exists(readyFile)) File.Delete(readyFile);
            }
        }

        private static void TestFileLockRelease()
        {
            var lockFile = Path.Combine(Path.GetTempPath(), "wechat-duokai-lock-" + Guid.NewGuid().ToString("N") + ".ini");
            var readyFile = lockFile + ".ready";
            var child = StartHelper("--hold-file", lockFile);
            try
            {
                WaitForFile(readyFile);
                var unlock = WindowsHandleUnlocker.ReleaseSingleInstanceLocks(AppKind.WeChat, new[] { child.Id }, lockFile);
                Assert(unlock.ClosedHandleCount > 0, "No matching file handle was closed.");
                Assert(unlock.RemovedLockFile && !File.Exists(lockFile), "Lock file was not removed.");
                Assert(!child.HasExited, "Holder process was terminated.");
            }
            finally
            {
                StopHelper(child);
                if (File.Exists(lockFile)) File.Delete(lockFile);
                if (File.Exists(readyFile)) File.Delete(readyFile);
            }
        }

        private static Process StartHelper(string option, string path)
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = Process.GetCurrentProcess().MainModule.FileName,
                Arguments = option + " \"" + path + "\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }

        private static void WaitForFile(string path)
        {
            for (var attempt = 0; attempt < 100 && !File.Exists(path); attempt++) Thread.Sleep(50);
            Assert(File.Exists(path), "Helper did not become ready.");
        }

        private static void StopHelper(Process child)
        {
            if (child != null && !child.HasExited)
            {
                child.Kill();
                child.WaitForExit(3000);
            }
            child?.Dispose();
        }

        private static string FindProjectRoot()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (var depth = 0; directory != null && depth < 9; depth++, directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, InstallerEngine.SourceMarkerName))) return directory.FullName;
            }
            throw new DirectoryNotFoundException("Project root not found.");
        }

        private static void Run(string name, Action test)
        {
            test();
            Console.WriteLine("PASS: " + name);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static string IncrementPatchVersion(string versionText)
        {
            Version version;
            if (!Version.TryParse(versionText, out version) || version.Build < 0)
            {
                throw new InvalidOperationException("Invalid product version: " + versionText);
            }

            return version.Major + "." + version.Minor + "." + (version.Build + 1);
        }

        private static void TestUpdateUiCache()
        {
            var settings = Path.Combine(UserPreferences.DataDirectory, "settings.ini");
            var cache = Path.Combine(UserPreferences.DataDirectory, UpdateCheckSchedule.StateFileName);
            var marker = Path.Combine(ApplicationStorage.ApplicationDirectory, InstallerEngine.PortableMarkerName);
            var originals = new[] { settings, cache, marker }.ToDictionary(path => path, path =>
                File.Exists(path) ? File.ReadAllBytes(path) : null);
            MainWindow window = null, reopened = null;
            try
            {
                Assert(!File.Exists(marker), "Run UI tests from the test build folder.");
                File.WriteAllText(marker, InstallerEngine.PortableMarkerValue);
                UserPreferences.SaveAutoDownloadUpdates(false);
                var offline = false;
                var json = BuildUpdateManifestJson(NextVersion, new string('a', 64), new string('b', 64), null);
                var checker = new ReleaseUpdateChecker(mode => offline ? (HttpMessageHandler)new OfflineResponse() :
                    new StaticManifestReleaseHandler(mode, new List<string>(), json));
                window = new MainWindow(new InstanceManager(), checker);
                InvokePrivate(window, "SetBusy", false);
                void Poll()
                {
                    var task = window.CheckForUpdatesAsync(true);
                    var until = DateTime.UtcNow.AddSeconds(8);
                    while (!task.IsCompleted && DateTime.UtcNow < until)
                        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                    Assert(task.IsCompleted, "The mock update request timed out.");
                    task.GetAwaiter().GetResult();
                }
                Poll();
                Assert(window.UpdateNowButton.IsEnabled && window.UpdateNowButton.Visibility == Visibility.Visible,
                    "Valid release did not enable install.");
                reopened = new MainWindow(new InstanceManager(), checker);
                Assert(reopened.UpdateStatusText.Text.Contains(NextVersion) &&
                    reopened.UpdateNowButton.Visibility == Visibility.Collapsed, "The cache was lost or allowed an unverified install.");
                offline = true;
                Poll();
                Assert(!window.UpdateNowButton.IsEnabled && window.UpdateNowButton.Visibility == Visibility.Collapsed &&
                    window.UpdateStatusText.Text.Contains("失败"), "Failed check left a stale installer available.");
            }
            finally
            {
                window?.Close();
                reopened?.Close();
                foreach (var saved in originals)
                    if (saved.Value == null) File.Delete(saved.Key);
                    else File.WriteAllBytes(saved.Key, saved.Value);
            }
        }

        private sealed class OfflineResponse : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { RequestMessage = request });
        }

        private sealed class StaticManifestReleaseHandler : HttpMessageHandler
        {
            private readonly bool _deliveryMode;
            private readonly List<string> _requests;
            private readonly string _manifestJson;

            internal StaticManifestReleaseHandler(bool deliveryMode, List<string> requests,
                string manifestJson)
            {
                _deliveryMode = deliveryMode;
                _requests = requests;
                _manifestJson = manifestJson;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var url = request.RequestUri.AbsoluteUri;
                lock (_requests)
                {
                    _requests.Add(url);
                }

                HttpResponseMessage response;
                if (!_deliveryMode && request.Method == HttpMethod.Head && string.Equals(url,
                        ReleaseUpdateChecker.LatestUpdateManifest,
                        StringComparison.OrdinalIgnoreCase))
                {
                    response = new HttpResponseMessage(HttpStatusCode.Found);
                    response.Headers.Location = new Uri(
                        "https://github.com/PascalePaF/wechat-wecom-duokai/releases/download/v" +
                        NextVersion + "/update-manifest.json");
                }
                else if (_deliveryMode && url.EndsWith(
                             "/v" + NextVersion + "/update-manifest.json",
                             StringComparison.OrdinalIgnoreCase))
                {
                    response = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(_manifestJson, Encoding.UTF8,
                            "application/json")
                    };
                }
                else if (!_deliveryMode &&
                         string.Equals(request.RequestUri.Host, "api.github.com",
                             StringComparison.OrdinalIgnoreCase))
                {
                    response = new HttpResponseMessage(HttpStatusCode.Forbidden)
                    {
                        Content = new StringContent("{\"message\":\"API rate limit exceeded\"}")
                    };
                    response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
                }
                else
                {
                    response = new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                response.RequestMessage = request;
                return Task.FromResult(response);
            }
        }

        private sealed class RateLimitedReleaseHandler : HttpMessageHandler
        {
            private readonly bool _assetMode;
            private readonly List<string> _requests;

            internal RateLimitedReleaseHandler(bool assetMode, List<string> requests)
            {
                _assetMode = assetMode;
                _requests = requests;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var url = request.RequestUri.AbsoluteUri;
                lock (_requests)
                {
                    _requests.Add(url);
                }

                HttpResponseMessage response;
                if (!_assetMode && request.Method == HttpMethod.Head &&
                    string.Equals(url, ReleaseUpdateChecker.LatestReleasePage,
                        StringComparison.OrdinalIgnoreCase))
                {
                    response = new HttpResponseMessage(HttpStatusCode.Found);
                    response.Headers.Location = new Uri(
                        "https://github.com/PascalePaF/wechat-wecom-duokai/releases/tag/v" +
                        NextVersion);
                }
                else if (!_assetMode &&
                         string.Equals(request.RequestUri.Host, "api.github.com",
                             StringComparison.OrdinalIgnoreCase))
                {
                    response = new HttpResponseMessage(HttpStatusCode.Forbidden)
                    {
                        Content = new StringContent("{\"message\":\"API rate limit exceeded\"}")
                    };
                    response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
                }
                else if (_assetMode && request.Method == HttpMethod.Head &&
                         url.EndsWith("/wechat_duokai-setup-v" + NextVersion + ".exe",
                             StringComparison.OrdinalIgnoreCase))
                {
                    response = CreateAssetResponse(481792);
                }
                else if (_assetMode && request.Method == HttpMethod.Head &&
                         url.EndsWith("/SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    response = CreateAssetResponse(580);
                }
                else
                {
                    response = new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                response.RequestMessage = request;
                return Task.FromResult(response);
            }

            private static HttpResponseMessage CreateAssetResponse(long size)
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(new byte[0])
                };
                response.Content.Headers.ContentLength = size;
                return response;
            }
        }

        private sealed class TrackingWeComLaunchPolicy : IWeComLaunchPolicy
        {
            internal int RequestedTarget { get; private set; }

            internal int DisposeCount { get; private set; }

            public IDisposable BeginLaunchSession(int targetCount)
            {
                RequestedTarget = targetCount;
                return new DelegateDisposable(() => DisposeCount++);
            }

            public WeComRegistryRecoveryResult RecoverPendingSession()
            {
                return WeComRegistryRecoveryResult.NoPendingRecovery;
            }
        }

        private sealed class DelegateDisposable : IDisposable
        {
            private Action _dispose;

            internal DelegateDisposable(Action dispose)
            {
                _dispose = dispose;
            }

            public void Dispose()
            {
                Interlocked.Exchange(ref _dispose, null)?.Invoke();
            }
        }

        private sealed class LaunchingFakeProcessEnvironment : IProcessEnvironment
        {
            private int _count;

            internal LaunchingFakeProcessEnvironment(string executablePath, int initialCount)
            {
                ExecutablePath = executablePath;
                _count = initialCount;
            }

            internal string ExecutablePath { get; }

            internal List<TimeSpan> Delays { get; } = new List<TimeSpan>();

            public int CurrentSessionId => 7;
            public bool MissingParents, Unavailable;
            public int AppearsOnRead;
            private int _reads;

            public IReadOnlyList<ProcessSnapshot> FindProcesses(IEnumerable<string> processNames)
            {
                if (++_reads == AppearsOnRead) _count++;
                if (Unavailable) return new[] { new ProcessSnapshot { Id = 1, ProcessName = "QQ",
                    SessionId = CurrentSessionId, IsCurrentUser = false, InspectionUnavailable = true } };
                return Enumerable.Range(1, _count).Select(index => new ProcessSnapshot
                {
                    Id = 900000 + index,
                    SessionId = CurrentSessionId,
                    ExecutablePath = ExecutablePath
                }).ToArray();
            }

            public IReadOnlyDictionary<int, int> GetParentProcessMap()
            {
                return MissingParents ? new Dictionary<int, int>() : Enumerable.Range(1, _count).ToDictionary(i => 900000 + i, _ => 0);
            }

            public void StartApplication(string executablePath)
            {
                Assert(string.Equals(executablePath, ExecutablePath, StringComparison.OrdinalIgnoreCase),
                    "Unexpected executable path in deterministic launch test.");
                _count++;
            }

            public ProcessCloseSummary CloseProcesses(IReadOnlyCollection<int> processIds,
                string expectedExecutablePath, TimeSpan gracefulTimeout,
                CancellationToken cancellationToken)
            {
                var eligible = processIds?.Count ?? 0;
                _count = 0;
                return new ProcessCloseSummary
                {
                    EligibleProcessCount = eligible,
                    GracefulExitCount = eligible
                };
            }

            public System.Threading.Tasks.Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
            {
                Delays.Add(delay);
                return System.Threading.Tasks.Task.CompletedTask;
            }
        }

        internal sealed class MultiClientFakeProcessEnvironment : IProcessEnvironment
        {
            private readonly string _weChatPath;
            private int _weChatCount;
            private readonly string _weComPath;
            private int _weComCount;
            private readonly string _qqPath;
            private int _qqCount;
            internal List<string> StartedPaths { get; } = new List<string>();

            internal MultiClientFakeProcessEnvironment(string weChatPath, int weChatCount,
                string weComPath, int weComCount, string qqPath = null, int qqCount = 0)
            {
                _weChatPath = weChatPath;
                _weChatCount = weChatCount;
                _weComPath = weComPath;
                _weComCount = weComCount;
                _qqPath = qqPath;
                _qqCount = qqCount;
            }

            public int CurrentSessionId => 7;
            public int Enumerations, ParentMaps;

            public IReadOnlyList<ProcessSnapshot> FindProcesses(IEnumerable<string> processNames)
            {
                Enumerations++;
                var names = processNames.ToArray();
                var list = new List<ProcessSnapshot>();
                void Add(string name, int start, string path, int count)
                {
                    if (!names.Contains(name)) return;
                    for (int i = 1; i <= count; i++)
                        list.Add(new ProcessSnapshot { Id = start + i, SessionId = CurrentSessionId, ExecutablePath = path });
                }
                Add("QQ", 900000, _qqPath, _qqCount);
                Add("WXWork", 800000, _weComPath, _weComCount);
                Add("Weixin", 700000, _weChatPath, _weChatCount);
                return list;
            }

            public IReadOnlyDictionary<int, int> GetParentProcessMap()
            {
                ParentMaps++;
                return Enumerable.Range(1, _qqCount).Select(i => 900000 + i)
                    .Concat(Enumerable.Range(1, _weComCount).Select(i => 800000 + i))
                    .Concat(Enumerable.Range(1, _weChatCount).Select(i => 700000 + i)).ToDictionary(i => i, _ => 0);
            }

            public void StartApplication(string executablePath)
            {
                StartedPaths.Add(executablePath);
                if (string.Equals(executablePath, _qqPath, StringComparison.OrdinalIgnoreCase)) _qqCount++;
            }

            public ProcessCloseSummary CloseProcesses(IReadOnlyCollection<int> processIds,
                string expectedExecutablePath, TimeSpan gracefulTimeout,
                CancellationToken cancellationToken)
            {
                var eligible = processIds?.Count ?? 0;
                if (_qqPath != null && string.Equals(expectedExecutablePath, _qqPath, StringComparison.OrdinalIgnoreCase))
                {
                    _qqCount = 0;
                }
                else if (string.Equals(expectedExecutablePath, _weComPath, StringComparison.OrdinalIgnoreCase))
                {
                    _weComCount = 0;
                }
                else if (string.Equals(expectedExecutablePath, _weChatPath, StringComparison.OrdinalIgnoreCase))
                {
                    _weChatCount = 0;
                }

                return new ProcessCloseSummary
                {
                    EligibleProcessCount = eligible,
                    GracefulExitCount = eligible
                };
            }

            public System.Threading.Tasks.Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
            {
                return System.Threading.Tasks.Task.CompletedTask;
            }
        }

        private sealed class FakeProcessEnvironment : IProcessEnvironment
        {
            private readonly string _path;
            private bool _closed;

            internal FakeProcessEnvironment(string path) { _path = path; }

            internal HashSet<int> ClosedProcessIds { get; } = new HashSet<int>();

            internal string ClosedExecutablePath { get; private set; }

            public int CurrentSessionId => 7;

            public System.Collections.Generic.IReadOnlyList<ProcessSnapshot> FindProcesses(
                System.Collections.Generic.IEnumerable<string> processNames)
            {
                if (_closed)
                {
                    return new ProcessSnapshot[0];
                }

                return new[]
                {
                    new ProcessSnapshot { Id = 10, SessionId = 7, ExecutablePath = _path },
                    new ProcessSnapshot { Id = 11, SessionId = 7, ExecutablePath = _path },
                    new ProcessSnapshot { Id = 20, SessionId = 7, ExecutablePath = _path },
                    new ProcessSnapshot { Id = 99, SessionId = 8, ExecutablePath = _path }
                };
            }

            public System.Collections.Generic.IReadOnlyDictionary<int, int> GetParentProcessMap()
            {
                return new Dictionary<int, int> { [10] = 0, [11] = 10, [20] = 0 };
            }

            public void StartApplication(string executablePath) { }

            public ProcessCloseSummary CloseProcesses(IReadOnlyCollection<int> processIds,
                string expectedExecutablePath, TimeSpan gracefulTimeout,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ClosedProcessIds.Clear();
                foreach (var processId in processIds ?? new int[0]) ClosedProcessIds.Add(processId);
                ClosedExecutablePath = expectedExecutablePath;
                _closed = true;
                return new ProcessCloseSummary
                {
                    EligibleProcessCount = ClosedProcessIds.Count,
                    GracefulExitCount = ClosedProcessIds.Count
                };
            }

            public System.Threading.Tasks.Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken)
            {
                return System.Threading.Tasks.Task.CompletedTask;
            }
        }
    }
}
