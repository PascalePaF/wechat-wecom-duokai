using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    public partial class MainWindow
    {
        private bool _invalidSavedCount;

        private void StepCount(int delta)
        {
            if (_loadingTargetCount) return;
            int start = TryDraft(out var draft) ? draft : _targetCount;
            TargetCountBox.Text = Math.Max(1, Math.Min(10, start + delta)).ToString();
            CommitTargetCount();
        }

        private void DecreaseButton_Click(object sender, RoutedEventArgs e) => StepCount(-1);
        private void IncreaseButton_Click(object sender, RoutedEventArgs e) => StepCount(1);

        private void TargetCountBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Down)
                StepCount(e.Key == Key.Up ? 1 : -1);
            else if (e.Key == Key.Enter)
                CommitTargetCount();
            else if (e.Key == Key.Escape)
                CommitTargetCount(true);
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
            if (string.IsNullOrWhiteSpace(text) || !DigitsOnly.IsMatch(text) ||
                TargetCountBox.Text.Length - TargetCountBox.SelectionLength + text.Length > 2)
            {
                e.CancelCommand();
                SetStatus("请输入 1 到 10", "WarningBrush");
            }
        }

        private bool TryDraft(out int value) =>
            int.TryParse(TargetCountBox.Text, out value) && value >= 1 && value <= 10;

        private void TargetCountBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_loadingTargetCount) return;
            _editingCount = true;
            CountSaveHint.Text = TryDraft(out _) ? "回车或移开焦点保存" : "请输入 1 到 10";
        }

        private void ShowCountState()
        {
            CountSaveHint.Text = _hasSavedCount ? "✓  已自动保存" :
                _invalidSavedCount ? "数量无效，使用默认 2 个" : "默认 2 个";
        }

        internal void CommitTargetCount(bool cancel = false)
        {
            if (_loadingTargetCount || !_editingCount) return;
            var before = _targetCount;
            if (!cancel && TryDraft(out var count))
            {
                _targetCount = count;
                if (before != count || _countDirty || !_hasSavedCount)
                {
                    SaveCount();
                    if (count != before) InterfaceMotion.Nudge(TargetCountBox, count > before ? 5 : -5);
                }
            }
            else if (!cancel) SetStatus("数量范围 1–10，保留 " + before + " 个", "WarningBrush");
            TargetCountBox.Text = _targetCount.ToString();
            TargetCountBox.CaretIndex = TargetCountBox.Text.Length;
            _editingCount = false;
            ShowCountState();
            RefreshActions();
        }

        private void RetryCountButton_Click(object sender, RoutedEventArgs e)
        {
            if (_countDirty) SaveCount();
        }

        private void SaveCount()
        {
            bool retrying = _countDirty;
            _countDirty = !TrySaveSetting(() => UserPreferences.SaveTargetCount(_targetCount));
            if (!_countDirty) { _hasSavedCount = true; _invalidSavedCount = false; ShowCountState(); }
            CountSaveHint.Visibility = _countDirty ? Visibility.Collapsed : Visibility.Visible;
            RetryCountButton.Visibility = _countDirty ? Visibility.Visible : Visibility.Collapsed;
            if (_countDirty) SetStatus("本次使用 " + _targetCount + " 个窗口，数量未保存", "WarningBrush");
            else if (retrying) SetStatus("已保存窗口数量 " + _targetCount, "SuccessBrush");
        }

        private void TargetCountBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            CommitTargetCount();
        }
    }
}
