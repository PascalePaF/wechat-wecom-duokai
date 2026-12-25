using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace WechatDuokai.Core
{
    public sealed class DiagnosticReportService
    {
        public const string FolderName = "diagnostics";

        public string CreateReport(string applicationDirectory, AppDefinition weChat, AppDefinition weCom,
            InstanceManager instanceManager)
        {
            return CreateReport(applicationDirectory, null, weChat, weCom, instanceManager);
        }

        public string CreateReport(string applicationDirectory, AppDefinition qq, AppDefinition weChat,
            AppDefinition weCom, InstanceManager instanceManager, bool includeSensitivePaths = false)
        {
            if (string.IsNullOrWhiteSpace(applicationDirectory))
            {
                throw new InvalidOperationException("无法确定程序所在目录。");
            }

            var root = Path.GetFullPath(applicationDirectory);
            var dataDirectory = Path.Combine(root, ApplicationStorage.DataFolderName);
            var folder = Path.Combine(dataDirectory, FolderName);
            LocalFileSafety.EnsureDirectoryUnderRoot(root, folder);
            var path = Path.Combine(folder, "diagnostic-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") +
                "-" + Guid.NewGuid().ToString("N") + ".txt");
            UserPreferences.TryReadSettings(dataDirectory, out var settings, out var failure);
            string Describe(string key, bool? value) => settings == null ? "未读取" :
                settings.IsInvalid(key) ? "格式错误" : value == true ? "开启" : "关闭";
            var lines = new List<string>
            {
                "微窗助手 本地诊断报告",
                "生成时间=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz"),
                "助手版本=" + GetVersion(),
                "旧配置待处理=" + (ApplicationStorage.LegacyFilesRetained ? "是，已保留原文件" : "否"),
                "操作系统=" + Environment.OSVersion.VersionString,
                "系统位数=" + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"),
                "进程位数=" + (Environment.Is64BitProcess ? "64-bit" : "32-bit"),
                ".NET=" + Environment.Version,
                "联网说明=本报告只写入本地；不会自动上传",
                "隐私模式=" + (includeSensitivePaths ? "包含本机完整路径；公开前请先脱敏" : "已隐藏本机完整路径，可供分享前复核"),
                "设置读取=" + (failure ?? "成功"),
                "目标窗口数=" + (settings == null ? "未读取" : settings.HasSavedCount ? settings.TargetCount.ToString() : "默认 2"),
                "异常设置项=" + (settings == null ? "未读取" : settings.InvalidFields.Count == 0 ? "无" : string.Join(", ", settings.InvalidFields)),
                "开机自动启动设置=" + Describe("RunAtWindowsStartup", settings?.RunAtStartup),
                "自动启动时最小化=" + Describe("StartMinimizedOnAutoStart", settings?.StartMinimized),
                "托盘常驻=" + Describe("KeepInTray", settings?.Launch.Tray),
                "启动后自动补开=" + Describe("AutoFillOnLaunch", settings?.Launch.AutoFill),
                "补开QQ=" + Describe("AutoFillQQ", settings?.Launch.QQ),
                "补开微信=" + Describe("AutoFillWeChat", settings?.Launch.WeChat),
                "补开企业微信=" + Describe("AutoFillWeCom", settings?.Launch.WeCom),
                "每日版本检查=" + Describe("AutoCheckForUpdates", settings?.AutoCheck),
                "更新包自动下载=" + Describe("AutoDownloadUpdates", settings?.AutoDownload),
                string.Empty
            };

            AppendClient(lines, "QQ", qq, AppKind.QQ, instanceManager, includeSensitivePaths);
            lines.Add(string.Empty);
            AppendClient(lines, "微信", weChat, AppKind.WeChat, instanceManager, includeSensitivePaths);
            lines.Add(string.Empty);
            AppendClient(lines, "企业微信", weCom, AppKind.WeCom, instanceManager, includeSensitivePaths);
            lines.Add(string.Empty);
            lines.Add("底层策略=精确进程路径 + 当前会话；QQ 直接启动官方程序，微信/企微按已知锁白名单补开");
            lines.Add("企业微信双开策略=启动期间临时使用官方 multi_instances=2 提示；仅在临时值未被外部改动时恢复原值");
            lines.Add("企业微信三开及以上策略=启动期间临时移除双开提示并释放已知独占互斥锁；外部新值优先保留");
            lines.Add("注册表冲突保护=结束会话前比较当前值、类型与助手临时状态；不匹配时跳过恢复，避免覆盖第三方新设置");
            lines.Add("注册表断电恢复=修改前将原始状态与预期临时状态原子写入 data\\recovery；下次启动仅在临时状态仍归助手所有时恢复");
            lines.Add("注册表恢复审计=data\\logs\\registry-recovery.log；只记录事务结果，不记录聊天、账号或凭据");
            lines.Add("企业微信扩展模式实测基线=WXWork 5.0.11.6018 已验证 1→2→3；其他版本需逐版验证");
            lines.Add("程序数据目录=" + (includeSensitivePaths ? dataDirectory : "[安装目录]\\data"));
            AppendRecoveryState(lines, root);
            lines.Add("诊断目录=" + (includeSensitivePaths ? folder : "[安装目录]\\data\\diagnostics"));

            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(true)))
                foreach (var line in lines) writer.WriteLine(line);
            return path;
        }

        private static void AppendRecoveryState(ICollection<string> lines, string applicationRoot)
        {
            var recovery = Path.Combine(applicationRoot, ApplicationStorage.DataFolderName, "recovery");
            try
            {
                lines.Add("注册表活动恢复事务=" +
                          (File.Exists(Path.Combine(recovery, "wecom-registry-transaction.ini")) ? "存在" : "无"));
                lines.Add("注册表隔离恢复日志=" +
                          (Directory.Exists(recovery)
                              ? Directory.EnumerateFiles(recovery,
                                  "wecom-registry-transaction.ini.invalid-*", SearchOption.TopDirectoryOnly).Count()
                              : 0));
            }
            catch (Exception)
            {
                lines.Add("注册表恢复日志状态=无法读取");
            }
        }

        private static void AppendClient(ICollection<string> lines, string label, AppDefinition app,
            AppKind kind, InstanceManager instanceManager, bool includeSensitivePaths)
        {
            lines.Add("[" + label + "]");
            if (app == null || !app.IsAvailable)
            {
                lines.Add("状态=未找到有效官方客户端");
                return;
            }

            var validation = ClientExecutableValidator.Validate(app.ExecutablePath, kind);
            lines.Add("路径=" + (includeSensitivePaths ? app.ExecutablePath :
                "[" + label + "程序目录]\\" + Path.GetFileName(app.ExecutablePath)));
            lines.Add("产品=" + (validation.ProductName ?? string.Empty));
            lines.Add("版本=" + (validation.FileVersion ?? string.Empty));
            lines.Add("腾讯签名=" + (validation.IsValid ? "有效" : "未通过"));
                var count = instanceManager.GetInstanceCount(app);
                lines.Add("检测实例=" + (count < 0 ? "未读取" : count.ToString()));
            var lastExit = instanceManager.GetLastExitResult(app);
            if (lastExit != null)
            {
                lines.Add("最近退出检查=" + (lastExit.Success ? "通过" : "未完成"));
                lines.Add("退出后可见窗口=" + (lastExit.WindowCountKnown ? lastExit.AfterCount.ToString() : "未能核验"));
                lines.Add("退出后已核验进程=" + lastExit.RemainingProcessCount);
                lines.Add("归属未核验候选=" + lastExit.UnverifiedProcessCount);
                lines.Add("退出访问受限=" + lastExit.AccessDeniedProcessCount);
                lines.Add("退出复查异常=" + lastExit.InspectionFailed);
            }
        }

        private static string GetVersion()
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version;
            return version == null ? "未知" : version.ToString(3);
        }
    }
}
