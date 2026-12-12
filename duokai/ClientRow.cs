using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    // A single reading drives the row, its actions and the footer. Editing the
    // target reuses this reading and never enumerates processes on each keypress.
    internal readonly struct ClientReading
    {
        internal ClientReading(int windows, int background = 0)
        {
            Available = true;
            Windows = windows;
            Background = background;
        }

        internal bool Available { get; }
        internal int Windows { get; }
        internal int Background { get; }
        internal bool Unknown => Windows < 0;
        internal bool Running => Windows > 0 || Background > 0;
        internal string CountText => Unknown ? "—" : Windows.ToString();
    }

    internal sealed class ClientRow
    {
        internal readonly AppKind Kind;
        private readonly string _name;
        private readonly TextBlock _status;
        private readonly Ellipse _dot;
        private readonly Button _launch;
        private readonly Button _exit;
        private bool _hasReading;
        private ClientReading Reading { get; set; }

        internal ClientRow(AppKind kind, string name, TextBlock status, Ellipse dot, Button launch, Button exit)
        {
            Kind = kind;
            _name = name;
            _status = status;
            _dot = dot;
            _launch = launch;
            _exit = exit;
        }

        internal void SetReading(ClientReading sample)
        {
            if (_hasReading && Reading.Available == sample.Available && Reading.Windows == sample.Windows &&
                Reading.Background == sample.Background) return;
            _hasReading = true;
            Reading = sample;
            _status.Text = !sample.Available ? "未找到客户端" : sample.Unknown ? "状态读取失败" :
                sample.Windows > 0 ? sample.Windows + " 个窗口" :
                sample.Background > 0 ? "后台运行 · " + sample.Background + " 个进程" : "未运行";
            _dot.SetResourceReference(Shape.FillProperty, !sample.Available || sample.Unknown ? "WarningBrush" :
                sample.Windows > 0 ? "RunningDotBrush" : sample.Background > 0 ? "WarningBrush" : "TextTertiaryBrush");
        }

        internal void Update(int target, bool busy, string operation)
        {
            var missing = target - Reading.Windows;
            _exit.Visibility = Reading.Running ? Visibility.Visible : Visibility.Hidden;
            _exit.IsEnabled = !busy && Reading.Running;
            var ready = target > 0 && Reading.Available && !Reading.Unknown;
            _launch.IsEnabled = !busy && ready && missing > 0;
            string label;
            string tag;
            if (operation != null) { tag = "Working"; label = operation; }
            else if (!Reading.Available) { tag = "Missing"; label = _hasReading ? "未检测到" : "检测中…"; }
            else if (Reading.Unknown) { tag = "Unknown"; label = "正在重试…"; }
            else if (target <= 0) { tag = "Loading"; label = "读取设置…"; }
            else if (missing <= 0) { tag = "Done"; label = missing == 0 ? "已达目标" : "无需补开"; }
            else if (Reading.Windows > 0) { tag = "Add"; label = $"补开 {missing} 个"; }
            else { tag = "Start"; label = $"启动 {target} 个"; }

            if (!Equals(_launch.Content, label) || !Equals(_launch.Tag, tag))
            {
                _launch.Tag = tag;
                _launch.Content = label;
                AutomationProperties.SetName(_launch, _name + "，" + label);
                InterfaceMotion.Reveal(_launch);
            }
        }
    }
}
