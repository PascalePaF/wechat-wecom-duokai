using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using WechatDuokai.IO;

namespace WechatDuokai.Update
{
    // Built into both EXEs. Recovery must run before the first reference to the updatable Core DLL.
    internal sealed class PayloadJournal
    {
        internal const string Marker = ".wechat-duokai-install-pending";
        internal const string MarkerValue = "wechat-duokai-install-pending:2dbd593b-48a3-4ef1-aac7-743387420745";
        private const string FileName = "pending-v1.dat";
        private readonly string root, staging, backup, path;
        private readonly string targetVersion;
        private readonly bool portableMode;
        private readonly string[] names, before, after;
        private readonly bool manual;

        internal sealed class Gate : IDisposable
        {
            private readonly Mutex mutex;
            internal Gate(string folder)
            {
                using (var sha = SHA256.Create())
                    mutex = new Mutex(false, @"Local\WechatDuokai.Update." + BitConverter.ToString(sha.ComputeHash(Entropy(folder))));
                try { if (mutex.WaitOne(0)) return; }
                catch (AbandonedMutexException) { return; }
                mutex.Dispose();
                throw new IOException("正在更新，请等待更新完成");
            }
            public void Dispose() { mutex.ReleaseMutex(); mutex.Dispose(); }
        }

        private static byte[] Entropy(string folder) => Encoding.UTF8.GetBytes(
            "WechatDuokai.Update.v1|" + Path.GetFullPath(folder).TrimEnd('\\').ToUpperInvariant());

        // Names are never taken from on-disk metadata.
        internal static string[] Files(bool portable, string version)
        {
            if (!Version.TryParse(version, out var parsed) || parsed.ToString(3) != version)
                throw new InvalidDataException("更新版本无效");
            var files = new List<string> { "wechat_duokai.exe", "wechat_duokai.exe.config", "WechatDuokai.Core.dll",
                "LICENSE.txt", portable ? "wechat_duokai-cleanup-v" + version + ".exe" : "wechat_duokai-uninstall.exe",
                "README.md", "SECURITY-AUDIT.md", "版本说明.md", "完整安全审计与卡巴斯基告警调查报告.txt",
                "一键更新安全验证报告.md", "全项目自查报告.md" };
            if (portable) files.Add("使用说明.txt");
            return files.ToArray();
        }

        private static string Updates(string folder) => Path.Combine(folder, "data", "updates");

        private PayloadJournal(string folder, string id, bool portable, string version, bool manualInstall)
        {
            if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("更新编号无效");
            root = folder;
            manual = manualInstall;
            targetVersion = version;
            portableMode = portable;
            names = Files(portable, version);
            before = new string[names.Length];
            after = new string[names.Length];
            staging = Path.Combine(Updates(root), "staging-" + id);
            backup = Path.Combine(Updates(root), "backup-" + id);
            path = Path.Combine(Updates(root), FileName);
        }

        private static string Hash(string file)
        {
            SafeLocalFile.RejectReparsePoints(file);
            try
            {
                using (var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var sha = SHA256.Create())
                    return Convert.ToBase64String(sha.ComputeHash(stream));
            }
            catch (FileNotFoundException) { return "-"; }
            catch (DirectoryNotFoundException) { return "-"; }
        }

        internal static PayloadJournal Prepare(string folder, string id, bool portable, string version,
            bool manual, IEnumerable<string> files)
        {
            var journal = new PayloadJournal(folder, id, portable, version, manual);
            if (!journal.names.SequenceEqual(files)) throw new InvalidDataException("更新文件清单不匹配");
            SafeLocalFile.RejectReparsePoints(journal.path);
            if (File.Exists(journal.path))
            {
                if (!manual) throw new IOException("请先打开助手完成上次更新");
                // Keep the previous recovery evidence when an explicit full repair is requested.
                File.Move(journal.path, journal.path + "." + id + ".prior");
            }
            var records = new List<string> { id, version, portable.ToString(), manual.ToString() };
            for (int i = 0; i < journal.names.Length; i++)
            {
                var name = journal.names[i];
                journal.before[i] = Hash(Path.Combine(folder, name));
                journal.after[i] = Hash(Path.Combine(journal.staging, name));
                if (journal.after[i] == "-") throw new InvalidDataException("更新文件缺失 " + name);
                records.Add(journal.before[i] + "|" + journal.after[i]);
            }
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n", records));
            var protectedData = ProtectedData.Protect(bytes, Entropy(folder), DataProtectionScope.CurrentUser);
            SafeLocalFile.WriteTextAtomic(journal.path, Convert.ToBase64String(protectedData));
            return journal;
        }

        internal void Verify(bool original)
        {
            var expected = original ? before : after;
            for (int i = 0; i < names.Length; i++)
                if (Hash(Path.Combine(root, names[i])) != expected[i])
                    throw new InvalidDataException("文件校验失败 " + names[i]);
        }

        internal void Finish()
        {
            if (!manual) RemoveMarker();
            File.Delete(path);
        }

