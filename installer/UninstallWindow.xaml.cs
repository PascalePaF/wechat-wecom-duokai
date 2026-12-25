using System;
using System.Windows;
using WechatDuokai.Presentation;

namespace WechatDuokai.Installer
{
    public partial class UninstallWindow : Window
    {
        private readonly CleanupScope _scope;
        private CleanupLocations _selected;

        public UninstallWindow()
        {
            var locations = InstallerEngine.GetCleanupLocations();
            _scope = new CleanupScope(locations, System.IO.Path.GetDirectoryName(InstallerEngine.InstallerExecutablePath));
            InitializeComponent();
            Bind(InstallOption, InstallPathText, locations.InstallDirectory, _scope.OwnInstall);
            Bind(PortableOption, PortablePathText, locations.PackageRoot, _scope.OwnPortable);
            Bind(ArtifactOption, ArtifactPathText, locations.ArtifactRoot, false);
            Bind(SourceOption, SourcePathText, locations.SourceRoot, false);
            ConfirmSourceDeletion.Checked += OptionChanged;
            ConfirmSourceDeletion.Unchecked += OptionChanged;
            UpdateChoice();
            UpdateThemeButton();
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            WindowChromeHelper.FitToScreen(this);
            WindowChromeHelper.Apply(this);
        }

        private void Bind(System.Windows.Controls.CheckBox box, System.Windows.Controls.TextBlock label,
            string path, bool selected)
        {
            label.Text = path ?? "未关联";
            box.IsEnabled = path != null;
            box.IsChecked = selected && box.IsEnabled;
            box.Checked += OptionChanged;
            box.Unchecked += OptionChanged;
        }

        private void OptionChanged(object sender, RoutedEventArgs e) => UpdateChoice();

        private void UpdateChoice()
        {
            var source = SourceOption.IsChecked == true;
            if (!source) ConfirmSourceDeletion.IsChecked = false;
            ConfirmSourceDeletion.Visibility = source ? Visibility.Visible : Visibility.Collapsed;
            CleanupButton.Style = (Style)FindResource(source ? "DangerButtonStyle" : "PrimaryButtonStyle");
            try
            {
                _selected = _scope.Select(InstallOption.IsChecked == true, PortableOption.IsChecked == true,
                    ArtifactOption.IsChecked == true, source);
                var count = (InstallOption.IsChecked == true ? 1 : 0) + (PortableOption.IsChecked == true ? 1 : 0) +
                    (ArtifactOption.IsChecked == true ? 1 : 0) + (source ? 1 : 0);
                CleanupButton.IsEnabled = count > 0 && (!source || ConfirmSourceDeletion.IsChecked == true);
                ScopeSummary.Text = count == 0 ? "请选择要清理的项目" : $"已选择 {count} 项 · 下一步核对完整路径";
            }
            catch (InvalidOperationException error)
            {
                CleanupButton.IsEnabled = false;
                _selected = null;
                ScopeSummary.Text = error.Message;
            }
        }

        private void CleanupButton_Click(object sender, RoutedEventArgs e)
        {
            UpdateChoice();
            if (!CleanupButton.IsEnabled || _selected == null) return;
            var selected = _selected;
            if (!ThemedDialogService.Confirm(this, "确认清理以下项目？",
                CleanupScope.Preview(selected), "确认清理", true)) return;

            try
            {
                InstallerEngine.StartCleanup(selected, selected.SourceRoot != null);
                Close();
            }
            catch (Exception ex)
            {
                ThemedDialogService.Show(this, "清理失败",
                    "无法启动清理程序：\r\n" + ex.Message, true);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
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
    }
}
