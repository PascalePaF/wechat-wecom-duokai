using System;
using System.IO;
using System.Linq;

namespace WechatDuokai.IO
{
    // Shared by setup and first run. A conflicting or locked legacy file stays at its original path.
    internal static class LegacyPreferences
    {
        internal static bool Migrate(string legacy, string destination, string markerName, string markerValue)
        {
            if (string.Equals(Path.GetFullPath(legacy).TrimEnd('\\'), Path.GetFullPath(destination).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase)) return false;
            bool pending = false;
            try
            {
                var marker = Path.Combine(legacy, markerName);
                SafeLocalFile.RejectReparsePoints(marker);
                if (!File.Exists(marker) || SafeLocalFile.ReadTextBounded(marker, 128).Trim() != markerValue) return false;
                SafeLocalFile.EnsureDirectory(destination);
                var currentMarker = Path.Combine(destination, markerName);
                SafeLocalFile.RejectReparsePoints(currentMarker);
                if (!File.Exists(currentMarker)) SafeLocalFile.WriteTextAtomic(currentMarker, markerValue);
                if (SafeLocalFile.ReadTextBounded(currentMarker, 128).Trim() != markerValue) return true;
                foreach (var name in new[] { "settings.ini", "theme.ini" })
                {
                    try
                    {
                        var source = Path.Combine(legacy, name);
                        var target = Path.Combine(destination, name);
                        SafeLocalFile.RejectReparsePoints(source);
                        SafeLocalFile.RejectReparsePoints(target);
                        if (File.Exists(source + ".new")) pending = true;
                        if (!File.Exists(source)) continue;
                        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                        {
                            if (input.Length > 65536 || input.Length == 0) { pending = true; continue; }
                            if (!File.Exists(target))
                            {
                                var tmp = target + "." + Guid.NewGuid().ToString("N") + ".new";
                                try
                                {
                                    using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                                    {
                                        input.CopyTo(output);
                                        output.Flush(true);
                                    }
                                    File.Move(tmp, target); // Never overwrite a concurrently created file.
                                }
                                finally { if (File.Exists(tmp)) File.Delete(tmp); }
                            }
                            input.Position = 0;
                            using (var copy = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read))
                            {
                                if (input.Length != copy.Length) { pending = true; continue; }
                                var equal = true;
                                while (input.Position < input.Length)
                                    if (input.ReadByte() != copy.ReadByte()) { equal = false; break; }
                                if (!equal) { pending = true; continue; }
                                SafeLocalFile.RejectReparsePoints(source);
                                File.Delete(source);
                            }
                        }
                    }
                    catch (Exception) { pending = true; }
                }
                if (!pending && Directory.EnumerateFileSystemEntries(legacy).All(path =>
                        string.Equals(Path.GetFileName(path), markerName, StringComparison.OrdinalIgnoreCase)))
                {
                    File.Delete(marker);
                    Directory.Delete(legacy, false);
                }
            }
            catch (Exception) { return true; }
            return pending;
        }
    }
}
