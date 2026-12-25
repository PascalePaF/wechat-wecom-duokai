using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    public partial class MainWindow
    {
        private SettingsSnapshot _launchSnapshot;
        private Func<IAssistantTray> _createTray;
        private IAssistantTray _tray;
        private bool _loadedOnce, _ready, _exiting, _draining;
        private WindowState _restoreState = WindowState.Normal;
        private readonly Queue<AppKind> _requests = new();
        private Task _clientOperation = Task.CompletedTask;
        private static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        private static string Executable => typeof(Program).Assembly.Location;

        // Only the real entry point opts in. Design previews never start clients or create a tray icon.
        internal void ConfigureStartup(string[] args, Func<IAssistantTray> factory, bool recovered = false)
        {
            if (_createTray != null) return;
            _createTray = factory;
            if (_launchSnapshot?.Launch.Tray == true && !TryCreateTray())
            {
                _initializingSettings = true;
                try { TrayCheckBox.IsChecked = false; }
                finally { _initializingSettings = false; }
            }
            foreach (var kind in LaunchPlan.Select(args, _launchSnapshot, recovered)) Enqueue(kind);
        }

        private bool TryCreateTray()
        {
            try
            {
                _tray ??= _createTray();
                if (_tray != null) return true;
            }
            catch (Exception) { }
            SetStatus("无法创建托盘图标，窗口保持打开", "WarningBrush");
            return false;
        }

        private void RemoveTray()
        {
            _tray?.Dispose();
            _tray = null;
        }

        private void ReadLaunchSettings(SettingsSnapshot settings)
        {
            _launchSnapshot = settings;
            var options = settings.Launch;
            if (_createTray != null)
            {
                if (options.Tray && _tray == null) TryCreateTray();
                if (!options.Tray && _tray != null)
                {
                    if (_loadedOnce && !IsVisible) RestoreAssistant();
                    RemoveTray();
                }
            }
            TrayCheckBox.IsChecked = _createTray == null ? options.Tray : _tray != null;
            AutoFillCheckBox.IsChecked = options.AutoFill;
            FillQQCheckBox.IsChecked = options.QQ;
            FillWeChatCheckBox.IsChecked = options.WeChat;
            FillWeComCheckBox.IsChecked = options.WeCom;
        }

        private void ApplyLaunchAvailability(bool canChange)
        {
            TrayCheckBox.IsEnabled = AutoFillCheckBox.IsEnabled = canChange;
            var enabled = AutoFillCheckBox.IsChecked == true;
            FillQQCheckBox.IsEnabled = FillWeChatCheckBox.IsEnabled = FillWeComCheckBox.IsEnabled = canChange && enabled;
            var selected = FillQQCheckBox.IsChecked == true || FillWeChatCheckBox.IsChecked == true ||
                           FillWeComCheckBox.IsChecked == true;
            LaunchHint.Text = _loadingTargetCount || _invalidSavedCount ? "请先检查主界面的目标数量" :
                enabled && !selected ? "请选择要补开的应用" : $"仅在助手启动时执行一次，每项补至 {_targetCount} 个";
            if (LaunchSettingsPanel.Visibility == Visibility.Visible)
                RefreshShortcutButtons();
        }

        private void LaunchSettingsTabButton_Click(object sender, RoutedEventArgs e) =>
            SetSettingsSection(SettingsSection.Launch);

        private void LaunchPreference_Changed(object sender, RoutedEventArgs e)
        {
            if (_initializingSettings || !(sender is CheckBox toggle)) return;
            var next = new LaunchPreferences(TrayCheckBox.IsChecked == true, AutoFillCheckBox.IsChecked == true,
                FillQQCheckBox.IsChecked == true, FillWeChatCheckBox.IsChecked == true, FillWeComCheckBox.IsChecked == true);
            if (toggle == TrayCheckBox && next.Tray && _createTray != null && !TryCreateTray())
            {
                _initializingSettings = true;
                try { TrayCheckBox.IsChecked = false; }
                finally { _initializingSettings = false; }
                return;
            }
            if (TrySaveSetting(() => UserPreferences.SaveLaunchPreferences(next), toggle))
            {
                if (!next.Tray) RemoveTray();
                SetStatus(next.AutoFill && !next.HasSelection ? "请选择要补开的应用" : "设置已保存", "SuccessBrush");
            }
            else if (TrayCheckBox.IsChecked != true) RemoveTray();
            ApplySettingsAvailability();
        }

        private void RefreshShortcutButtons()
        {
            foreach (var kind in new[] { AppKind.QQ, AppKind.WeChat, AppKind.WeCom })
            {
                var button = kind == AppKind.QQ ? QQShortcutButton :
                    kind == AppKind.WeChat ? WeChatShortcutButton : WeComShortcutButton;
                var link = LaunchPlan.Link(kind);
                var state = _createTray == null ? LinkState.Absent : link.Inspect(Desktop, Executable);
                button.Tag = state;
                button.IsEnabled = !_busy && state != LinkState.Conflict;
                button.Content = state == LinkState.Owned ? "移除" : state == LinkState.Conflict ? "已占用" : "创建";
                button.ToolTip = state == LinkState.Conflict ? "桌面位置不可用或已有同名文件" :
                    button.Content + "补开" + link.Label + "的桌面快捷方式";
                AutomationProperties.SetName(button, (string)button.ToolTip);
            }
        }

        private void Shortcut_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _createTray == null || !(sender is Button button)) return;
            var kind = button == QQShortcutButton ? AppKind.QQ :
                button == WeChatShortcutButton ? AppKind.WeChat : AppKind.WeCom;
            var link = LaunchPlan.Link(kind);
            try
            {
                var remove = Equals(button.Tag, LinkState.Owned);
                if (!remove) link.Create(Desktop, Executable, ClientFor(kind)?.ExecutablePath);
                else if (!link.RemoveOwned(Desktop, Executable))
                {
                    SetStatus("快捷方式已变化，已刷新状态", "InfoBrush");
                    return;
                }
                SetStatus("已" + (remove ? "移除" : "创建") + link.Label + "桌面快捷方式", "SuccessBrush");
            }
            catch (Exception) { SetStatus("操作失败，请检查桌面位置和写入权限", "WarningBrush"); }
            finally { RefreshShortcutButtons(); }
        }

        private void HideToTray()
        {
            if (_tray == null || _exiting) return;
            CommitTargetCount();
            Hide();
            _refreshTimer.Stop();
        }

        private async void OnWindowStateChanged(object sender, EventArgs args)
        {
            if (WindowState != WindowState.Minimized) _restoreState = WindowState;
            if (_loadedOnce && WindowState == WindowState.Minimized && _tray != null)
            {
                HideToTray();
                return;
            }
            _refreshTimer.Interval = TimeSpan.FromSeconds(WindowState == WindowState.Minimized ? 12 : 2);
            if (WindowState != WindowState.Minimized && _refreshTimer.IsEnabled) await RefreshClientStatusAsync();
        }

        internal async void RestoreAssistant()
        {
            if (_exiting || _lifetimeToken.IsCancellationRequested) return;
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = _restoreState;
            Activate();
            if (_ready && !_refreshTimer.IsEnabled)
            {
                _refreshTimer.Interval = TimeSpan.FromSeconds(2);
                _refreshTimer.Start();
                await RefreshClientStatusAsync();
                if (!_lifetimeToken.IsCancellationRequested) await RefreshPendingExitAsync();
            }
        }

        internal void RestoreLaunchSettings()
        {
            RestoreAssistant();
            if (!_exiting) SetSettingsViewVisible(true, SettingsSection.Launch);
        }

        private void OnWindowClosing(object sender, CancelEventArgs args)
        {
            CommitTargetCount();
            if (_exiting || _installingUpdate || Dispatcher.HasShutdownStarted) return;
            if (_tray != null)
            {
                args.Cancel = true;
                HideToTray();
            }
            else if (!_clientOperation.IsCompleted)
            {
                // Let the command's cancellation and cleanup finish outside WPF's Closing callback.
                args.Cancel = true;
                Dispatcher.BeginInvoke(new Action(RequestExit));
            }
        }

        internal void AllowShutdown() => _exiting = true;

        internal async void RequestExit()
        {
            if (_exiting || _lifetimeToken.IsCancellationRequested) return;
            _exiting = true;
            _requests.Clear();
            _lifetime.Cancel();
            try { await _clientOperation; }
            catch (Exception) { /* The command handler reports launch errors while the window is active. */ }
            if (!Dispatcher.HasShutdownStarted) Close();
        }

        private void Enqueue(AppKind kind)
        {
            if (_activeKind != kind && !_requests.Contains(kind)) _requests.Enqueue(kind);
        }

        internal void RequestFill(AppKind kind)
        {
            if (_exiting || _installingUpdate || _lifetimeToken.IsCancellationRequested) return;
            if (_settingsUnavailable || _loadingTargetCount || _invalidSavedCount)
            {
                RestoreAssistant();
                SetStatus("请先检查目标数量和设置文件", "WarningBrush");
                return;
            }
            Enqueue(kind);
            DrainRequests();
        }

        private async void DrainRequests()
        {
            if (!_ready || _draining || _busy || _exiting || _lifetimeToken.IsCancellationRequested || _installingUpdate || _requests.Count == 0) return;
            _draining = true;
            var failures = new List<string>();
            try
            {
                while (_requests.Count > 0 && !_busy && !_installingUpdate && !_lifetimeToken.IsCancellationRequested)
                {
                    var kind = _requests.Dequeue();
                    if (!await StartOrRestoreAsync(kind, true)) failures.Add(DisplayName(kind));
                }
                if (IsVisible && !_lifetimeToken.IsCancellationRequested) await RefreshClientStatusAsync();
                if (failures.Count > 0 && !_lifetimeToken.IsCancellationRequested)
                {
                    var message = string.Join("、", failures) + "未完成补开，请检查客户端状态";
                    SetStatus(message, "WarningBrush");
                    if (!IsVisible) _tray?.Notify(message);
                }
            }
            finally
            {
                _draining = false;
                if (_requests.Count != 0 && !_exiting && !_lifetimeToken.IsCancellationRequested)
                    _ = Dispatcher.BeginInvoke(new Action(DrainRequests));
            }
        }
    }
}
