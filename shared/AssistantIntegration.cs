using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using WechatDuokai.IO;

namespace WechatDuokai.Presentation
{
    internal static class AssistantIntegration
    {
        internal const string AfterUpdate = "--after-update";
        internal static string ExitEvent(int pid) => @"Local\WechatDuokai.Exit." + pid;

        internal static bool Signal(string name)
        {
            try
            {
                if (EventWaitHandle.TryOpenExisting(name, out var handle))
                    using (handle) return handle.Set();
            }
            catch (UnauthorizedAccessException) { }
            catch (WaitHandleCannotBeOpenedException) { }
            return false;
        }
    }

    internal enum LinkState { Absent, Owned, Conflict }

    internal sealed class ClientLink(string argument, string label)
    {
        internal static readonly ClientLink QQ = new ClientLink("--fill-qq", "QQ");
        internal static readonly ClientLink WeChat = new ClientLink("--fill-wechat", "微信");
        internal static readonly ClientLink WeCom = new ClientLink("--fill-wecom", "企业微信");
        internal static readonly ClientLink[] All = { QQ, WeChat, WeCom };
        internal string Argument { get; } = argument;
        internal string Label { get; } = label;
        internal string FilePath(string desktop)
        {
            if (string.IsNullOrEmpty(desktop) || !Path.IsPathRooted(desktop))
                throw new IOException("未找到桌面");
            return Path.Combine(desktop, ProductIdentity.Name + " · 补开" + Label + ".lnk");
        }

        internal LinkState Inspect(string desktop, string executable)
        {
            try
            {
                var path = FilePath(desktop);
                SafeLocalFile.RejectReparsePoints(path);
                if (Directory.Exists(path)) return LinkState.Conflict;
                if (!File.Exists(path)) return LinkState.Absent;
                return string.Equals(ShellLinkFile.ReadTarget(path), executable, StringComparison.OrdinalIgnoreCase) &&
                       ShellLinkFile.ReadTarget(path, true) == Argument &&
                       ShellLinkFile.ReadAppUserModelId(path) == ProductIdentity.MainAppUserModelId
                       ? LinkState.Owned : LinkState.Conflict;
            }
            catch (Exception) { return LinkState.Conflict; }
        }

        internal void Create(string desktop, string executable, string icon)
        {
            var path = FilePath(desktop);
            if (Inspect(desktop, executable) != LinkState.Absent || !Directory.Exists(desktop))
                throw new IOException("桌面位置不可用");
            var temp = Path.Combine(desktop, Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                ShellLinkFile.Create(temp, executable, Argument, Path.GetDirectoryName(executable),
                    File.Exists(icon) ? icon : executable, "补开" + Label, ProductIdentity.MainAppUserModelId);
                File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal bool RemoveOwned(string desktop, string executable)
        {
            if (Inspect(desktop, executable) != LinkState.Owned) return false;
            File.Delete(FilePath(desktop));
            return true;
        }
    }

    internal static class ShellLinkFile
    {
        private const ushort VariantTypeUnicodeString = 31;
        private static readonly PropertyKey AppUserModelIdKey = new PropertyKey(
            new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);

        internal static void Create(string shortcutPath, string targetPath, string arguments,
            string workingDirectory, string iconPath, string description, string appUserModelId)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
            IShellLinkW link = null;
            try
            {
                link = (IShellLinkW)new ShellLink();
                link.SetPath(targetPath);
                link.SetArguments(arguments ?? string.Empty);
                link.SetWorkingDirectory(workingDirectory ?? string.Empty);
                link.SetIconLocation(iconPath ?? targetPath, 0);
                link.SetDescription(description ?? string.Empty);
                SetAppUserModelId(link, appUserModelId);
                ((IPersistFile)link).Save(shortcutPath, false);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.FinalReleaseComObject(link);
            }
        }

        internal static string ReadTarget(string shortcutPath, bool arguments = false)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(shortcutPath, 0);
                var target = new StringBuilder(32768);
                if (arguments) link.GetArguments(target, target.Capacity);
                else link.GetPath(target, target.Capacity, IntPtr.Zero, 4);
                return target.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        internal static string ReadAppUserModelId(string shortcutPath)
        {
            IShellLinkW link = null;
            var value = new PropVariant();
            try
            {
                link = (IShellLinkW)new ShellLink();
                ((IPersistFile)link).Load(shortcutPath, 0);
                var propertyStore = (IPropertyStore)link;
                var key = AppUserModelIdKey;
                Marshal.ThrowExceptionForHR(propertyStore.GetValue(ref key, out value));
                return value.ValueType == VariantTypeUnicodeString && value.PointerValue != IntPtr.Zero
                    ? Marshal.PtrToStringUni(value.PointerValue)
                    : null;
            }
            finally
            {
                if (value.ValueType != 0) PropVariantClear(ref value);
                if (link != null && Marshal.IsComObject(link)) Marshal.FinalReleaseComObject(link);
            }
        }

        private static void SetAppUserModelId(IShellLinkW link, string appUserModelId)
        {
            if (string.IsNullOrWhiteSpace(appUserModelId))
            {
                throw new ArgumentException("快捷方式必须具有稳定的 AppUserModelID。", nameof(appUserModelId));
            }

            var value = new PropVariant();
            try
            {
                value.ValueType = VariantTypeUnicodeString;
                value.PointerValue = Marshal.StringToCoTaskMemUni(appUserModelId);
                var propertyStore = (IPropertyStore)link;
                var key = AppUserModelIdKey;
                Marshal.ThrowExceptionForHR(propertyStore.SetValue(ref key, ref value));
                Marshal.ThrowExceptionForHR(propertyStore.Commit());
            }
            finally
            {
                if (value.ValueType != 0) PropVariantClear(ref value);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            internal PropertyKey(Guid formatId, uint propertyId)
            {
                FormatId = formatId;
                PropertyId = propertyId;
            }

            internal Guid FormatId;
            internal uint PropertyId;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PropVariant
        {
            [FieldOffset(0)] internal ushort ValueType;
            [FieldOffset(8)] internal IntPtr PointerValue;
        }

        [ComImport]
        [Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink
        {
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int maximumPath, IntPtr findData, uint flags);
            void GetIDList(out IntPtr itemIdList);
            void SetIDList(IntPtr itemIdList);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int maximumName);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int maximumPath);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int maximumPath);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
            void GetHotkey(out short hotkey);
            void SetHotkey(short hotkey);
            void GetShowCmd(out int showCommand);
            void SetShowCmd(int showCommand);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int iconPathLength, out int iconIndex);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr windowHandle, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint propertyCount);
            [PreserveSig] int GetAt(uint propertyIndex, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            [PreserveSig] int Commit();
        }

        [DllImport("ole32.dll", PreserveSig = true)]
        private static extern int PropVariantClear(ref PropVariant propVariant);
    }
}
