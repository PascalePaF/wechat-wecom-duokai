using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using WechatDuokai.Presentation;
using WechatDuokai.Update;

namespace WechatDuokai.Installer
{
    public partial class InstallWindow : Window
    {
        private string _selectedInstallDirectory;
        private InstallResult _installedResult;
        private bool _installCompleted;
        private readonly UpdatePlan _updatePlan;
        private readonly string _updatePlanPath;
        private bool _autoUpdateRunning;
        private bool _writing;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_writing) e.Cancel = true;
        }

        // Shortcut creation uses the Windows shell. Keep it on an STA without blocking the dispatcher.
        internal static Task<T> RunInstallerAsync<T>(Func<T> work)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new System.Threading.Thread(() =>
            {
                try { result.TrySetResult(work()); }
                catch (Exception error) { result.TrySetException(error); }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            return result.Task;
        }

        public InstallWindow()
        {
            InitializeComponent();
            ApplyProductIdentity();
            _selectedInstallDirectory = InstallerEngine.SuggestedInstallDirectory;
            InstallPathText.Text = _selectedInstallDirectory;
            UpdateThemeButton();
        }

        internal InstallWindow(UpdatePlan updatePlan, string updatePlanPath)
        {
            _updatePlan = updatePlan ?? throw new ArgumentNullException(nameof(updatePlan));
            _updatePlanPath = Path.GetFullPath(updatePlanPath);
            InitializeComponent();
            ApplyProductIdentity();
            _selectedInstallDirectory = _updatePlan.TargetDirectory;
            InstallPathText.Text = _selectedInstallDirectory;
            ConfigureAutoUpdatePresentation();
            UpdateThemeButton();
            Loaded += async (sender, args) => await BeginAutoUpdateAsync();
        }

        private void ApplyProductIdentity()
        {
            Title = ProductIdentity.Name + " V" + InstallerEngine.Version + " 安装程序";
            VersionText.Text = "V" + InstallerEngine.Version;
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            WindowChromeHelper.FitToScreen(this);
            WindowChromeHelper.Apply(this);
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = ThemedPathPicker.SelectFolder(this,
                "选择微窗助手安装位置", FindNearestExistingDirectory(_selectedInstallDirectory));
            if (string.IsNullOrWhiteSpace(selected)) return;
            _selectedInstallDirectory = Path.GetFullPath(selected);
            InstallPathText.Text = _selectedInstallDirectory;
            if (InstallerEngine.ValidateInstallTarget(_selectedInstallDirectory, out var error))
            {
                SetStatus("安装位置已选择", "SuccessBrush");
            }
            else
            {
                SetStatus(error, "WarningBrush");
            }
        }

        private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
        {
            if (_updatePlan != null)
            {
                return;
            }

            if (_installCompleted)
            {
                if (InstallFlowPolicy.CanLaunch(_installCompleted, true))
                {
                    LaunchInstalledApplication();
                }
                return;
            }

            if (!InstallerEngine.ValidateInstallTarget(_selectedInstallDirectory, out var validationError))
            {
                SetStatus(validationError, "WarningBrush");
                ThemedDialogService.Show(this, "请选择其他文件夹", validationError, true);
                return;
            }

            var folder = _selectedInstallDirectory;
            var desktop = DesktopShortcutCheckBox.IsChecked == true;
            if (_writing) return;
            _writing = true;
            SetInteractiveState(false);
            try
            {
                var running = await Task.Run(() => InstallerEngine.FindRunningApplications(folder));
                if (running.Count > 0)
                {
                    var closeChoice = ThemedDialogService.Confirm(this,
                        "需要关闭正在运行的助手",
                        "关闭当前运行的微窗助手并继续安装？",
                        "关闭并安装");
                    if (!closeChoice)
                    {
                        SetStatus("安装已暂停", "WarningBrush");
                        return;
                    }

                    var remaining = await Task.Run(() => InstallerEngine.CloseRunningApplications(folder, running, false));
                    if (remaining.Count > 0)
                    {
                        var forceChoice = ThemedDialogService.Confirm(this,
                            "助手仍在运行",
                            "助手未响应，强制关闭后继续安装？",
                            "强制关闭助手", true);
                        if (!forceChoice)
                        {
                            SetStatus("安装已暂停；请退出助手后重试", "WarningBrush");
                            return;
                        }

                        remaining = await Task.Run(() => InstallerEngine.CloseRunningApplications(folder, remaining, true));
                        if (remaining.Count > 0)
                        {
                            SetStatus("无法关闭正在运行的助手，未覆盖文件", "DangerBrush");
                            ThemedDialogService.Show(this, "无法继续安装",
                                "仍有助手进程占用安装文件。请手动退出后重试。", true);
                            return;
                        }
                    }
                }

                SetStatus("正在写入程序文件和快捷方式…", "AccentBrush");
                Mouse.OverrideCursor = Cursors.Wait;
                _installedResult = await RunInstallerAsync(() => InstallerEngine.Install(folder, desktop));
                EnterCompletedState();
            }
            catch (Exception ex)
            {
                SetStatus("安装失败", "DangerBrush");
                ThemedDialogService.Show(this, "安装失败", ex.Message, true);
                SetInteractiveState(true);
            }
            finally
            {
                _writing = false;
                if (!_installCompleted) SetInteractiveState(true);
                Mouse.OverrideCursor = null;
            }
        }

        private void EnterCompletedState()
        {
            _installCompleted = true;
            CompletionPanel.Visibility = Visibility.Visible;
            InterfaceMotion.Reveal(CompletionPanel);
            BrowseButton.IsEnabled = false;
            DesktopShortcutCheckBox.Visibility = Visibility.Collapsed;
            LocationHint.Visibility = Visibility.Collapsed;
            PrimaryButton.IsEnabled = true;
            SecondaryButton.IsEnabled = true;
            PrimaryButton.Content = "确认并启动";
            SecondaryButton.Content = "稍后启动";
            SetStatus("安装完成", "SuccessBrush");
            PrimaryButton.Focus();
        }

        private void ConfigureAutoUpdatePresentation()
        {
            Title = "微窗助手 V" + _updatePlan.TargetVersion + " 更新程序";
            HeaderTitle.Text = "更新微窗助手";
            HeaderSubtitle.Text = "正在安装新版本";
            VersionText.Text = "V" + _updatePlan.TargetVersion;
            LocationTitle.Text = "当前程序位置";
            LocationSubtitle.Text = "更新位置";
            LocationHint.Text = "更新时保留设置和本地数据。";
            System.Windows.Controls.Grid.SetColumnSpan(InstallPathText, 2);
            BrowseButton.Visibility = Visibility.Collapsed;
            DesktopShortcutCheckBox.Visibility = Visibility.Collapsed;
            CompletionTitle.Text = "更新完成，正在重新启动";
            CompletionSubtitle.Text = "设置、主题、诊断和恢复日志均已保留。";
            PrimaryButton.Visibility = Visibility.Collapsed;
            SecondaryButton.Content = "取消";
            SetStatus("准备验证更新计划", "AccentBrush");
        }

        private async Task BeginAutoUpdateAsync()
        {
            if (_autoUpdateRunning)
            {
                return;
            }

            _autoUpdateRunning = true;
            _writing = true;
            SetInteractiveState(false);
            PrimaryButton.Visibility = Visibility.Collapsed;
            SetStatus("正在关闭旧版本…", "AccentBrush");
            Mouse.OverrideCursor = Cursors.Wait;
            await Task.Delay(120);
            try
            {
                _installedResult = await RunInstallerAsync(() => InstallerEngine.ApplyVerifiedUpdate(_updatePlan, _updatePlanPath));
                _installCompleted = true;
                CompletionPanel.Visibility = Visibility.Visible;
                SetStatus("更新完成 · 即将重新启动 V" + _updatePlan.TargetVersion, "SuccessBrush");
                await Task.Delay(650);
                _writing = false;
                LaunchInstalledApplication();
            }
            catch (Exception ex)
            {
                SetStatus("更新失败", "DangerBrush");
                ThemedDialogService.Show(this, "更新失败", ex.Message, true);
                SecondaryButton.Content = "关闭";
                SecondaryButton.IsEnabled = true;
            }
            finally
            {
                _writing = false;
                _autoUpdateRunning = false;
                Mouse.OverrideCursor = null;
            }
        }

        private void LaunchInstalledApplication()
        {
            try
            {
                if (_installedResult == null || !File.Exists(_installedResult.ExecutablePath))
                {
                    throw new FileNotFoundException("安装后的应用文件不存在。");
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = _installedResult.ExecutablePath,
                    Arguments = _updatePlan == null ? string.Empty : AssistantIntegration.AfterUpdate,
                    WorkingDirectory = _installedResult.InstallDirectory,
                    UseShellExecute = true
                });
                Close();
            }
            catch (Exception ex)
            {
                SetStatus("启动失败", "WarningBrush");
                ThemedDialogService.Show(this, "启动提示",
                    (_updatePlan == null ? "安装" : "更新") +
                    "已经完成，但启动应用失败：\r\n" + ex.Message, true);
            }
        }

        private void SecondaryButton_Click(object sender, RoutedEventArgs e)
        {
            if (_autoUpdateRunning)
            {
                return;
            }
            Close();
        }

        private void SetInteractiveState(bool enabled)
        {
            PrimaryButton.IsEnabled = enabled;
            BrowseButton.IsEnabled = enabled;
            DesktopShortcutCheckBox.IsEnabled = enabled;
            SecondaryButton.IsEnabled = enabled;
        }

        private void SetStatus(string text, string resourceKey)
        {
            StatusText.Text = text;
            StatusText.SetResourceReference(ForegroundProperty, resourceKey);
            StatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, resourceKey);
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Toggle(false);
            UpdateThemeButton();
            WindowChromeHelper.Apply(this);
        }

        private void UpdateThemeButton()
        {
            var dark = ThemeManager.IsDark;
            ThemeGlyph.Text = dark ? "\uE706" : "\uE708";
            ThemeLabel.Text = dark ? "日间" : "夜间";
        }

        private static string FindNearestExistingDirectory(string path)
        {
            try
            {
                var directory = new DirectoryInfo(Path.GetFullPath(path));
                while (directory != null && !directory.Exists)
                {
                    directory = directory.Parent;
                }
                return directory?.FullName ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
            catch (Exception)
            {
                return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
        }

    }
}
