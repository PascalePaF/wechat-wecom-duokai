using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.CompilerServices;
using WechatDuokai.Update;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool recovered;
            try { recovered = RecoverUpdate(AppDomain.CurrentDomain.BaseDirectory); }
            catch (Exception ex)
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("Themes/ThemeResources.xaml", UriKind.Relative)
                });
                ThemeManager.Initialize(ParseForcedTheme(args));
                var portable = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".wechat-duokai-portable"));
                ThemedDialogService.Show(null, "更新恢复",
                    ex is IOException && ex.Message == "正在更新，请等待更新完成" ? ex.Message :
                    portable ? "恢复失败，请重新解压绿色版并保留 data 文件夹。" : "恢复失败，请重新运行安装包。", true);
                return 1;
            }
            return RunApplication(args, recovered);
        }

        internal static bool RecoverUpdate(string folder) => PayloadJournal.Recover(folder);

        // The CLR must not bind the Core assembly until the payload has been checked.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int RunApplication(string[] args, bool recovered)
        {
            var autoStartLaunch = HasArgument(args, WindowsStartupIntegration.AutoStartArgument);
            WindowsShellIntegration.TrySetCurrentProcessAppUserModelId(ProductIdentity.MainAppUserModelId);
            var mutexCreated = false;
            using (var mutex = new Mutex(true, "Local\\WechatDuokai.ControlCenter", out mutexCreated))
            using (var activation = new EventWaitHandle(false, EventResetMode.AutoReset,
                       SingleInstanceActivation.EventName))
            {
                if (!mutexCreated)
                {
                    if (!autoStartLaunch)
                    {
                        var command = LaunchPlan.ExplicitClient(args);
                        if (command == null || !AssistantIntegration.Signal(
                            LaunchSignals.Name(typeof(Program).Assembly.Location, command.Value)))
                            activation.Set();
                    }
                    return 0;
                }

                var application = new Application
                {
                    ShutdownMode = ShutdownMode.OnMainWindowClose
                };
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("Themes/ThemeResources.xaml", UriKind.Relative)
                });
                StartupIntegrationResult startupResult = null;
                bool deferredStartup = false;
                try
                {
                    if (ApplicationStorage.IsInstallationPending())
                    {
                        ThemeManager.Initialize(ParseForcedTheme(args));
                        ThemedDialogService.Show(null, "安装需要完成",
                            "请重新运行安装包完成安装。", true);
                        return 1;
                    }
                    ApplicationStorage.EnsureReady();
                    ThemeManager.Initialize(ParseForcedTheme(args));
                    var executablePath = Process.GetCurrentProcess().MainModule?.FileName;
                    WindowsShellIntegration.NotifyIconChanged(executablePath);
                    if (UserPreferences.TryReadSettings(out var settings) && settings.StartupValid)
                        startupResult = SynchronizeStartup(settings, executablePath);
                    else
                        deferredStartup = true;
                }
                catch (Exception ex)
                {
                    ThemeManager.Initialize(ParseForcedTheme(args));
                    ThemedDialogService.Show(null, "数据目录不可用", ex.Message, true);
                    return 1;
                }
                application.DispatcherUnhandledException += (sender, eventArgs) =>
                {
                    ThemedDialogService.Show(application.MainWindow, "运行提示",
                        "程序已停止。\r\n" +
                        eventArgs.Exception.Message, true);
                    eventArgs.Handled = true;
                    application.Shutdown(1);
                };

                var mainWindow = new MainWindow();
                if (deferredStartup) mainWindow.DeferStartupSync();
                if (startupResult != null && (!startupResult.Succeeded || startupResult.Conflict))
                    mainWindow.StartupSynchronizationWarning = startupResult.Message;
                mainWindow.ConfigureStartup(args, () => new AssistantTray(mainWindow), recovered);
                application.SessionEnding += (_, _) => mainWindow.AllowShutdown();
                using var signals = new LaunchSignals(application.Dispatcher, typeof(Program).Assembly.Location,
                    mainWindow.RequestFill, mainWindow.RequestExit);
                if (autoStartLaunch && UserPreferences.LoadRunAtWindowsStartup() &&
                    UserPreferences.LoadStartMinimizedOnAutoStart())
                {
                    mainWindow.WindowState = WindowState.Minimized;
                }
                var activationListener = SingleInstanceActivation.Register(activation,
                    application.Dispatcher, mainWindow);
                try
                {
                    return application.Run(mainWindow);
                }
                finally
                {
                    activationListener.Unregister(null);
                }
            }
        }

        internal static StartupIntegrationResult SynchronizeStartup(SettingsSnapshot settings, string executablePath)
        {
            if (settings.RunAtStartup && new ApplicationUpdateService().DetectCurrentMode() == ApplicationInstallMode.Unknown)
                return null;
            var result = WindowsStartupIntegration.Synchronize(settings.RunAtStartup, executablePath, settings.RegisteredPath);
            if (result.Succeeded && !result.Conflict &&
                (result.Changed || !string.Equals(settings.RegisteredPath, settings.RunAtStartup ? executablePath : null,
                    StringComparison.OrdinalIgnoreCase)))
            {
                try { UserPreferences.SaveStartupRegistration(settings.RunAtStartup, settings.RunAtStartup ? executablePath : null); }
                catch (Exception)
                {
                    result.Succeeded = false;
                    result.Message = result.UndoIfUnchanged() ? "开机启动设置保存失败" : "请核对 Windows 启动项";
                }
            }
            return result;
        }

        private static AppTheme? ParseForcedTheme(string[] args)
        {
            return ThemeManager.ParseForcedTheme(args);
        }

        internal static bool HasArgument(string[] args, string expected)
        {
            return args != null && !string.IsNullOrWhiteSpace(expected) &&
                   args.Any(value => string.Equals(value, expected,
                       StringComparison.OrdinalIgnoreCase));
        }
    }

    internal static class SingleInstanceActivation
    {
        internal const string EventName = "Local\\WechatDuokai.ControlCenter.Activate";

        internal static RegisteredWaitHandle Register(EventWaitHandle signal,
            Dispatcher dispatcher, Window window)
        {
            return ThreadPool.RegisterWaitForSingleObject(signal, (state, timedOut) =>
            {
                if (!timedOut && !dispatcher.HasShutdownStarted)
                    dispatcher.BeginInvoke(new Action(() => Restore(window)));
            }, null, Timeout.Infinite, false);
        }

        internal static void Restore(Window window)
        {
            if (window is MainWindow assistant) { assistant.RestoreAssistant(); return; }
            if (window == null || !window.IsLoaded) return;
            if (window.WindowState == WindowState.Minimized)
                window.WindowState = WindowState.Normal;
            window.Show();
            window.Activate();
        }
    }
}
