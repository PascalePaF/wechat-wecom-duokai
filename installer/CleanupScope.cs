using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WechatDuokai.IO;
using WechatDuokai.Update;

namespace WechatDuokai.Installer
{
    // The preview, confirmation and worker use the same set of selected roots.
    internal sealed class CleanupScope(CleanupLocations candidates, string currentFolder)
    {
        internal bool OwnPortable => Same(currentFolder, candidates.PackageRoot);
        internal bool OwnInstall => !OwnPortable && Same(currentFolder, candidates.InstallDirectory);

        private static bool Same(string left, string right) =>
            !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) &&
            string.Equals(Path.GetFullPath(left).TrimEnd('\\'), Path.GetFullPath(right).TrimEnd('\\'),
                StringComparison.OrdinalIgnoreCase);

        private static bool Encloses(string root, string path) => !string.IsNullOrEmpty(root) &&
            !string.IsNullOrEmpty(path) && (Same(root, path) || Path.GetFullPath(path).StartsWith(
                Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));

        internal CleanupLocations Select(bool installed, bool portable, bool artifacts, bool source)
        {
            var result = new CleanupLocations
            {
                InstallDirectory = installed ? candidates.InstallDirectory : null,
                PackageRoot = portable ? candidates.PackageRoot : null,
                ArtifactRoot = artifacts ? candidates.ArtifactRoot : null,
                SourceRoot = source ? candidates.SourceRoot : null
            };
            var excluded = new[] { installed ? null : candidates.InstallDirectory,
                portable ? null : candidates.PackageRoot, artifacts ? null : candidates.ArtifactRoot,
                source ? null : candidates.SourceRoot };
            if (excluded.Any(path => Encloses(result.ArtifactRoot, path) || Encloses(result.SourceRoot, path)))
                throw new InvalidOperationException("目录内含未勾选的项目，请核对范围。");
            if (Same(result.InstallDirectory, result.PackageRoot))
                throw new InvalidOperationException("安装目录与绿色版目录重叠。");
            return result;
        }

        internal static string Preview(CleanupLocations selection)
        {
            var lines = new List<string>();
            void Add(string label, string path)
            {
                if (!string.IsNullOrWhiteSpace(path)) lines.Add(label + "\r\n" + path);
            }
            Add("安装版 · 程序和本地数据", selection.InstallDirectory);
            Add("绿色版 · 程序和本地数据", selection.PackageRoot);
            Add("发布包 · 整个目录", selection.ArtifactRoot);
            Add("源码 · 整个目录（含子目录）", selection.SourceRoot);
            return string.Join("\r\n\r\n", lines);
        }

        internal static void Validate(CleanupPlan plan)
        {
            void Check(string path, Func<string, bool> verify)
            {
                if (string.IsNullOrEmpty(path)) return;
                SafeLocalFile.RejectReparsePoints(path);
                if (!verify(path)) throw new IOException("目录已变化，请重新核对范围。\r\n" + path);
            }
            if (plan.DeleteSource != !string.IsNullOrEmpty(plan.SourceRoot) ||
                !string.IsNullOrEmpty(plan.UserDataDirectory) || Same(plan.InstallDirectory, plan.PackageRoot))
                throw new InvalidDataException("清理范围无效");
            Check(plan.InstallDirectory, InstallerEngine.ValidateInstallDirectory);
            Check(plan.PackageRoot, InstallerEngine.ValidatePortableRoot);
            Check(plan.ArtifactRoot, InstallerEngine.ValidateArtifactRoot);
            Check(plan.SourceRoot, InstallerEngine.ValidateSourceRoot);
            foreach (var folder in new[] { plan.InstallDirectory, plan.PackageRoot }.Where(x => !string.IsNullOrEmpty(x)))
            {
                if (File.Exists(Path.Combine(folder, PayloadJournal.Marker)) ||
                    File.Exists(Path.Combine(folder, "data", "updates", "pending-v1.dat")))
                    throw new IOException("请先完成更新。\r\n" + folder);
            }
        }
    }
}
