using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Security.AccessControl;
using System.Text;

namespace WechatDuokai.Core
{
    public sealed class LaunchPreferences(bool tray = false, bool autoFill = false,
        bool qq = false, bool weChat = false, bool weCom = false)
    {
        public bool Tray { get; } = tray;
        public bool AutoFill { get; } = autoFill;
        public bool QQ { get; } = qq;
        public bool WeChat { get; } = weChat;
        public bool WeCom { get; } = weCom;
        public bool HasSelection => QQ || WeChat || WeCom;
    }

    public sealed class SettingsSnapshot
    {
        public int TargetCount { get; internal set; }
        public bool AutoCheck { get; internal set; }
        public bool AutoDownload { get; internal set; }
        public bool RunAtStartup { get; internal set; }
        public bool StartMinimized { get; internal set; }
        public LaunchPreferences Launch { get; internal set; } = new LaunchPreferences();
        public string RegisteredPath { get; internal set; }
        public bool HasSavedCount { get; internal set; }
        public IReadOnlyList<string> InvalidFields { get; internal set; } = Array.Empty<string>();
        public bool StartupValid => !IsInvalid("RunAtWindowsStartup") && !IsInvalid("StartupExecutableBase64");
        public bool IsInvalid(string key) => System.Linq.Enumerable.Contains(InvalidFields, key);
    }

    public static class UserPreferences
    {
        internal const string DataMarkerName = ApplicationStorage.DataMarkerName;
        internal const string DataMarkerValue = ApplicationStorage.DataMarkerValue;
        private const string SettingsFileName = "settings.ini";
        private const int MaximumSettingsBytes = 64 * 1024;

        internal static string DataDirectory
        {
            get
            {
                ApplicationStorage.EnsureReady();
                return ApplicationStorage.DataDirectory;
            }
        }

        public static string GetSettingsFileStatus()
        {
            return GetSettingsFileStatus(ApplicationStorage.DataDirectory);
        }

        public static string GetSettingsFileStatus(out bool writable) =>
            GetSettingsFileStatus(ApplicationStorage.DataDirectory, out writable);

        internal static string GetSettingsFileStatus(string dataDirectory) =>
            GetSettingsFileStatus(dataDirectory, out _);

