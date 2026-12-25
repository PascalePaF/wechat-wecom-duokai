using System;
using System.Drawing;
using System.Windows;
using WechatDuokai.Core;
using WechatDuokai.Presentation;
using Forms = System.Windows.Forms;

namespace WechatDuokai.App
{
    internal interface IAssistantTray : IDisposable
    {
        void Notify(string message);
    }

    internal sealed class AssistantTray : IAssistantTray
    {
        private readonly Icon _icon;
        private readonly Forms.NotifyIcon _tray = new Forms.NotifyIcon();
        private readonly Forms.ContextMenuStrip _menu = new Forms.ContextMenuStrip { ShowImageMargin = false };

        internal AssistantTray(MainWindow window)
        {
            try
            {
                _icon = Icon.ExtractAssociatedIcon(typeof(Program).Assembly.Location) ??
                    throw new InvalidOperationException("缺少应用图标");
                void Add(string text, Action action) =>
                    _menu.Items.Add(text, null, (_, _) => window.Dispatcher.BeginInvoke(action));

                Add("打开微窗助手", window.RestoreAssistant);
                _menu.Items.Add(new Forms.ToolStripSeparator());
                Add("补开 QQ", () => window.RequestFill(AppKind.QQ));
                Add("补开微信", () => window.RequestFill(AppKind.WeChat));
                Add("补开企业微信", () => window.RequestFill(AppKind.WeCom));
                _menu.Items.Add(new Forms.ToolStripSeparator());
                Add("托盘与补开设置", () => window.RestoreLaunchSettings());
                Add("退出微窗助手", window.RequestExit);
                _menu.Renderer = new MenuRenderer(window);
                _menu.Opening += (_, _) =>
                {
                    _menu.BackColor = BrushColor(window, "SurfaceBrush");
                    _menu.ForeColor = BrushColor(window, "TextBrush");
                };
                _tray.Text = ProductIdentity.Name;
                _tray.Icon = _icon;
                _tray.ContextMenuStrip = _menu;
                _tray.MouseClick += (_, e) =>
                {
                    if (e.Button == Forms.MouseButtons.Left)
                        window.Dispatcher.BeginInvoke(new Action(window.RestoreAssistant));
                };
                _tray.Visible = true;
            }
            catch { Dispose(); throw; }
        }

        private static Color BrushColor(Window window, string key)
        {
            var color = ((System.Windows.Media.SolidColorBrush)window.FindResource(key)).Color;
            return Color.FromArgb(color.R, color.G, color.B);
        }

        private sealed class MenuRenderer(Window window) : Forms.ToolStripSystemRenderer
        {
            protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
            {
                using var brush = new SolidBrush(BrushColor(window, e.Item.Selected ? "SurfaceHoverBrush" : "SurfaceBrush"));
                e.Graphics.FillRectangle(brush, new Rectangle(System.Drawing.Point.Empty, e.Item.Size));
            }

            protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = BrushColor(window, "TextBrush");
                base.OnRenderItemText(e);
            }

            protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
            {
                using var pen = new Pen(BrushColor(window, "BorderBrush"));
                e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
            }
        }

        public void Notify(string message)
        {
            _tray.ShowBalloonTip(3500, ProductIdentity.Name, message, Forms.ToolTipIcon.Info);
        }

        public void Dispose()
        {
            _tray.Visible = false;
            _tray.Dispose();
            _menu.Dispose();
            _icon?.Dispose();
        }
    }
}
