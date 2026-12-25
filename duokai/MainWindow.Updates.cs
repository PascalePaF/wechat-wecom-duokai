using System.Threading;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    public partial class MainWindow
    {
        private async void CheckUpdateButton_Click(object sender, RoutedEventArgs e)
        {
            await CheckForUpdatesAsync(true);
        }

        internal async Task CheckForUpdatesAsync(bool userInitiated)
        {
            if (_checkingUpdates || _preparingUpdate || _installingUpdate)
            {
                return;
            }

            _checkingUpdates = true;
            CheckUpdateButton.IsEnabled = false;
            _availableUpdate = null;
            UpdateNowButton.IsEnabled = false;
            UpdateNowButton.ToolTip = null;
            UpdateNowButton.Visibility = Visibility.Collapsed;
            UpdateProgressBar.Visibility = Visibility.Collapsed;
            SettingsReleaseButton.SetResourceReference(ForegroundProperty, "TextBrush");
            UpdateStatusText.Text = "正在检查更新…";
            if (userInitiated)
            {
                SetStatus("正在检查 GitHub 发布版本…", "InfoBrush");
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
                _preparedUpdate = null;
                var cached = UpdateCheckSchedule.LastKnownUpgrade(CurrentVersion);
                UpdateStatusText.Text = cached == null ? reason : "上次发现 V" + cached + " · 本次检查失败";
                UpdateStatusText.ToolTip = reason;
                if (userInitiated)
                {
                    SetStatus("检查更新失败 · 可直接打开 GitHub 发布页", "WarningBrush");
                }
                return;
            }

            UpdateStatusText.ToolTip = null;
            if (result.IsUpdateAvailable)
            {
                if (_preparedUpdate != null && (!string.Equals(_preparedUpdate.Version,
                    result.LatestVersion, StringComparison.Ordinal) || !string.Equals(_preparedUpdate.Sha256,
                    result.SetupAsset?.Sha256, StringComparison.OrdinalIgnoreCase)))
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
            if (_busy || _checkingUpdates || _installingUpdate || _preparingUpdate || _availableUpdate == null ||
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
            var approvedRelease = _availableUpdate;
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

            if (_checkingUpdates || _preparingUpdate || _availableUpdate != approvedRelease || _lifetimeToken.IsCancellationRequested)
            {
                SetStatus("版本信息已变化，请重新检查", "WarningBrush");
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
    }
}