        private static string GetSettingsFileStatus(string dataDirectory, out bool writable)
        {
            writable = false;
            var path = Path.Combine(dataDirectory, SettingsFileName);
            var exists = true;
            try
            {
                LocalFileSafety.RejectReparsePoints(path);
                if (!HasValidMarker(dataDirectory)) return "数据目录不可用";
                try
                {
                    LocalFileSafety.ReadTextBounded(path, MaximumSettingsBytes);
                }
                catch (FileNotFoundException)
                {
                    exists = false;
                }
            }
            catch (InvalidDataException)
            {
                return "文件过大 / 不可写";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                return "不可读 / 不可写";
            }

            var readStatus = exists ? "可读" : "尚未创建";
            try
            {
                // Check staging permissions without creating settings or leaving a probe behind.
                var probe = Path.Combine(dataDirectory, ".settings-write-" + Guid.NewGuid().ToString("N") + ".tmp");
                LocalFileSafety.RejectReparsePoints(probe);
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                           4096, FileOptions.DeleteOnClose))
                {
                    if (exists)
                    {
                        LocalFileSafety.RejectReparsePoints(path);
                        // Opening the current file checks both write and replacement access.
                        using (new FileStream(path, FileMode.Open, FileSystemRights.WriteData | FileSystemRights.Delete,
                                   FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None)) { }
                    }
                }
                writable = true;
                return readStatus + " / 可写";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                return readStatus + " / 不可写";
            }
        }

        public static int LoadTargetCount()
        {
            return LoadTargetCount(DataDirectory);
        }

        private static int ReadTargetCount(IDictionary<string, string> values, out bool found, List<string> invalid = null)
        {
            found = false;
            foreach (var key in new[] { "TargetInstanceCount", "WeChatTargetInstanceCount", "WeComTargetInstanceCount" })
            {
                if (!values.TryGetValue(key, out var raw)) continue;
                if (int.TryParse(raw, out var count) && count >= 1 && count <= 10)
                {
                    found = true;
                    return count;
                }
                invalid?.Add(key);
            }
            return 2;
        }

        internal static int LoadTargetCount(string dataDirectory)
        {
            try { return ReadTargetCount(LoadValues(dataDirectory), out _); }
            catch (Exception) { return 2; }
        }

        public static bool TryReadSettings(out SettingsSnapshot settings) =>
            TryReadSettings(DataDirectory, out settings);

        internal static bool TryReadSettings(string directory, out SettingsSnapshot settings) =>
            TryReadSettings(directory, out settings, out _);

        internal static bool TryReadSettings(string directory, out SettingsSnapshot settings, out string reason)
        {
            settings = null;
            reason = null;
            try
            {
                // Missing settings is a first run. An unreadable file must not change system preferences.
                var values = LoadValues(directory);
                var invalid = new List<string>();
                string registered = null;
                try { registered = ReadRegisteredPath(values); }
                catch (Exception ex) when (ex is FormatException || ex is ArgumentException ||
                    ex is IOException || ex is NotSupportedException || ex is SecurityException)
                {
                    invalid.Add("StartupExecutableBase64");
                }
                bool Flag(string key, bool fallback = false)
                {
                    if (!values.TryGetValue(key, out var raw)) return fallback;
                    if (TryFlag(raw, out var value)) return value;
                    invalid.Add(key);
                    return false;
                }
                settings = new SettingsSnapshot
                {
                    TargetCount = ReadTargetCount(values, out var saved, invalid),
                    HasSavedCount = saved,
                    AutoCheck = Flag("AutoCheckForUpdates", true),
                    AutoDownload = Flag("AutoDownloadUpdates"),
                    RunAtStartup = Flag("RunAtWindowsStartup"),
                    StartMinimized = Flag("StartMinimizedOnAutoStart"),
                    Launch = new LaunchPreferences(Flag("KeepInTray"), Flag("AutoFillOnLaunch"),
                        Flag("AutoFillQQ"), Flag("AutoFillWeChat"), Flag("AutoFillWeCom")),
                    RegisteredPath = registered,
                    InvalidFields = invalid.AsReadOnly()
                };
                return true;
            }
            catch (Exception ex)
            {
                reason = ex is InvalidDataException ? "文件格式或大小不符合要求" :
                    ex is UnauthorizedAccessException || ex is SecurityException ? "访问被拒绝" :
                    ex is IOException && ((ex.HResult & 65535) == 32 || (ex.HResult & 65535) == 33) ?
                        "文件正被占用" : "读取失败 (" + ex.GetType().Name + ")";
                return false;
            }
        }

        public static int LoadTargetCount(AppKind kind)
        {
            return LoadTargetCount();
        }

        internal static int LoadTargetCount(string dataDirectory, AppKind kind)
        {
            return LoadTargetCount(dataDirectory);
        }

        public static void SaveTargetCount(int count)
        {
            SaveTargetCount(DataDirectory, count);
        }

        internal static void SaveTargetCount(string dataDirectory, int count)
        {
            count = Math.Max(1, Math.Min(10, count));
            var values = LoadValues(dataDirectory);
            values["TargetInstanceCount"] = count.ToString();
            values.Remove("WeChatTargetInstanceCount");
            values.Remove("WeComTargetInstanceCount");
            SaveValues(dataDirectory, values);
        }

        public static void SaveTargetCount(AppKind kind, int count)
        {
            SaveTargetCount(count);
        }

        internal static void SaveTargetCount(string dataDirectory, AppKind kind, int count)
        {
            SaveTargetCount(dataDirectory, count);
        }

        public static bool LoadAutoCheckForUpdates()
        {
            return LoadAutoCheckForUpdates(DataDirectory);
        }

        internal static bool LoadAutoCheckForUpdates(string dataDirectory) =>
            TryReadSettings(dataDirectory, out var settings) && settings.AutoCheck;

        public static void SaveAutoCheckForUpdates(bool enabled)
        {
            SaveAutoCheckForUpdates(DataDirectory, enabled);
        }

        internal static void SaveAutoCheckForUpdates(string dataDirectory, bool enabled)
        {
            var values = LoadValues(dataDirectory);
            values["AutoCheckForUpdates"] = enabled.ToString();
            SaveValues(dataDirectory, values);
        }

        public static bool LoadAutoDownloadUpdates()
        {
            return LoadAutoDownloadUpdates(DataDirectory);
        }

        internal static bool LoadAutoDownloadUpdates(string dataDirectory)
        {
            return LoadBooleanPreference(dataDirectory, "AutoDownloadUpdates", false);
        }

        public static void SaveAutoDownloadUpdates(bool enabled)
        {
            SaveAutoDownloadUpdates(DataDirectory, enabled);
        }

        internal static void SaveAutoDownloadUpdates(string dataDirectory, bool enabled)
        {
            SaveBooleanPreference(dataDirectory, "AutoDownloadUpdates", enabled);
        }

        public static bool LoadRunAtWindowsStartup()
        {
            return LoadRunAtWindowsStartup(DataDirectory);
        }

        internal static bool LoadRunAtWindowsStartup(string dataDirectory)
        {
            return LoadBooleanPreference(dataDirectory, "RunAtWindowsStartup", false);
        }

        public static void SaveRunAtWindowsStartup(bool enabled)
        {
            SaveRunAtWindowsStartup(DataDirectory, enabled);
        }

        internal static void SaveRunAtWindowsStartup(string dataDirectory, bool enabled)
        {
            SaveBooleanPreference(dataDirectory, "RunAtWindowsStartup", enabled);
        }

        public static string LoadStartupRegisteredPath()
        {
            return LoadStartupRegisteredPath(DataDirectory);
        }

        internal static string LoadStartupRegisteredPath(string dataDirectory)
        {
            try { return ReadRegisteredPath(LoadValues(dataDirectory)); }
            catch (Exception) { return null; }
        }

        private static string ReadRegisteredPath(IDictionary<string, string> values) =>
            values.TryGetValue("StartupExecutableBase64", out var encoded) && !string.IsNullOrWhiteSpace(encoded)
                ? Path.GetFullPath(Encoding.UTF8.GetString(Convert.FromBase64String(encoded))) : null;

        public static void SaveStartupRegistration(bool enabled, string executablePath)
        {
            SaveStartupRegistration(DataDirectory, enabled, executablePath);
        }

        internal static void SaveStartupRegistration(string dataDirectory, bool enabled,
            string executablePath)
        {
            var values = LoadValues(dataDirectory);
            values["RunAtWindowsStartup"] = enabled.ToString();
            if (enabled)
            {
                if (string.IsNullOrWhiteSpace(executablePath))
                    throw new ArgumentException("开机启动程序路径不能为空。", nameof(executablePath));
                values["StartupExecutableBase64"] = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes(Path.GetFullPath(executablePath)));
            }
            else
            {
                values.Remove("StartupExecutableBase64");
            }
            SaveValues(dataDirectory, values);
        }

        public static bool LoadStartMinimizedOnAutoStart()
        {
            return LoadStartMinimizedOnAutoStart(DataDirectory);
        }

        internal static bool LoadStartMinimizedOnAutoStart(string dataDirectory)
        {
            return LoadBooleanPreference(dataDirectory, "StartMinimizedOnAutoStart", false);
        }

        public static void SaveStartMinimizedOnAutoStart(bool enabled)
        {
            SaveStartMinimizedOnAutoStart(DataDirectory, enabled);
        }

        internal static void SaveStartMinimizedOnAutoStart(string dataDirectory, bool enabled)
        {
            SaveBooleanPreference(dataDirectory, "StartMinimizedOnAutoStart", enabled);
        }

        public static string LoadCustomClientPath(AppKind kind)
        {
            return LoadCustomClientPath(DataDirectory, kind);
        }

        internal static string LoadCustomClientPath(string dataDirectory, AppKind kind)
        {
            try
            {
                var values = LoadValues(dataDirectory);
                var key = ClientPathKey(kind);
                string encoded;
                if (!values.TryGetValue(key, out encoded) || string.IsNullOrWhiteSpace(encoded)) return null;
                return Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void SaveCustomClientPath(AppKind kind, string path)
        {
            SaveCustomClientPath(DataDirectory, kind, path);
        }

        internal static void SaveCustomClientPath(string dataDirectory, AppKind kind, string path)
        {
            var values = LoadValues(dataDirectory);
            var key = ClientPathKey(kind);
            if (string.IsNullOrWhiteSpace(path)) values.Remove(key);
            else values[key] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Path.GetFullPath(path)));
            SaveValues(dataDirectory, values);
        }

        private static string ClientPathKey(AppKind kind)
        {
            switch (kind)
            {
                case AppKind.QQ: return "QQExecutableBase64";
                case AppKind.WeChat: return "WeChatExecutableBase64";
                case AppKind.WeCom: return "WeComExecutableBase64";
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static Dictionary<string, string> LoadValues(string dataDirectory)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var settingsPath = Path.Combine(dataDirectory, SettingsFileName);
            LocalFileSafety.RejectReparsePoints(settingsPath);
            if (!HasValidMarker(dataDirectory))
            {
                if (File.Exists(settingsPath) || File.Exists(Path.Combine(dataDirectory, DataMarkerName)))
                    throw new IOException("数据目录标记不可读");
                return result;
            }
            string[] lines;
            try
            {
                lines = LocalFileSafety.ReadLinesBounded(settingsPath, MaximumSettingsBytes);
            }
            catch (FileNotFoundException)
            {
                return result;
            }
            catch (DirectoryNotFoundException)
            {
                return result;
            }
            foreach (var line in lines)
            {
                var separator = line.IndexOf('=');
                if (separator <= 0) continue;
                var key = line.Substring(0, separator).Trim();
                if (key.Length != 0) result[key] = line.Substring(separator + 1).Trim();
            }
            return result;
        }

        public static void SaveLaunchPreferences(LaunchPreferences options) =>
            SaveLaunchPreferences(DataDirectory, options);

        internal static void SaveLaunchPreferences(string dataDirectory, LaunchPreferences options)
        {
            var values = LoadValues(dataDirectory);
            values["KeepInTray"] = options.Tray.ToString();
            values["AutoFillOnLaunch"] = options.AutoFill.ToString();
            values["AutoFillQQ"] = options.QQ.ToString();
            values["AutoFillWeChat"] = options.WeChat.ToString();
            values["AutoFillWeCom"] = options.WeCom.ToString();
            SaveValues(dataDirectory, values);
        }

        private static readonly string[] SavedKeys =
        {
            "TargetInstanceCount", "WeChatTargetInstanceCount", "WeComTargetInstanceCount",
            "AutoCheckForUpdates", "AutoDownloadUpdates", "RunAtWindowsStartup",
            "StartupExecutableBase64", "StartMinimizedOnAutoStart", "KeepInTray",
            "AutoFillOnLaunch", "AutoFillQQ", "AutoFillWeChat", "AutoFillWeCom",
            "WeChatExecutableBase64", "WeComExecutableBase64", "QQExecutableBase64"
        };

        private static void SaveValues(string dataDirectory, IDictionary<string, string> values)
        {
            LocalFileSafety.EnsureDirectory(dataDirectory);
            if (!HasValidMarker(dataDirectory))
                LocalFileSafety.WriteTextAtomic(Path.Combine(dataDirectory, DataMarkerName), DataMarkerValue);
            var settingsPath = Path.Combine(dataDirectory, SettingsFileName);
            var lines = new List<string>();
            foreach (var key in SavedKeys)
                if (values.TryGetValue(key, out var value)) lines.Add(key + "=" + value);
            LocalFileSafety.WriteTextAtomic(settingsPath, string.Join(Environment.NewLine, lines) + Environment.NewLine);
        }

        private static bool TryFlag(string raw, out bool enabled)
        {
            if (raw == "1" || raw == "0") { enabled = raw == "1"; return true; }
            return bool.TryParse(raw, out enabled);
        }

        private static bool LoadBooleanPreference(string dataDirectory, string key,
            bool defaultValue)
        {
            try
            {
                var values = LoadValues(dataDirectory);
                string raw;
                bool enabled;
                return values.TryGetValue(key, out raw) && TryFlag(raw, out enabled)
                    ? enabled
                    : defaultValue;
            }
            catch (Exception)
            {
                return defaultValue;
            }
        }

        private static void SaveBooleanPreference(string dataDirectory, string key, bool enabled)
        {
            var values = LoadValues(dataDirectory);
            values[key] = enabled.ToString();
            SaveValues(dataDirectory, values);
        }

        internal static bool HasValidMarker()
        {
            return HasValidMarker(DataDirectory);
        }

        internal static bool HasValidMarker(string dataDirectory)
        {
            return ApplicationStorage.HasValidMarker(dataDirectory);
        }

    }
}
