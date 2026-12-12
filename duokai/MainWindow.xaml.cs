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
        private readonly ClientRow[] _rows;
        private AppKind? _activeKind;
        private string _operation;
        private readonly DispatcherTimer _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        private AppDefinition _pendingExit;
        private bool _recheckingExit;
        private bool _loadingTargetCount = true;
        private int _targetCount;
        private bool _countDirty;
        private bool _settingsUnavailable;
        private bool _deferredStartup;
        private bool _settingsWritable = true;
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
            Title = ProductIdentity.Name;
            _rows = new[]
            {
                new ClientRow(AppKind.QQ, "QQ", QQStatus, QQDot, QQButton, QQExitButton),
                new ClientRow(AppKind.WeChat, "微信", WeChatStatus, WeChatDot, WeChatButton, WeChatExitButton),
                new ClientRow(AppKind.WeCom, "企业微信", WeComStatus, WeComDot, WeComButton, WeComExitButton)
            };
            _statusTimer.Tick += (sender, args) =>
            {
                _statusTimer.Stop();
                FooterStatus.Text = string.Empty;
            };
            SettingsVersionText.Text = "V" + CurrentVersion;
            DataObject.AddPastingHandler(TargetCountBox, TargetCountBox_OnPaste);
            SynchronizeSettingsControls();
            _initializingSettings = false;
            SetBusy(true);

            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            _refreshTimer.Tick += async (sender, args) =>
            {
                if (_settingsUnavailable || (!_settingsWritable && _showingSettings))
                    SynchronizeSettingsControls();
                RefreshClientStatus();
                await RefreshPendingExitAsync();
            };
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
                if (_settingsUnavailable || (_showingSettings && GeneralSettingsPanel.Visibility == Visibility.Visible))
                    SynchronizeSettingsControls();
                if (ThemeManager.RefreshSystemTheme())
                {
                    UpdateThemeButton();
                    WindowChromeHelper.Apply(this);
                }
            };
            Closed += (sender, args) =>
            {
                _statusTimer.Stop();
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

        private ClientReading ReadClient(AppDefinition application)
        {
            if (application == null || !application.IsAvailable) return default;
            try
            {
                var count = _instanceManager.GetInstanceCount(application);
                return new ClientReading(count, count == 0 ? _instanceManager.GetKnownBackgroundProcessCount(application) : 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.GetType().Name);
                return new ClientReading(-1);
            }
        }

        private void RefreshClientStatus() =>
            PresentCounts(ReadClient(_qq), ReadClient(_weChat), ReadClient(_weCom));

        internal void PresentCounts(ClientReading qq, ClientReading weChat, ClientReading weCom)
        {
            _rows[0].SetReading(qq);
            _rows[1].SetReading(weChat);
            _rows[2].SetReading(weCom);
            RefreshActions();

            SetCounter(FooterQQCount, qq.CountText);
            SetCounter(FooterWeChatCount, weChat.CountText);
            SetCounter(FooterWeComCount, weCom.CountText);
            SetCounter(FooterTotal, qq.Unknown || weChat.Unknown || weCom.Unknown
                ? "—" : (qq.Windows + weChat.Windows + weCom.Windows).ToString());
            AutomationProperties.SetName(FooterQQCountLine, $"当前 QQ 窗口 {qq.CountText} 个");
            AutomationProperties.SetName(FooterWeChatCountLine, $"当前微信窗口 {weChat.CountText} 个");
            AutomationProperties.SetName(FooterWeComCountLine, $"当前企业微信窗口 {weCom.CountText} 个");
            UpdateCounterLabel();
        }

        private static void SetCounter(TextBlock counter, string value)
        {
            if (counter.Text == value) return;
            counter.Text = value;
            InterfaceMotion.Nudge(counter, 3);
        }

        private void CounterButton_Click(object sender, RoutedEventArgs e)
        {
            var split = FooterCountsPanel.Visibility != Visibility.Visible;
            FooterTotalLine.Visibility = split ? Visibility.Collapsed : Visibility.Visible;
            FooterCountsPanel.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
            UpdateCounterLabel();
            InterfaceMotion.Reveal(CounterButton);
        }

        private void UpdateCounterLabel()
        {
            var split = FooterCountsPanel.Visibility == Visibility.Visible;
            var label = split
                ? $"QQ {FooterQQCount.Text} 个，微信 {FooterWeChatCount.Text} 个，企业微信 {FooterWeComCount.Text} 个"
                : FooterTotal.Text == "—" ? "正在读取窗口数" : $"共 {FooterTotal.Text} 个窗口";
            CounterButton.ToolTip = split ? "显示窗口总数" : "按应用显示窗口数";
            AutomationProperties.SetName(CounterButton, label + "，" + CounterButton.ToolTip);
        }

        private void RefreshActions()
        {
            var canEdit = !_busy && !_loadingTargetCount;
            DecreaseButton.IsEnabled = canEdit && _targetCount > 1;
            IncreaseButton.IsEnabled = canEdit && _targetCount < 10;
            TargetCountBox.IsEnabled = canEdit;
            foreach (var row in _rows)
                row.Update(_loadingTargetCount ? 0 : _targetCount, _busy, row.Kind == _activeKind ? _operation : null);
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
            if (_busy) return;
            if (existing != null && existing.IsAvailable &&
                !ThemedDialogService.Confirm(this, expectedName + " · 程序位置", existing.ExecutablePath, "更改位置"))
                return;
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

            if (!TrySaveSetting(() => UserPreferences.SaveCustomClientPath(kind, validation.NormalizedPath))) return;
            if (_pendingExit?.Kind == kind) _pendingExit = null;
            LocateClients();
            RefreshClientStatus();
            SetStatus(expectedName + "位置已保存 · 腾讯签名有效", "SuccessBrush");
        }

        private async Task StartOrRestoreAsync(AppKind kind)
        {
            if (_busy || _loadingTargetCount) return;
            var application = ClientFor(kind);
            if (application == null || !application.IsAvailable)
            {
                LocateClients();
                application = ClientFor(kind);
            }

            if (application == null || !application.IsAvailable)
            {
                var name = DisplayName(kind);
                SetStatus("未找到" + name + "，可点击应用旁的 … 手动选择。", "WarningBrush");
                ThemedDialogService.Show(this, "未找到客户端",
                    "没有找到通过腾讯签名验证的官方客户端。\r\n\r\n" +
                    "请先安装官方版本，或点击应用旁的 … 选择程序文件。");
                return;
            }

            _activeKind = kind;
            _operation = "启动中…";
            SetBusy(true);
            try
            {
                var result = await _instanceManager.EnsureTargetCountAsync(
                    application, _targetCount,
                    message => Dispatcher.Invoke(() => SetStatus(message, "InfoBrush")),
                    _lifetimeToken);
                var added = result.AfterCount - result.BeforeCount;
                var summary = result.Success && added > 0
                    ? application.DisplayName + (result.BeforeCount > 0 ? "已补开 " : "已启动 ") + added + " 个窗口"
                    : result.Message;
                SetStatus(summary, result.Success ? "SuccessBrush" : "WarningBrush");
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
                    ex.Message, true);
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

        private async Task RefreshPendingExitAsync()
        {
            var app = _pendingExit;
            if (app == null || _busy || _recheckingExit) return;
            _recheckingExit = true;
            try
            {
                if (await _instanceManager.ConfirmExitAsync(app, _lifetimeToken) &&
                    !_lifetimeToken.IsCancellationRequested && !_busy && _pendingExit == app)
                {
                    _pendingExit = null;
                    SetStatus(app.DisplayName + "已全部退出", "SuccessBrush");
                }
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested) { }
            catch (Exception)
            {
                if (_pendingExit == app) SetStatus(app.DisplayName + "状态读取失败，请重试", "WarningBrush");
            }
            finally { _recheckingExit = false; }
        }

        private async Task ExitAllAsync(AppKind kind)
        {
            if (_busy) return;
            var application = ClientFor(kind);
            var name = DisplayName(kind);
            var reading = ReadClient(application);
            if (reading.Unknown)
            {
                SetStatus(name + "状态读取失败，请重试", "WarningBrush");
                return;
            }
            var count = reading.Windows;
            if (!reading.Running)
            {
                SetStatus("当前没有正在运行的" + name + "窗口。", "InfoBrush");
                RefreshClientStatus();
                return;
            }

            var confirmed = ThemedDialogService.Confirm(this,
                count > 0 ? "退出全部" + name + "窗口？" : "关闭" + name + "后台？",
                count > 0 ? $"将关闭 {count} 个{name}窗口和相关后台进程。"
                    : $"将关闭 {reading.Background} 个{name}后台进程。",
                "全部退出", true);
            if (!confirmed)
            {
                return;
            }

            _activeKind = kind;
            _operation = "退出中…";
            SetBusy(true);
            try
            {
                var result = await _instanceManager.ExitAllInstancesAsync(
                    application,
                    message => Dispatcher.Invoke(() => SetStatus(message, "InfoBrush")),
                    _lifetimeToken);
                _lifetimeToken.ThrowIfCancellationRequested();
                SetStatus(result.Message, result.Success ? "SuccessBrush" : "WarningBrush");
                if (!result.Success) _pendingExit = application;
            }
            catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                if (_lifetimeToken.IsCancellationRequested) return;
                SetStatus(name + "退出失败，请重试", "DangerBrush");
                Debug.WriteLine(ex.GetType().Name);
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
            if (busy) _pendingExit = null;
            if (!busy) { _activeKind = null; _operation = null; }
            RefreshActions();
            QQSelectButton.IsEnabled = !busy;
            WeChatSelectButton.IsEnabled = !busy;
            WeComSelectButton.IsEnabled = !busy;
            RetryCountButton.IsEnabled = !busy;
            DiagnosticsButton.IsEnabled = !busy;
            OpenDataDirectoryButton.IsEnabled = !busy;
            ApplySettingsAvailability();
            FollowSystemSwitch.IsEnabled = !busy;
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

        private void TargetCountBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down)
                SetTargetCount(_targetCount + (e.Key == Key.Up ? 1 : -1));
            else if (e.Key == Key.Enter)
                SetTargetCount(_targetCount);
            else return;
            e.Handled = true;
        }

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
                count < 1 || count > 10 || (count == _targetCount && !_countDirty)) return;

            var offset = count > _targetCount ? 5 : -5;
            _targetCount = count;
            RefreshActions();
            InterfaceMotion.Nudge(TargetCountBox, offset);
            SaveCount();
        }

        private void RetryCountButton_Click(object sender, RoutedEventArgs e)
        {
            if (_countDirty) SaveCount();
        }

        private void SaveCount()
        {
            bool retrying = _countDirty;
            _countDirty = !TrySaveSetting(() => UserPreferences.SaveTargetCount(_targetCount));
            CountSaveHint.Visibility = _countDirty ? Visibility.Collapsed : Visibility.Visible;
            RetryCountButton.Visibility = _countDirty ? Visibility.Visible : Visibility.Collapsed;
            if (_countDirty) SetStatus("本次使用 " + _targetCount + " 个窗口，数量未保存", "WarningBrush");
            else if (retrying) SetStatus("已保存窗口数量 " + _targetCount, "SuccessBrush");
        }

        private bool TrySaveSetting(Action save, CheckBox toggle = null)
        {
            try { save(); }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                if (toggle != null)
                {
                    _initializingSettings = true;
                    try { toggle.IsChecked = toggle.IsChecked != true; }
                    finally { _initializingSettings = false; }
                }
                RefreshSettingsFileStatus();
                SetStatus("保存失败，请检查设置文件的写入权限", "WarningBrush");
                return false;
            }
            if (_showingSettings) RefreshSettingsFileStatus();
            return true;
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
            ThemeGlyph.Text = ThemeManager.IsDark ? "\uE708" : "\uE706";
            ThemeArrow.Text = IsThemePageOpen ? "\uE70E" : "\uE70D";
            ThemeGlyph.Visibility = ThemeManager.IsHalloween ? Visibility.Collapsed : Visibility.Visible;
            ThemeLabel.Text = ThemeManager.IsHalloween ? ThemeManager.DisplayName : "主题";
            var action = IsThemePageOpen ? "关闭主题页面，回到主界面" : "打开主题页面";
            ThemeButton.ToolTip = action;
            AutomationProperties.SetName(ThemeButton, action);
        }

        internal void DeferStartupSync()
        {
            _deferredStartup = true;
            SynchronizeSettingsControls();
        }

        private void SynchronizeSettingsControls()
        {
            var wasInitializing = _initializingSettings;
            _initializingSettings = true;
            _settingsUnavailable = !UserPreferences.TryReadSettings(out var settings);
            if (!_settingsUnavailable)
            {
                if (_loadingTargetCount)
                {
                    _targetCount = settings.TargetCount;
                    TargetCountBox.Text = _targetCount.ToString();
                    _loadingTargetCount = false;
                    CountSaveHint.Text = "✓  已自动保存";
                    RefreshActions();
                }
                if (_deferredStartup)
                {
                    _deferredStartup = false;
                    var sync = Program.SynchronizeStartup(settings, Process.GetCurrentProcess().MainModule.FileName);
                    StartupSynchronizationWarning = sync != null && (!sync.Succeeded || sync.Conflict) ? sync.Message : null;
                    SetStatus(StartupSynchronizationWarning ?? "已读取设置", StartupSynchronizationWarning == null ? "SuccessBrush" : "WarningBrush");
                }
                AutoUpdateCheckBox.IsChecked = settings.AutoCheck;
                AutoDownloadUpdatesCheckBox.IsChecked = settings.AutoDownload;
                RunAtStartupCheckBox.IsChecked = settings.RunAtStartup && string.IsNullOrWhiteSpace(StartupSynchronizationWarning);
                StartMinimizedCheckBox.IsChecked = settings.StartMinimized;
                RefreshUpdateScheduleText();
            }
            else
            {
                if (_loadingTargetCount)
                {
                    TargetCountBox.Text = string.Empty;
                    CountSaveHint.Text = "正在读取设置…";
                }
                UpdateScheduleText.Text = "设置读取失败，自动检查已暂停";
            }
            RefreshSettingsFileStatus();
            SynchronizeThemePreferenceControls();
            _initializingSettings = wasInitializing;
        }

        private void SynchronizeThemePreferenceControls()
        {
            var wasInitializing = _initializingSettings;
            _initializingSettings = true;
            FollowSystemSwitch.IsChecked = ThemeManager.Preference == AppThemePreference.System;
            LightThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Light;
            DarkThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Dark;
            HalloweenThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.Halloween;
            HalloweenLightThemeRadio.IsChecked = ThemeManager.Preference == AppThemePreference.HalloweenLight;
            _initializingSettings = wasInitializing;
        }

        private void FollowSystem_Changed(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings) return;
            ApplyThemePreference(FollowSystemSwitch.IsChecked == true ? AppThemePreference.System :
                ThemeManager.IsDark ? AppThemePreference.Dark : AppThemePreference.Light);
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

            ApplyThemePreference(preference);
        }

        private void ApplyThemePreference(AppThemePreference preference)
        {
            var saved = ThemeManager.SetPreference(preference);
            SynchronizeThemePreferenceControls();
            UpdateThemeButton();
            WindowChromeHelper.Apply(this);
            SetStatus(!saved ? "主题已应用，保存失败" : preference == AppThemePreference.System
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
            if (!TrySaveSetting(() => UserPreferences.SaveAutoCheckForUpdates(enabled), AutoUpdateCheckBox)) return;
            RefreshUpdateScheduleText();
            SetStatus(enabled
                ? "已开启每日版本检查"
                : "已关闭每日检查", "SuccessBrush");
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
            if (!TrySaveSetting(() => UserPreferences.SaveAutoDownloadUpdates(enabled), AutoDownloadUpdatesCheckBox)) return;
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
            RefreshSettingsFileStatus();
            if (!UserPreferences.TryReadSettings(out var current) || !_settingsWritable)
            {
                SetRunAtStartupCheckBox(!enabled);
                RefreshSettingsFileStatus();
                SetStatus("设置文件不可写", "WarningBrush");
                return;
            }
            if (enabled &&
                _applicationUpdater.DetectCurrentMode() == ApplicationInstallMode.Unknown)
            {
                SetRunAtStartupCheckBox(UserPreferences.LoadRunAtWindowsStartup());
                SetStatus("请使用安装版或绿色版开启自启动", "WarningBrush");
                return;
            }

            var executablePath = Process.GetCurrentProcess().MainModule?.FileName;
            var result = WindowsStartupIntegration.Synchronize(enabled, executablePath,
                current.RegisteredPath);
            if (enabled && result.Conflict &&
                !string.IsNullOrWhiteSpace(result.ExistingOwnedCommand))
            {
                if (!ThemedDialogService.Confirm(this, "切换开机启动程序",
                        "另一份微窗助手已设置为开机启动。\r\n\r\n" +
                        "改用当前程序开机启动？", "确认切换"))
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

            if (!TrySaveSetting(() => UserPreferences.SaveStartupRegistration(enabled, enabled ? executablePath : null), RunAtStartupCheckBox))
            {
                if (!result.UndoIfUnchanged()) SetStatus("请核对 Windows 启动项", "WarningBrush");
                return;
            }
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
            if (!TrySaveSetting(() => UserPreferences.SaveStartMinimizedOnAutoStart(enabled), StartMinimizedCheckBox)) return;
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
                : "自动检查已关闭";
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
            GeneralSettingsTabButton.Tag = !showAbout && !showThemes ? "Selected" : null;
            ThemeSettingsTabButton.Tag = showThemes ? "Selected" : null;
            AboutSettingsTabButton.Tag = showAbout ? "Selected" : null;
            InterfaceMotion.Reveal(showAbout ? AboutSettingsPanel : showThemes ? ThemeSettingsPanel : GeneralSettingsPanel);
            UpdatePageNavigation();

            if (_showingSettings)
            {
                if (section == SettingsSection.General)
                {
                    RefreshSettingsFileStatus();
                    if (ApplicationStorage.LegacyFilesRetained)
                    {
                        SetStatus("旧配置已保留 · 详见脱敏报告", "InfoBrush");
                        return;
                    }
                }
                SetStatus(string.Empty, "InfoBrush");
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
                InterfaceMotion.Reveal(WorkspaceGrid);
                SetStatus(string.Empty, "SuccessBrush");
            }
        }

        private void UpdatePageNavigation()
        {
            if (_showingSettings) SettingsButton.SetResourceReference(BackgroundProperty, "SelectionBrush");
            else SettingsButton.ClearValue(BackgroundProperty);
            SettingsButton.SetResourceReference(ForegroundProperty, _showingSettings ? "StatusAccentBrush" : "TextBrush");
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
                UpdateStatusText.Text = "正在检查更新…";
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
                    ? "读取 GitHub 版本失败"
                    : result.ErrorMessage;
                SettingsReleaseButton.ToolTip = "打开 GitHub 发布页";
                UpdateStatusText.Text = reason;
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
                SettingsReleaseButton.Content = "发布记录 ↗";
                SettingsReleaseButton.SetResourceReference(ForegroundProperty, "SuccessBrush");
                SettingsReleaseButton.ToolTip = "发现新版本；可在设置中一键更新或查看 GitHub 发布页";
                var mode = _applicationUpdater.DetectCurrentMode();
                if (result.CanInstallUpdate && mode != ApplicationInstallMode.Unknown)
                {
                    UpdateNowButton.Content = HasPreparedUpdate(result.LatestVersion) ? "立即安装" : "一键更新";
                    UpdateNowButton.ToolTip = "更新到 V" + result.LatestVersion;
                    UpdateNowButton.Visibility = Visibility.Visible;
                    UpdateNowButton.IsEnabled = !_busy && !_installingUpdate && !_preparingUpdate;
                    UpdateStatusText.Text = HasPreparedUpdate(result.LatestVersion)
                        ? "更新包已校验 · V" + result.LatestVersion : "发现新版本 V" + result.LatestVersion;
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
                        ? "请从发布页下载新版"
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
                SettingsReleaseButton.Content = "发布记录 ↗";
                SettingsReleaseButton.SetResourceReference(ForegroundProperty, "TextBrush");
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
                UpdateStatusText.Text = "下载失败，" + ex.Message;
                SetStatus("下载失败，请重试", "WarningBrush");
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
            UpdateStatusText.Text = "正在下载更新…";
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
                UpdateStatusText.Text = "更新包已校验 · V" + release.LatestVersion;
                UpdateNowButton.Content = "立即安装";
                return package;
            }
            finally
            {
                _preparingUpdate = false;
                CheckUpdateButton.IsEnabled = !_busy && !_checkingUpdates;
                ApplySettingsAvailability();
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
                ThemedDialogService.Show(this, "手动更新", "请从 GitHub 发布页下载新版。", true);
                return;
            }

            var description = mode == ApplicationInstallMode.Installed ? "安装版" : "绿色免安装版";
            var alreadyPrepared = HasPreparedUpdate(_availableUpdate.LatestVersion);
            var confirmed = ThemedDialogService.Confirm(this, "更新微窗助手",
                description + "  V" + CurrentVersion + " → V" + _availableUpdate.LatestVersion + "\r\n" +
                (alreadyPrepared ? "安装包已校验" : "从 GitHub 下载 " + FormatBytes(_availableUpdate.SetupAsset.Size)) +
                "。更新后自动重启助手，保留本地设置。", "确认更新");
            if (!confirmed)
            {
                SetStatus("已取消更新", "InfoBrush");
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
                UpdateStatusText.Text = "校验通过，正在安装…";
                SetStatus("正在更新…", "SuccessBrush");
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
                UpdateStatusText.Text = "更新失败，请重试";
                SetStatus("更新失败", "WarningBrush");
                ThemedDialogService.Show(this, "更新失败", ex.Message, true);
            }
        }

        private void RefreshSettingsFileStatus()
        {
            var status = UserPreferences.GetSettingsFileStatus(out _settingsWritable);
            SettingsFileStatusText.Text = "设置文件 · " + status;
            SettingsFileStatusText.SetResourceReference(ForegroundProperty, _settingsWritable ? "StatusAccentBrush" : "WarningBrush");
            ApplySettingsAvailability();
        }

        private void ApplySettingsAvailability()
        {
            var canChange = !_busy && !_settingsUnavailable && _settingsWritable;
            AutoUpdateCheckBox.IsEnabled = RunAtStartupCheckBox.IsEnabled = canChange;
            AutoDownloadUpdatesCheckBox.IsEnabled = canChange && !_preparingUpdate;
            StartMinimizedCheckBox.IsEnabled = canChange && RunAtStartupCheckBox.IsChecked == true;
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
                        "\r\n\r\n打开所在文件夹？",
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
            _statusTimer.Stop();
            FooterStatus.Text = message;
            FooterStatus.SetResourceReference(ForegroundProperty, resourceKey == "SuccessBrush" ? "StatusAccentBrush" :
                resourceKey == "DangerBrush" ? "ExitHoverBrush" : resourceKey == "InfoBrush" ? "TextSecondaryBrush" : resourceKey);
            if (string.IsNullOrWhiteSpace(message)) return;
            InterfaceMotion.Reveal(FooterStatus);
            if (resourceKey == "SuccessBrush" && !_lifetimeToken.IsCancellationRequested)
                _statusTimer.Start();
        }
    }
}