        private void RemoveMarker()
        {
            var marker = Path.Combine(root, Marker);
            SafeLocalFile.RejectReparsePoints(marker);
            if (!File.Exists(marker)) return;
            if (SafeLocalFile.ReadTextBounded(marker, 128).Trim() != MarkerValue)
                throw new InvalidDataException("安装标记无效");
            File.Delete(marker);
        }

        internal static bool Recover(string folder)
        {
            using (new Gate(folder))
            {
                var path = Path.Combine(Updates(folder), FileName);
                SafeLocalFile.RejectReparsePoints(path);
                string text;
                try { text = SafeLocalFile.ReadTextBounded(path, 16384); }
                catch (FileNotFoundException) { return false; }
                catch (DirectoryNotFoundException) { return false; }
                var clear = ProtectedData.Unprotect(Convert.FromBase64String(text), Entropy(folder), DataProtectionScope.CurrentUser);
                var records = Encoding.UTF8.GetString(clear).Split('\n');
                if (records.Length < 4) throw new InvalidDataException("更新记录不完整");
                var journal = new PayloadJournal(folder, records[0], bool.Parse(records[2]), records[1], bool.Parse(records[3]));
                if (records.Length != journal.names.Length + 4) throw new InvalidDataException("更新记录不完整");
                for (int i = 0; i < journal.names.Length; i++)
                {
                    var fields = records[i + 4].Split('|');
                    if (fields.Length != 2 || fields[1] == "-") throw new InvalidDataException("更新记录无效");
                    journal.before[i] = fields[0];
                    journal.after[i] = fields[1];
                }
                journal.Resume();
                return true;
            }
        }

        private void Resume()
        {
            // Check the entire recovery set before changing a single file. A second interruption
            // can resume from the newly observed hashes, without relying on a step counter.
            var current = names.Select(name => Hash(Path.Combine(root, name))).ToArray();
            if (!current.SequenceEqual(before))
            {
                if (current[0] != after[0]) throw new InvalidDataException("请重新运行安装包");
                for (int i = 1; i < names.Length; i++)
                {
                    if (current[i] == after[i]) continue;
                    if (current[i] != before[i] || Hash(Path.Combine(staging, names[i])) != after[i] ||
                        Hash(Path.Combine(backup, names[i])) != "-")
                        throw new InvalidDataException("更新文件已变化 " + names[i]);
                }
                for (int i = 1; i < names.Length; i++)
                {
                    if (current[i] == after[i]) continue;
                    var source = Path.Combine(staging, names[i]);
                    var dest = Path.Combine(root, names[i]);
                    var old = Path.Combine(backup, names[i]);
                    SafeLocalFile.RejectReparsePoints(old);
                    if (Hash(source) != after[i] || Hash(dest) != before[i]) throw new IOException("更新文件已变化");
                    if (before[i] == "-") File.Move(source, dest);
                    else File.Replace(source, dest, old, true);
                }
                Verify(false);
                if (portableMode) RemoveOlderCleaners(root, targetVersion);
                else RefreshRegisteredVersion(root, targetVersion);
            }
            else Verify(true);

            // Fresh manual installs still require the installer to finish Windows registration.
            if (!manual || File.Exists(Path.Combine(root, ".wechat-duokai-install"))) RemoveMarker();
            File.Delete(path);
            Clean(staging, after);
            Clean(backup, before);
        }

        internal static void RemoveOlderCleaners(string folder, string version)
        {
            if (!Version.TryParse(version, out var target)) return;
            SafeLocalFile.RejectReparsePoints(folder);
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("wechat_duokai-cleanup-v*.exe"))
            {
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                try
                {
                    var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(file.FullName);
                    if (info.ProductName != "微窗助手清理器" || !Version.TryParse(info.FileVersion, out var old) ||
                        old.Build < 0 || old >= target) continue;
                    var expected = "wechat_duokai-cleanup-v" + old.ToString(3) + ".exe";
                    if (file.Name.Equals(expected, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(info.OriginalFilename, expected, StringComparison.OrdinalIgnoreCase))
                        file.Delete();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is System.ComponentModel.Win32Exception) { System.Diagnostics.Debug.WriteLine(ex.GetType().Name); }
            }
        }

        // Recovery must never register a second copy or take over a moved installation.
        private static void RefreshRegisteredVersion(string folder, string version)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WechatDuokai", true))
                {
                    var registered = key?.GetValue("InstallLocation") as string;
                    if (string.IsNullOrWhiteSpace(registered) || !string.Equals(
                        Path.GetFullPath(registered).TrimEnd('\\'), Path.GetFullPath(folder).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase)) return;
                    key.SetValue("DisplayVersion", version);
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.GetType().Name); }
        }

        private void Clean(string directory, string[] hashes)
        {
            try
            {
                SafeLocalFile.RejectReparsePoints(directory);
                for (int i = 0; i < names.Length; i++)
                {
                    var file = Path.Combine(directory, names[i]);
                    if (hashes[i] != "-" && Hash(file) == hashes[i]) File.Delete(file);
                }
                Directory.Delete(directory, false);
            }
            catch (Exception) { /* Leave locked files and unrelated entries alone. */ }
        }
    }
}
