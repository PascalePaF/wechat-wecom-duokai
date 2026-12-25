using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    internal static class LaunchPlan
    {
        internal static ClientLink Link(AppKind kind) => kind switch
        {
            AppKind.QQ => ClientLink.QQ,
            AppKind.WeChat => ClientLink.WeChat,
            AppKind.WeCom => ClientLink.WeCom,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        internal static AppKind? ExplicitClient(string[] args)
        {
            if (args == null || args.Length != 1) return null;
            if (args[0] == ClientLink.QQ.Argument) return AppKind.QQ;
            if (args[0] == ClientLink.WeChat.Argument) return AppKind.WeChat;
            if (args[0] == ClientLink.WeCom.Argument) return AppKind.WeCom;
            return null;
        }

        internal static IEnumerable<AppKind> Select(string[] args, SettingsSnapshot settings, bool recovered = false)
        {
            if (settings == null || args == null || settings.IsInvalid("TargetInstanceCount") ||
                settings.IsInvalid("WeChatTargetInstanceCount") || settings.IsInvalid("WeComTargetInstanceCount"))
                yield break;
            if (ExplicitClient(args) is AppKind client)
            {
                yield return client;
                yield break;
            }
            // An updater restart, preview flag or unknown argument never triggers a batch.
            if (recovered || (args.Length != 0 && !(args.Length == 1 &&
                args[0] == WindowsStartupIntegration.AutoStartArgument && settings.StartupValid && settings.RunAtStartup)))
                yield break;
            var options = settings.Launch;
            if (!options.AutoFill) yield break;
            if (options.QQ) yield return AppKind.QQ;
            if (options.WeChat) yield return AppKind.WeChat;
            if (options.WeCom) yield return AppKind.WeCom;
        }
    }

    // One signal for each fixed action. No command lines or executable paths cross the process boundary.
    internal sealed class LaunchSignals : IDisposable
    {
        private readonly List<(EventWaitHandle Signal, RegisteredWaitHandle Wait)> _registrations = new();
        private readonly Dispatcher _dispatcher;
        private volatile bool _disposed;

        internal LaunchSignals(Dispatcher dispatcher, string executable, Action<AppKind> fill, Action exit)
        {
            _dispatcher = dispatcher;
            using var process = Process.GetCurrentProcess();
            Listen(AssistantIntegration.ExitEvent(process.Id), exit);
            foreach (var client in new[] { AppKind.QQ, AppKind.WeChat, AppKind.WeCom })
                Listen(Name(executable, client), () => fill(client));
        }

        internal static string Name(string executable, AppKind client)
        {
            using var sha = SHA256.Create();
            var id = sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(executable).ToUpperInvariant()));
            return @"Local\WechatDuokai.Fill." + BitConverter.ToString(id) + "." + client;
        }

        private void Listen(string name, Action action)
        {
            EventWaitHandle signal = null;
            try
            {
                signal = new EventWaitHandle(false, EventResetMode.AutoReset, name);
                var registration = ThreadPool.RegisterWaitForSingleObject(signal, (_, timedOut) =>
                {
                    if (!timedOut && !_disposed && !_dispatcher.HasShutdownStarted)
                        _dispatcher.BeginInvoke(new Action(() => { if (!_disposed) action(); }));
                }, null, Timeout.Infinite, false);
                _registrations.Add((signal, registration));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException or IOException)
            {
                signal?.Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            foreach (var registration in _registrations)
            {
                registration.Wait.Unregister(null);
                registration.Signal.Dispose();
            }
        }
    }
}
