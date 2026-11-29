using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    public partial class MainWindow : Window
    {
        internal const double MinimumWindowWidth = 901d;
        internal const double MinimumWindowHeight = 513d;
        private static readonly string CurrentVersion = ProductIdentity.GetVersion(typeof(MainWindow).Assembly);
        private static readonly Regex DigitsOnly = new Regex("^[0-9]+$", RegexOptions.Compiled);
        private readonly InstanceManager _instanceManager;
        private readonly DiagnosticReportService _diagnostics = new DiagnosticReportService();
        private readonly ReleaseUpdateChecker _updateChecker;
        private readonly ApplicationUpdateService _applicationUpdater = new ApplicationUpdateService();
        private readonly DispatcherTimer _refreshTimer;
        private readonly DispatcherTimer _automaticUpdateTimer;
        private readonly AutomaticUpdateCoordinator _automaticUpdateCoordinator;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly CancellationToken _lifetimeToken;
        private AppDefinition _qq;
        private AppDefinition _weChat;
        private AppDefinition _weCom;
        private bool _busy;
        private bool _loadingTargetCount = true;
        private int _targetCount;
        private bool _checkingUpdates;
        private bool _preparingUpdate;
        private bool _installingUpdate;
        private bool _showingSettings;
        private bool _initializingSettings = true;
        private ReleaseUpdateResult _availableUpdate;
        private PreparedUpdatePackage _preparedUpdate;
        internal string StartupSynchronizationWarning { get; set; }

        public MainWindow()
            : this(new InstanceManager(), new ReleaseUpdateChecker())
        {
        }

        internal MainWindow(InstanceManager instanceManager, ReleaseUpdateChecker updateChecker)
        {
            _lifetimeToken = _lifetime.Token;
            _instanceManager = instanceManager ?? throw new ArgumentNullException(nameof(instanceManager));
            _updateChecker = updateChecker ?? throw new ArgumentNullException(nameof(updateChecker));
            InitializeComponent();
            UpdateThemeButton();
            Title = ProductIdentity.Name + " V" + CurrentVersion;
            HeaderVersionText.Text = "V" + CurrentVersion;
            SettingsVersionText.Text = "V" + CurrentVersion;
            DataObject.AddPastingHandler(TargetCountBox, TargetCountBox_OnPaste);
            _targetCount = UserPreferences.LoadTargetCount();
            TargetCountBox.Text = _targetCount.ToString();
            _loadingTargetCount = false;
            SynchronizeSettingsControls();
            _initializingSettings = false;
            SetBusy(true);

            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _refreshTimer.Tick += (sender, args) => RefreshClientStatus();
            _automaticUpdateCoordinator = new AutomaticUpdateCoordinator(
                () => UserPreferences.LoadAutoCheckForUpdates(),
                () => !_checkingUpdates && UpdateCheckSchedule.ShouldCheckAutomatically(),
                () => CheckForUpdatesAsync(false));
            _automaticUpdateTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromMinutes(1)
            };
            _automaticUpdateTimer.Tick += async (sender, args) =>
                await CheckScheduledUpdateSafelyAsync();

            Loaded += async (sender, args) =>
            {
                var recovery = await Task.Run(() => _instanceManager.RecoverPendingWeComRegistryState());
                if (_lifetimeToken.IsCancellationRequested) return;
                LocateClients();
                SetBusy(false);
                UpdateThemeButton();
                ApplyProportionalScale();
                RefreshClientStatus();
                _refreshTimer.Start();
                _automaticUpdateTimer.Start();
                await Task.Run(() => _applicationUpdater.CleanupStaleDownloads());
                if (_lifetimeToken.IsCancellationRequested) return;
                if (recovery.Outcome != WeComRegistryRecoveryOutcome.None &&
                    !string.IsNullOrWhiteSpace(recovery.Message))
                {
                    var brush = recovery.Outcome == WeComRegistryRecoveryOutcome.Restored
                        ? "SuccessBrush"
                        : recovery.Outcome == WeComRegistryRecoveryOutcome.ExternalStatePreserved
                            ? "InfoBrush"
                            : "WarningBrush";
                    SetStatus(recovery.Message, brush);
                }
                if (!string.IsNullOrWhiteSpace(StartupSynchronizationWarning))
                    SetStatus(StartupSynchronizationWarning, "WarningBrush");
                try
                {
                    // Stagger the first check; the timer continues to honor the local schedule
                    // for as long as this window remains open.
                    await Task.Delay(UpdateCheckSchedule.GetStartupDelay(), _lifetimeToken);
                    _automaticUpdateCoordinator.CompleteStartupDelay();
                    await CheckScheduledUpdateSafelyAsync();
                }
                catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
                {
                }
            };
            Activated += (sender, args) =>
            {
                if (_showingSettings && GeneralSettingsPanel.Visibility == Visibility.Visible)
                    RefreshSettingsFileStatus();
                if (ThemeManager.RefreshSystemTheme())
                {
                    UpdateThemeButton();
                    WindowChromeHelper.Apply(this);
                }
            };
            Closed += (sender, args) =>
            {
                _refreshTimer.Stop();
                _automaticUpdateTimer.Stop();
                _lifetime.Cancel();
                _lifetime.Dispose();
            };
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            WindowChromeHelper.Apply(this);
        }

        private void ScaleViewport_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ApplyProportionalScale(e.NewSize.Width, e.NewSize.Height);
        }

        internal static double CalculateInterfaceScale(double windowWidth, double windowHeight)
        {
            if (double.IsNaN(windowWidth) || double.IsInfinity(windowWidth) ||
                double.IsNaN(windowHeight) || double.IsInfinity(windowHeight) ||
                windowWidth <= 0 || windowHeight <= 0)
            {
                return 1d;
            }

            return Math.Max(1d, Math.Min(windowWidth / MinimumWindowWidth,
                windowHeight / MinimumWindowHeight));
        }

        private void ApplyProportionalScale()
        {
            if (ScaleViewport == null)
            {
                return;
            }

            ApplyProportionalScale(ScaleViewport.ActualWidth, ScaleViewport.ActualHeight);
        }

        private void ApplyProportionalScale(double viewportWidth, double viewportHeight)
        {
            if (ScaledRoot == null || InterfaceScaleTransform == null ||
                viewportWidth <= 0 || viewportHeight <= 0)
            {
                return;
            }

            var windowWidth = ActualWidth > 0 ? ActualWidth : Width;
            var windowHeight = ActualHeight > 0 ? ActualHeight : Height;
            var scale = CalculateInterfaceScale(windowWidth, windowHeight);

            InterfaceScaleTransform.ScaleX = scale;
            InterfaceScaleTransform.ScaleY = scale;
            ScaledRoot.Width = viewportWidth / scale;
            ScaledRoot.Height = viewportHeight / scale;
        }

        private void LocateClients()
        {
            _qq = ApplicationLocator.FindQQ(UserPreferences.LoadCustomClientPath(AppKind.QQ));
            _weChat = ApplicationLocator.FindWeChat(UserPreferences.LoadCustomClientPath(AppKind.WeChat));
            _weCom = ApplicationLocator.FindWeCom(UserPreferences.LoadCustomClientPath(AppKind.WeCom));
            QQPath.Text = DescribePath(_qq);
            WeChatPath.Text = DescribePath(_weChat);
            WeComPath.Text = DescribePath(_weCom);
        }

        private static string DescribePath(AppDefinition application)
        {
            return application != null && application.IsAvailable
                ? application.ExecutablePath
                : "未找到客户端 · 点击 … 手动选择";
        }

        private AppDefinition ClientFor(AppKind kind)
        {
            switch (kind)
            {
                case AppKind.QQ: return _qq;
                case AppKind.WeChat: return _weChat;
                case AppKind.WeCom: return _weCom;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static string DisplayName(AppKind kind)
        {
            switch (kind)
            {
                case AppKind.QQ: return "QQ";
                case AppKind.WeChat: return "微信";
                case AppKind.WeCom: return "企业微信";
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private void RefreshClientStatus()
        {
            var qqCount = GetCurrentCount(_qq);
            var weChatCount = GetCurrentCount(_weChat);
            var weComCount = GetCurrentCount(_weCom);
            UpdateFooterCounts(qqCount, weChatCount, weComCount);
            if (_busy) return;
            UpdateClientStatus(_qq, QQStatus, QQButton, QQExitButton, qqCount);
            UpdateClientStatus(_weChat, WeChatStatus, WeChatButton, WeChatExitButton, weChatCount);
            UpdateClientStatus(_weCom, WeComStatus, WeComButton, WeComExitButton, weComCount);
        }

        private void UpdateFooterCounts(int qqCount, int weChatCount, int weComCount)
        {
            FooterQQCount.Text = qqCount.ToString();
            FooterWeChatCount.Text = weChatCount.ToString();
            FooterWeComCount.Text = weComCount.ToString();
            AutomationProperties.SetName(FooterQQCountLine,
                $"当前 QQ 窗口 {qqCount} 个");
            AutomationProperties.SetName(FooterWeChatCountLine,
                $"当前微信窗口 {weChatCount} 个");
            AutomationProperties.SetName(FooterWeComCountLine,
                $"当前企业微信窗口 {weComCount} 个");
        }

        private int GetCurrentCount(AppDefinition application)
        {
            if (application == null || !application.IsAvailable)
            {
                return 0;
            }

            try
            {
                return _instanceManager.GetInstanceCount(application);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private void UpdateClientStatus(AppDefinition application, TextBlock status, Button button,
            Button exitButton, int count)
        {
            if (application == null || !application.IsAvailable)
            {
                status.Text = "当前未检测到";
                status.SetResourceReference(ForegroundProperty, "WarningBrush");
                button.IsEnabled = false;
                exitButton.IsEnabled = false;
                return;
            }

            status.Text = count > 0 ? $"当前运行 {count} 个实例" : "已验证官方客户端";
            status.SetResourceReference(ForegroundProperty, count > 0 ? "SuccessBrush" : "TextSecondaryBrush");
            button.IsEnabled = !_busy;
            var backgroundCount = count == 0 ? _instanceManager.GetKnownBackgroundProcessCount(application) : 0;
            if (count == 0 && backgroundCount > 0)
            {
                status.Text = $"仍有 {backgroundCount} 个关联后台待清理";
                status.SetResourceReference(ForegroundProperty, "WarningBrush");
            }
            exitButton.IsEnabled = !_busy && (count > 0 || backgroundCount > 0);
        }

        private async void QQButton_Click(object sender, RoutedEventArgs e)
        {
            await StartOrRestoreAsync(AppKind.QQ);
        }

        private async void WeChatButton_Click(object sender, RoutedEventArgs e)
        {
            await StartOrRestoreAsync(AppKind.WeChat);
        }

        private async void WeComButton_Click(object sender, RoutedEventArgs e)
        {
            await StartOrRestoreAsync(AppKind.WeCom);
        }

        private async void QQExitButton_Click(object sender, RoutedEventArgs e)
        {
            await ExitAllAsync(AppKind.QQ);
        }

        private async void WeChatExitButton_Click(object sender, RoutedEventArgs e)
        {
            await ExitAllAsync(AppKind.WeChat);
        }

        private async void WeComExitButton_Click(object sender, RoutedEventArgs e)
        {
            await ExitAllAsync(AppKind.WeCom);
        }

        private void QQSelectButton_Click(object sender, RoutedEventArgs e)
        {
            SelectClient(AppKind.QQ);
        }

        private void WeChatSelectButton_Click(object sender, RoutedEventArgs e)
        {
            SelectClient(AppKind.WeChat);
        }

        private void WeComSelectButton_Click(object sender, RoutedEventArgs e)
        {
            SelectClient(AppKind.WeCom);
        }

        private void SelectClient(AppKind kind)
        {
            var expectedName = DisplayName(kind);
            var existing = ClientFor(kind);
            var initialDirectory = existing != null && existing.IsAvailable
                ? Path.GetDirectoryName(existing.ExecutablePath)
                : Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var selectedPath = ThemedPathPicker.SelectFile(this,
                "选择腾讯官方" + expectedName + "程序", initialDirectory,
                kind == AppKind.WeChat
                    ? new[] { "Weixin.exe", "WeChat.exe" }
                    : kind == AppKind.QQ ? new[] { "QQ.exe" }
                        : new[] { "WXWork.exe", "WeCom.exe", "企业微信.exe" });
            if (selectedPath == null) return;
            var validation = ClientExecutableValidator.Validate(selectedPath, kind);
            if (!validation.IsValid)
            {
                SetStatus("所选文件未通过官方客户端验证", "WarningBrush");
                ThemedDialogService.Show(this, "未通过验证", validation.ErrorMessage, true);
                return;
            }

            UserPreferences.SaveCustomClientPath(kind, validation.NormalizedPath);
            LocateClients();
            RefreshClientStatus();
            SetStatus(expectedName + "位置已保存 · 腾讯签名有效", "SuccessBrush");
        }

        private async Task StartOrRestoreAsync(AppKind kind)
        {
            if (_busy) return;
            var application = ClientFor(kind);
            if (application == null || !application.IsAvailable)
            {
                LocateClients();
                application = ClientFor(kind);
            }

            if (application == null || !application.IsAvailable)
            {
                var name = DisplayName(kind);
                SetStatus("未找到" + name + "，可点击卡片内的 … 手动选择。", "WarningBrush");
                ThemedDialogService.Show(this, "未找到客户端",
                    "没有找到通过腾讯签名验证的官方客户端。\r\n\r\n" +
                    "请先安装官方版本，或点击卡片中的 … 选择程序文件。");
                return;
            }

            SetBusy(true);
            try
            {
                var result = await _instanceManager.EnsureTargetCountAsync(
                    application, _targetCount,
                    message => Dispatcher.Invoke(() => SetStatus(message, "InfoBrush")),
                    _lifetimeToken);
                SetStatus(result.Message, result.Success ? "SuccessBrush" : "WarningBrush");
                if (!result.Success)
                    ThemedDialogService.Show(this, "补开结果", result.Message);
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                if (_lifetimeToken.IsCancellationRequested) return;
                SetStatus("启动未完成：" + ex.Message, "DangerBrush");
                ThemedDialogService.Show(this, "启动提示",
                    "启动未完成，但程序没有修改客户端文件。\r\n\r\n" + ex.Message, true);
            }
            finally
            {
                if (!_lifetimeToken.IsCancellationRequested)
                {
                    SetBusy(false);
                    RefreshClientStatus();
                }
            }
        }

        private async Task ExitAllAsync(AppKind kind)
        {
            if (_busy) return;
            var application = ClientFor(kind);
            var name = DisplayName(kind);
            var count = GetCurrentCount(application);
            var backgroundCount = _instanceManager.GetKnownBackgroundProcessCount(application);
            if (count == 0 && backgroundCount == 0)
            {
                SetStatus("当前没有正在运行的" + name + "窗口。", "InfoBrush");
                RefreshClientStatus();
                return;
            }

            var confirmed = ThemedDialogService.Confirm(this,
                "退出全部" + name + "窗口",
                (count > 0 ? "将退出当前 Windows 用户会话中的全部 " + count + " 个" + name + "实例，并清理已核验的关联后台。"
                    : "将重新核验此前捕获的 " + backgroundCount + " 个关联后台候选，仅在归属确认后清理。") + "\r\n\r\n" +
                "先请求正常关闭，超时后结束仍残留的目标进程。不会注销账号或删除聊天；尚未保存的内容可能丢失。是否继续？",
                "确认退出", true);
            if (!confirmed)
            {
                return;
            }

            SetBusy(true);
            try
            {
                var result = await _instanceManager.ExitAllInstancesAsync(
                    application,
                    message => Dispatcher.Invoke(() => SetStatus(message, "InfoBrush")),
                    _lifetimeToken);
                _lifetimeToken.ThrowIfCancellationRequested();
                SetStatus(result.Message, result.Success ? "SuccessBrush" : "WarningBrush");
                if (!result.Success)
                {
                    ThemedDialogService.Show(this, "退出结果", result.Message);
                }
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                if (_lifetimeToken.IsCancellationRequested) return;
                SetStatus("退出未完成：" + ex.Message, "DangerBrush");
                ThemedDialogService.Show(this, "退出提示",
                    "退出未完成；程序只处理当前用户会话中的匹配主程序与经核验的关联后台，不会扩大结束范围。\r\n\r\n" + ex.Message,
                    true);
            }
            finally
            {
                if (!_lifetimeToken.IsCancellationRequested)
                {
                    SetBusy(false);
                    RefreshClientStatus();
                }
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            QQButton.IsEnabled = !busy && _qq != null && _qq.IsAvailable;
            WeChatButton.IsEnabled = !busy && _weChat != null && _weChat.IsAvailable;
            WeComButton.IsEnabled = !busy && _weCom != null && _weCom.IsAvailable;
            QQExitButton.IsEnabled = !busy && (GetCurrentCount(_qq) > 0 || _instanceManager.GetKnownBackgroundProcessCount(_qq) > 0);
            WeChatExitButton.IsEnabled = !busy && (GetCurrentCount(_weChat) > 0 || _instanceManager.GetKnownBackgroundProcessCount(_weChat) > 0);
            WeComExitButton.IsEnabled = !busy && (GetCurrentCount(_weCom) > 0 || _instanceManager.GetKnownBackgroundProcessCount(_weCom) > 0);
            QQSelectButton.IsEnabled = !busy;
            WeChatSelectButton.IsEnabled = !busy;
            WeComSelectButton.IsEnabled = !busy;
            DecreaseButton.IsEnabled = !busy;
            IncreaseButton.IsEnabled = !busy;
            TargetCountBox.IsEnabled = !busy;
            DiagnosticsButton.IsEnabled = !busy;
            OpenDataDirectoryButton.IsEnabled = !busy;
            AutoUpdateCheckBox.IsEnabled = !busy;
            AutoDownloadUpdatesCheckBox.IsEnabled = !busy && !_preparingUpdate;
            RunAtStartupCheckBox.IsEnabled = !busy;
            StartMinimizedCheckBox.IsEnabled = !busy && RunAtStartupCheckBox.IsChecked == true;
            SystemThemeRadio.IsEnabled = !busy;
            LightThemeRadio.IsEnabled = !busy;
            DarkThemeRadio.IsEnabled = !busy;
            HalloweenThemeRadio.IsEnabled = !busy;
            HalloweenLightThemeRadio.IsEnabled = !busy;
            CheckUpdateButton.IsEnabled = !busy && !_checkingUpdates && !_preparingUpdate;
            UpdateNowButton.IsEnabled = !busy && !_installingUpdate && !_preparingUpdate &&
                                        _availableUpdate != null && _availableUpdate.CanInstallUpdate;
            SettingsReleaseButton.IsEnabled = !busy;
            ThemeButton.IsEnabled = !busy;
        }

        private void SetTargetCount(int count)
        {
            count = Math.Max(1, Math.Min(10, count));
            TargetCountBox.Text = count.ToString();
            TargetCountBox.CaretIndex = TargetCountBox.Text.Length;
        }

        private void DecreaseButton_Click(object sender, RoutedEventArgs e) { SetTargetCount(_targetCount - 1); }

        private void IncreaseButton_Click(object sender, RoutedEventArgs e) { SetTargetCount(_targetCount + 1); }

        private void TargetCountBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !DigitsOnly.IsMatch(e.Text);
        }

        private void TargetCountBox_OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            var text = e.DataObject.GetData(typeof(string)) as string;
            if (string.IsNullOrWhiteSpace(text) || !DigitsOnly.IsMatch(text)) e.CancelCommand();
        }

        private void TargetCountBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            int count;
            if (_loadingTargetCount || !int.TryParse(TargetCountBox.Text, out count) ||
                count < 1 || count > 10 || count == _targetCount) return;

            _targetCount = count;
            try
            {
                UserPreferences.SaveTargetCount(count);
                CountSaveHint.Text = "●  数量会自动保存";
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                                       ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                CountSaveHint.Text = "●  数量保存失败";
                SetStatus("本次窗口数已生效，保存失败。请检查 data 中的设置文件和写入权限。", "WarningBrush");
            }
        }

        private void TargetCountBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            SetTargetCount(_targetCount);
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _lifetimeToken.IsCancellationRequested) return;
            SetSettingsViewVisible(!IsThemePageOpen, SettingsSection.Themes);
        }

        private bool IsThemePageOpen => _showingSettings && ThemeSettingsPanel.Visibility == Visibility.Visible;

        private void UpdateThemeButton()
        {
            ThemeGlyph.Text = ThemeManager.IsDark ? "☾" : "☀";
            ThemeGlyph.Visibility = ThemeManager.IsHalloween ? Visibility.Collapsed : Visibility.Visible;
            ThemeLabel.Text = IsThemePageOpen ? "收起主题" : ThemeManager.DisplayName;
            var action = IsThemePageOpen ? "关闭主题页面，回到主界面" : "打开主题页面";
            ThemeButton.ToolTip = action;
            AutomationProperties.SetName(ThemeButton, action);
        }

        private void SynchronizeSettingsControls()
        {
            var wasInitializing = _initializingSettings;
            _initializingSettings = true;
            AutoUpdateCheckBox.IsChecked = UserPreferences.LoadAutoCheckForUpdates();
            AutoDownloadUpdatesCheckBox.IsChecked = UserPreferences.LoadAutoDownloadUpdates();
            RunAtStartupCheckBox.IsChecked = UserPreferences.LoadRunAtWindowsStartup() &&
                                            string.IsNullOrWhiteSpace(StartupSynchronizationWarning);
            StartMinimizedCheckBox.IsChecked = UserPreferences.LoadStartMinimizedOnAutoStart();
            StartMinimizedCheckBox.IsEnabled = !_busy && RunAtStartupCheckBox.IsChecked == true;
            RefreshUpdateScheduleText();
            SynchronizeThemePreferenceControls();
            _initializingSettings = wasInitializing;
        }

        private void SynchronizeThemePreferenceControls()
        {
            var wasInitializing = _initializingSettings;
            _initializingSettings = true;
            SystemThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.System;
            LightThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Light;
            DarkThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Dark;
            HalloweenThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Halloween;
            HalloweenLightThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.HalloweenLight;
            _initializingSettings = wasInitializing;
        }

        private void ThemePreference_Checked(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings || !(sender is RadioButton radio) || radio.IsChecked != true)
            {
                return;
            }

            AppThemePreference preference;
            if (!Enum.TryParse(Convert.ToString(radio.Tag), true, out preference) ||
                !Enum.IsDefined(typeof(AppThemePreference), preference))
            {
                return;
            }

            var saved = ThemeManager.SetPreference(preference);
            UpdateThemeButton();
            WindowChromeHelper.Apply(this);
            SetStatus(!saved ? "主题已临时应用，但保存失败 · 请检查程序目录写入权限" : preference == AppThemePreference.System
                ? "主题已设为跟随 Windows 系统"
                : "主题设置已保存", saved ? "SuccessBrush" : "WarningBrush");
        }

        private async void AutoUpdateCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings)
            {
                return;
            }

            var enabled = AutoUpdateCheckBox.IsChecked == true;
            UserPreferences.SaveAutoCheckForUpdates(enabled);
            RefreshSettingsFileStatus();
            RefreshUpdateScheduleText();
            SetStatus(enabled
                ? "已开启每日版本检查"
                : "已关闭每日版本检查 · 仍可手动检查", "SuccessBrush");
            if (enabled)
                await CheckScheduledUpdateSafelyAsync();
        }

        private async Task CheckScheduledUpdateSafelyAsync()
        {
            try
            {
                await _automaticUpdateCoordinator.CheckIfDueAsync();
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                UpdateCheckSchedule.RecordFailure(null);
                RefreshUpdateScheduleText();
                if (_showingSettings)
                    SetStatus("自动检查暂未完成：" + ex.Message, "WarningBrush");
            }
        }

        private async void AutoDownloadUpdatesCheckBox_Changed(object sender,
            RoutedEventArgs e)
        {
            if (_initializingSettings)
            {
                return;
            }

            var enabled = AutoDownloadUpdatesCheckBox.IsChecked == true;
            UserPreferences.SaveAutoDownloadUpdates(enabled);
            RefreshSettingsFileStatus();
            SetStatus(enabled
                ? "发现新版本后会自动下载并校验 · 安装前仍需确认"
                : "已关闭更新包自动下载", "SuccessBrush");

            if (enabled && _availableUpdate != null && _availableUpdate.CanInstallUpdate &&
                _applicationUpdater.DetectCurrentMode() != ApplicationInstallMode.Unknown)
            {
                await TryPrepareUpdateAutomaticallyAsync();
            }
        }

        private void RunAtStartupCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings)
            {
                return;
            }

            var enabled = RunAtStartupCheckBox.IsChecked == true;
            if (enabled &&
                _applicationUpdater.DetectCurrentMode() == ApplicationInstallMode.Unknown)
            {
                SetRunAtStartupCheckBox(UserPreferences.LoadRunAtWindowsStartup());
                SetStatus("开发目录不创建开机启动项 · 请使用安装版或正式绿色版", "WarningBrush");
                ThemedDialogService.Show(this, "无法启用开机启动",
                    "当前目录不是带正式标记的安装版或绿色版。\r\n\r\n" +
                    "为避免把源码构建目录写入 Windows 启动项，本次没有启用。", true);
                return;
            }

            var executablePath = Process.GetCurrentProcess().MainModule?.FileName;
            var result = WindowsStartupIntegration.Synchronize(enabled, executablePath,
                UserPreferences.LoadStartupRegisteredPath());
            if (enabled && result.Conflict &&
                !string.IsNullOrWhiteSpace(result.ExistingOwnedCommand))
            {
                if (!ThemedDialogService.Confirm(this, "切换开机启动程序",
                        "另一份微窗助手已设置为开机启动。\r\n\r\n" +
                        "是否改为由当前这份程序启动？原程序文件不会被删除。", "确认切换"))
                {
                    SetRunAtStartupCheckBox(false);
                    SetStatus("已保留另一份程序的开机启动设置", "InfoBrush");
                    return;
                }
                result = WindowsStartupIntegration.ReplaceOwnedStartupIfUnchanged(
                    result.ExistingOwnedCommand, executablePath);
            }
            if (!result.Succeeded)
            {
                SetRunAtStartupCheckBox(result.Conflict
                    ? false
                    : UserPreferences.LoadRunAtWindowsStartup());
                SetStatus(result.Message, "WarningBrush");
                ThemedDialogService.Show(this, "开机启动设置", result.Message, true);
                return;
            }

            UserPreferences.SaveStartupRegistration(enabled, enabled ? executablePath : null);
            RefreshSettingsFileStatus();
            StartupSynchronizationWarning = null;
            StartMinimizedCheckBox.IsEnabled = !_busy && enabled;
            SetStatus(result.Message, result.Conflict ? "InfoBrush" : "SuccessBrush");
        }

        private void StartMinimizedCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings)
            {
                return;
            }

            var enabled = StartMinimizedCheckBox.IsChecked == true;
            UserPreferences.SaveStartMinimizedOnAutoStart(enabled);
            RefreshSettingsFileStatus();
            SetStatus(enabled
                ? "开机自动启动时将最小化显示"
                : "开机自动启动时将正常显示窗口", "SuccessBrush");
        }

        private void SetRunAtStartupCheckBox(bool enabled)
        {
            var wasInitializing = _initializingSettings;
            _initializingSettings = true;
            RunAtStartupCheckBox.IsChecked = enabled;
            StartMinimizedCheckBox.IsEnabled = !_busy && enabled;
            _initializingSettings = wasInitializing;
        }

        private void RefreshUpdateScheduleText()
        {
            if (UpdateScheduleText == null)
            {
                return;
            }
            UpdateScheduleText.Text = UserPreferences.LoadAutoCheckForUpdates()
                ? UpdateCheckSchedule.GetDisplaySummary()
                : "自动检查已关闭 · 仍可随时手动检查";
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            SetSettingsViewVisible(!_showingSettings);
        }

        private void GeneralSettingsTabButton_Click(object sender, RoutedEventArgs e)
        {
            SetSettingsSection(false);
        }

        private void AboutSettingsTabButton_Click(object sender, RoutedEventArgs e)
        {
            SetSettingsSection(true);
        }

        private void ThemeSettingsTabButton_Click(object sender, RoutedEventArgs e)
        {
            SetSettingsSection(SettingsSection.Themes);
        }

        internal enum SettingsSection { General, Themes, About }

        internal void SetSettingsSection(bool showAbout)
        {
            SetSettingsSection(showAbout ? SettingsSection.About : SettingsSection.General);
        }

        internal void SetSettingsSection(SettingsSection section)
        {
            if (!Enum.IsDefined(typeof(SettingsSection), section)) throw new ArgumentOutOfRangeException(nameof(section));
            var showAbout = section == SettingsSection.About;
            var showThemes = section == SettingsSection.Themes;
            GeneralSettingsPanel.Visibility = section == SettingsSection.General ? Visibility.Visible : Visibility.Collapsed;
            ThemeSettingsPanel.Visibility = showThemes ? Visibility.Visible : Visibility.Collapsed;
            AboutSettingsPanel.Visibility = showAbout ? Visibility.Visible : Visibility.Collapsed;
            GeneralSettingsTabButton.FontWeight = section == SettingsSection.General ? FontWeights.SemiBold : FontWeights.Normal;
            ThemeSettingsTabButton.FontWeight = showThemes ? FontWeights.SemiBold : FontWeights.Normal;
            AboutSettingsTabButton.FontWeight = showAbout ? FontWeights.SemiBold : FontWeights.Normal;
            GeneralSettingsTabButton.Opacity = section == SettingsSection.General ? 1d : 0.68;
            ThemeSettingsTabButton.Opacity = showThemes ? 1d : 0.68;
            AboutSettingsTabButton.Opacity = showAbout ? 1d : 0.68;
            UpdatePageNavigation();

            if (_showingSettings)
            {
                if (section == SettingsSection.General) RefreshSettingsFileStatus();
                SetStatus(showAbout
                    ? "软件介绍 · 使用说明与安全边界"
                    : showThemes ? "主题 · 即时预览，自动记住选择" : "常规设置 · 更改会自动保存在本机", "InfoBrush");
            }
        }

        internal void SetSettingsViewVisible(bool visible, SettingsSection section = SettingsSection.General)
        {
            _showingSettings = visible;
            WorkspaceGrid.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
            SettingsWorkspace.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible)
            {
                SynchronizeSettingsControls();
                SetSettingsSection(section);
            }
            else
            {
                UpdatePageNavigation();
                SetStatus(string.Empty, "SuccessBrush");
            }
        }

        private void UpdatePageNavigation()
        {
            SettingsButton.Visibility = IsThemePageOpen ? Visibility.Collapsed : Visibility.Visible;
            var settingsAction = _showingSettings ? "关闭设置，回到主界面" : "打开设置界面";
            SettingsButton.ToolTip = settingsAction;
            AutomationProperties.SetName(SettingsButton, settingsAction);
            UpdateThemeButton();
        }

        private async void CheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            await CheckForUpdatesAsync(true);
        }

        private async Task CheckForUpdatesAsync(bool userInitiated)
        {
            if (_checkingUpdates)
            {
                return;
            }

            _checkingUpdates = true;
            CheckUpdateButton.IsEnabled = false;
            if (userInitiated)
            {
                SetStatus("正在检查 GitHub 发布版本…", "InfoBrush");
                UpdateStatusText.Text = "正在读取本项目最新正式 Release…";
            }

            ReleaseUpdateResult result;
            try
            {
                result = await _updateChecker.CheckAsync(CurrentVersion, _lifetimeToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _checkingUpdates = false;
                CheckUpdateButton.IsEnabled = !_busy && !_preparingUpdate;
            }

            if (result.CheckSucceeded)
            {
                UpdateCheckSchedule.RecordSuccess(result.LatestVersion);
            }
            else
            {
                UpdateCheckSchedule.RecordFailure(result.RetryAfterUtc);
            }
            RefreshUpdateScheduleText();

            if (!result.CheckSucceeded)
            {
                var reason = string.IsNullOrWhiteSpace(result.ErrorMessage)
                    ? "暂时无法读取 GitHub 版本信息。"
                    : result.ErrorMessage;
                SettingsReleaseButton.ToolTip = reason + " 点击仍可打开 GitHub 发布页";
                UpdateStatusText.Text = reason + "\r\n核心多开功能不受影响，也可直接打开发布页。";
                if (userInitiated)
                {
                    SetStatus("检查更新失败 · 可直接打开 GitHub 发布页", "WarningBrush");
                }
                return;
            }

            if (result.IsUpdateAvailable)
            {
                if (_preparedUpdate != null && !string.Equals(_preparedUpdate.Version,
                        result.LatestVersion, StringComparison.Ordinal))
                {
                    _preparedUpdate = null;
                }
                _availableUpdate = result;
                SettingsReleaseButton.Content = "发现 V" + result.LatestVersion + " ↗";
                SettingsReleaseButton.SetResourceReference(ForegroundProperty, "SuccessBrush");
                SettingsReleaseButton.ToolTip = "发现新版本；可在设置中一键更新或查看 GitHub 发布页";
                var mode = _applicationUpdater.DetectCurrentMode();
                if (result.CanInstallUpdate && mode != ApplicationInstallMode.Unknown)
                {
                    UpdateNowButton.Content = HasPreparedUpdate(result.LatestVersion)
                        ? "安装 V" + result.LatestVersion
                        : "一键更新 V" + result.LatestVersion;
                    UpdateNowButton.Visibility = Visibility.Visible;
                    UpdateNowButton.IsEnabled = !_busy && !_installingUpdate && !_preparingUpdate;
                    UpdateStatusText.Text = HasPreparedUpdate(result.LatestVersion)
                        ? "更新包已下载并完成多重 SHA-256 校验 · 等待确认安装"
                        : result.HasGitHubAssetDigests
                            ? "静态清单与 GitHub 摘要已核对 · 点击后执行多重 SHA-256 校验"
                            : result.HasReleaseManifestHashes
                                ? "已读取免 API 静态更新清单 · 点击后执行多重 SHA-256 校验"
                                : "已确认固定 Release 附件 · 点击后按 SHA256SUMS.txt 校验再覆盖";
                    SetStatus("发现新版本 V" + result.LatestVersion + " · 可一键更新", "InfoBrush");
                    if (UserPreferences.LoadAutoDownloadUpdates() &&
                        !HasPreparedUpdate(result.LatestVersion))
                    {
                        await TryPrepareUpdateAutomaticallyAsync();
                    }
                }
                else
                {
                    UpdateNowButton.Visibility = Visibility.Collapsed;
                    UpdateStatusText.Text = mode == ApplicationInstallMode.Unknown
                        ? "当前是未标记的开发目录，只允许从发布页手动更新"
                        : (result.OneClickUpdateError ?? "该 Release 缺少一键更新所需附件");
                    SetStatus("发现新版本 V" + result.LatestVersion + " · 请打开发布页更新", "WarningBrush");
                }
            }
            else
            {
                _availableUpdate = null;
                _preparedUpdate = null;
                UpdateNowButton.Visibility = Visibility.Collapsed;
                UpdateProgressBar.Visibility = Visibility.Collapsed;
                SettingsReleaseButton.Content = "发布版本 ↗";
                SettingsReleaseButton.SetResourceReference(ForegroundProperty, "AccentBrush");
                SettingsReleaseButton.ToolTip = "当前已是最新版；点击查看 GitHub 发布页";
                UpdateStatusText.Text = "当前已是最新版 V" + CurrentVersion;
                if (userInitiated)
                {
                    SetStatus("当前已是最新版 V" + CurrentVersion, "SuccessBrush");
                }
            }
        }

        private bool HasPreparedUpdate(string version)
        {
            return _preparedUpdate != null &&
                   string.Equals(_preparedUpdate.Version, version, StringComparison.Ordinal) &&
                   !string.IsNullOrWhiteSpace(_preparedUpdate.PackagePath) &&
                   File.Exists(_preparedUpdate.PackagePath);
        }

        private async Task TryPrepareUpdateAutomaticallyAsync()
        {
            try
            {
                await PrepareUpdatePackageAsync();
                SetStatus("V" + _availableUpdate.LatestVersion +
                          " 已下载并完成校验 · 请确认安装", "SuccessBrush");
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                UpdateProgressBar.Visibility = Visibility.Collapsed;
                UpdateStatusText.Text = "已发现新版本，但自动下载未完成：" + ex.Message;
                SetStatus("发现新版本 · 自动下载暂未完成，可手动重试", "WarningBrush");
            }
        }

        private async Task<PreparedUpdatePackage> PrepareUpdatePackageAsync()
        {
            if (_availableUpdate == null || !_availableUpdate.CanInstallUpdate)
            {
                throw new InvalidOperationException("当前没有可安全下载的一键更新版本。");
            }
            if (HasPreparedUpdate(_availableUpdate.LatestVersion))
            {
                return _preparedUpdate;
            }
            if (_preparingUpdate)
            {
                throw new InvalidOperationException("更新包正在下载和校验，请稍候。");
            }

            var release = _availableUpdate;
            _preparingUpdate = true;
            CheckUpdateButton.IsEnabled = false;
            UpdateNowButton.IsEnabled = false;
            AutoDownloadUpdatesCheckBox.IsEnabled = false;
            UpdateProgressBar.Value = 0;
            UpdateProgressBar.Visibility = Visibility.Visible;
            UpdateStatusText.Text = "正在建立安全下载…";
            try
            {
                var progress = new Progress<UpdateProgressInfo>(info =>
                {
                    if (_lifetimeToken.IsCancellationRequested) return;
                    UpdateStatusText.Text = info.Message +
                                            (info.TotalBytes > 0
                                                ? " · " + info.Percentage + "%"
                                                : string.Empty);
                    UpdateProgressBar.Value = info.Percentage;
                });
                var package = await _applicationUpdater.DownloadAndVerifyAsync(
                    release, progress, _lifetimeToken);
                if (_availableUpdate == null || !string.Equals(release.LatestVersion,
                        _availableUpdate.LatestVersion, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("版本信息已变化，请重新检查更新。");
                }

                _preparedUpdate = package;
                UpdateProgressBar.Value = 100;
                UpdateStatusText.Text = "更新包已下载并完成多重 SHA-256 校验 · 安装前仍需确认";
                UpdateNowButton.Content = "安装 V" + release.LatestVersion;
                return package;
            }
            finally
            {
                _preparingUpdate = false;
                CheckUpdateButton.IsEnabled = !_busy && !_checkingUpdates;
                AutoDownloadUpdatesCheckBox.IsEnabled = !_busy;
                UpdateNowButton.IsEnabled = !_busy && !_installingUpdate &&
                                            _availableUpdate != null &&
                                            _availableUpdate.CanInstallUpdate;
            }
        }

        private async void UpdateNowButton_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _installingUpdate || _preparingUpdate || _availableUpdate == null ||
                !_availableUpdate.CanInstallUpdate)
            {
                return;
            }

            var mode = _applicationUpdater.DetectCurrentMode();
            if (mode == ApplicationInstallMode.Unknown)
            {
                ThemedDialogService.Show(this, "不能自动覆盖当前目录",
                    "当前程序目录不是经过标记验证的安装版或绿色版。\r\n\r\n" +
                    "为避免覆盖源码或其他文件，本次只能打开 GitHub Release 手动更新。", true);
                return;
            }

            var description = mode == ApplicationInstallMode.Installed ? "安装版" : "绿色免安装版";
            var verification = _availableUpdate.HasGitHubAssetDigests
                ? "GitHub 摘要 + 静态清单 + SHA256SUMS.txt + 下载文件必须一致"
                : _availableUpdate.HasReleaseManifestHashes
                    ? "静态更新清单 + SHA256SUMS.txt + 下载文件必须一致"
                    : "固定 GitHub Release 地址 + SHA256SUMS.txt + 下载文件必须一致";
            var alreadyPrepared = HasPreparedUpdate(_availableUpdate.LatestVersion);
            var confirmed = ThemedDialogService.Confirm(this, "确认一键更新",
                "将把当前" + description + "从 V" + CurrentVersion + " 更新到 V" +
                _availableUpdate.LatestVersion + "。\r\n\r\n" +
                "下载来源：本项目 GitHub Release\r\n" +
                (alreadyPrepared
                    ? "更新包状态：已下载并完成多重 SHA-256 校验\r\n"
                    : string.Empty) +
                "安装包大小：" + FormatBytes(_availableUpdate.SetupAsset.Size) + "\r\n" +
                "安全校验：" + verification + "\r\n" +
                "本地数据：data 中的设置、主题、诊断和恢复日志全部保留\r\n\r\n" +
                "校验通过后助手会关闭，由独立安装程序覆盖并重新启动。现在继续吗？",
                "确认更新");
            if (!confirmed)
            {
                SetStatus(alreadyPrepared
                    ? "已取消安装 · 经过校验的更新包仍保留在本机"
                    : "已取消更新 · 未下载或执行任何文件", "InfoBrush");
                return;
            }

            _installingUpdate = true;
            SetBusy(true);
            SetStatus(alreadyPrepared
                ? "正在启动经过校验的 V" + _availableUpdate.LatestVersion + " 更新包…"
                : "正在下载 V" + _availableUpdate.LatestVersion + " 正式安装包…", "InfoBrush");
            try
            {
                var package = await PrepareUpdatePackageAsync();
                UpdateProgressBar.Value = 100;
                UpdateStatusText.Text = _availableUpdate.HasGitHubAssetDigests
                    ? "多重 SHA-256 校验通过 · 正在交给独立更新程序"
                    : _availableUpdate.HasReleaseManifestHashes
                        ? "静态清单与本机文件校验通过 · 正在启动更新"
                        : "Release 校验文件与安装包 SHA-256 校验通过 · 正在启动更新";
                SetStatus("更新包校验通过 · 正在安全切换版本", "SuccessBrush");
                _applicationUpdater.LaunchVerifiedInstaller(package, CurrentVersion,
                    ThemeManager.CommandLineName);
                Application.Current.Shutdown(0);
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _installingUpdate = false;
                SetBusy(false);
                UpdateProgressBar.Visibility = Visibility.Collapsed;
                UpdateStatusText.Text = "更新已停止；未执行未通过校验的文件";
                SetStatus("一键更新未完成 · 当前版本保持不变", "WarningBrush");
                ThemedDialogService.Show(this, "更新提示",
                    "没有执行更新安装包。\r\n\r\n" + ex.Message +
                    "\r\n\r\n你仍可打开 GitHub 发布页手动下载并核对 SHA-256。", true);
            }
        }

        private void RefreshSettingsFileStatus()
        {
            SettingsFileStatusText.Text = "设置文件 · " + UserPreferences.GetSettingsFileStatus();
        }

        private void OpenDataDirectoryButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ApplicationStorage.EnsureReady();
                Process.Start(new ProcessStartInfo
                {
                    FileName = ApplicationStorage.DataDirectory,
                    UseShellExecute = true
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is System.ComponentModel.Win32Exception || ex is System.Security.SecurityException)
            {
                SetStatus("无法打开数据目录，请检查程序目录权限。", "WarningBrush");
            }
            RefreshSettingsFileStatus();
        }

        private void DiagnosticsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var report = _diagnostics.CreateReport(AppDomain.CurrentDomain.BaseDirectory,
                    _qq, _weChat, _weCom, _instanceManager);
                SetStatus("本地诊断报告已生成", "SuccessBrush");
                if (ThemedDialogService.Confirm(this, "诊断完成",
                        "诊断报告已保存在程序目录：\r\n" + report +
                        "\r\n\r\n报告不会自动上传。现在打开所在文件夹吗？",
                        "打开文件夹"))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = "/select,\"" + report + "\"",
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                SetStatus("无法写入本地诊断报告", "WarningBrush");
                ThemedDialogService.Show(this, "诊断提示",
                    "无法在程序目录的 data\\diagnostics 文件夹中创建报告：\r\n" + ex.Message,
                    true);
            }
        }

        private void ReleaseButton_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _availableUpdate != null &&
                           !string.IsNullOrWhiteSpace(_availableUpdate.ReleasePageUrl)
                    ? _availableUpdate.ReleasePageUrl
                    : ReleaseUpdateChecker.ReleasesUrl,
                UseShellExecute = true
            });
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024d).ToString("0.0") + " KB";
            return (bytes / 1024d / 1024d).ToString("0.0") + " MB";
        }

        private void SetStatus(string message, string resourceKey)
        {
            FooterStatus.Text = message;
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, resourceKey);
        }
    }
}
