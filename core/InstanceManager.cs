using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WechatDuokai.Core
{
    public sealed class InstanceManager
    {
        private readonly IProcessEnvironment _environment;
        private readonly ClientSampler _sampler;
        private readonly IWeComLaunchPolicy _weComLaunchPolicy;
        private readonly ConcurrentDictionary<string, ExitAllResult> _lastExitResults =
            new ConcurrentDictionary<string, ExitAllResult>(StringComparer.OrdinalIgnoreCase);
        private WeComRegistryRecoveryResult _startupRecovery;

        public InstanceManager()
            : this(new WindowsProcessEnvironment(), new WindowsWeComLaunchPolicy())
        {
        }

        public InstanceManager(IProcessEnvironment environment)
            : this(environment, new WindowsWeComLaunchPolicy())
        {
        }

        public InstanceManager(IProcessEnvironment environment, IWeComLaunchPolicy weComLaunchPolicy)
        {
            _environment = environment ?? throw new ArgumentNullException(nameof(environment));
            _sampler = new ClientSampler(_environment);
            _weComLaunchPolicy = weComLaunchPolicy ?? throw new ArgumentNullException(nameof(weComLaunchPolicy));
        }

        public WeComRegistryRecoveryResult RecoverPendingWeComRegistryState()
        {
            try { return _startupRecovery = _weComLaunchPolicy.RecoverPendingSession() ??
                new WeComRegistryRecoveryResult(WeComRegistryRecoveryOutcome.RetryRequired, "企业微信配置读取失败，请重启助手。"); }
            catch (Exception) { return _startupRecovery = new WeComRegistryRecoveryResult(WeComRegistryRecoveryOutcome.RetryRequired,
                "企业微信配置恢复失败，请重启助手。"); }
        }

        public int GetInstanceCount(AppDefinition application) => GetInstanceCounts(application)[0];

        public int[] GetInstanceCounts(params AppDefinition[] applications) => _sampler.Read(applications);

        private static LaunchResult Unavailable(LaunchResult result, AppDefinition application)
        {
            result.Success = false;
            result.AfterCount = ClientSampler.Unknown;
            result.Message = application.DisplayName + "状态暂时无法核实，已暂停补开";
            return result;
        }

        public async Task<LaunchResult> EnsureTargetCountAsync(
            AppDefinition application,
            int targetCount,
            Action<string> reportStatus,
            CancellationToken cancellationToken)
        {
            if (application == null || !application.IsAvailable)
            {
                return new LaunchResult
                {
                    Success = false,
                    RequestedCount = targetCount,
                    Message = "未找到可用的程序文件。"
                };
            }

            targetCount = Math.Max(1, Math.Min(10, targetCount));
            if (application.Kind == AppKind.WeCom && _startupRecovery != null && !_startupRecovery.CanStartNewSession)
                return new LaunchResult { RequestedCount = targetCount, Message = _startupRecovery.Message };
            var result = new LaunchResult
            {
                RequestedCount = targetCount,
                BeforeCount = GetInstanceCount(application)
            };
            if (result.BeforeCount < 0) return Unavailable(result, application);

            if (result.BeforeCount >= targetCount)
            {
                result.Success = true;
                result.AfterCount = result.BeforeCount;
                result.Message = $"{application.DisplayName}已经运行 {result.BeforeCount} 个实例，无需补开。";
                return result;
            }

            if (application.Kind == AppKind.WeCom && targetCount > 2)
            {
                reportStatus?.Invoke("正在启动企业微信…");
            }

            var launchScope = application.Kind == AppKind.WeCom
                ? await Task.Run(() => _weComLaunchPolicy.BeginLaunchSession(targetCount), cancellationToken)
                : EmptyLaunchScope.Instance;

            using (launchScope ?? EmptyLaunchScope.Instance)
            {
                var missing = targetCount - result.BeforeCount;
                for (var index = 0; index < missing; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var currentCount = GetInstanceCount(application);
                    if (currentCount < 0) return Unavailable(result, application);
                    if (currentCount >= targetCount)
                    {
                        break;
                    }

                    reportStatus?.Invoke($"正在准备第 {currentCount + 1} 个{application.DisplayName}实例…");

                    var processIds = GetApplicationProcessIds(application);
                    if (processIds.Count > 0 && application.Kind != AppKind.QQ)
                    {
                        var unlock = await Task.Run(
                            () => WindowsHandleUnlocker.ReleaseSingleInstanceLocks(application.Kind, processIds),
                            cancellationToken);
                        result.ReleasedLockCount += unlock.ClosedHandleCount + (unlock.RemovedLockFile ? 1 : 0);

                        if (application.Kind == AppKind.WeCom)
                        {
                            // Current WeCom needs a short hand-off after its exact exclusive
                            // mutex is closed. This mirrors the sequence verified on 5.0.11.6018.
                            await _environment.DelayAsync(TimeSpan.FromMilliseconds(100), cancellationToken);
                        }
                    }

                    var beforeLaunch = GetInstanceCount(application);
                    if (beforeLaunch < 0) return Unavailable(result, application);
                    if (beforeLaunch >= targetCount) break;
                    cancellationToken.ThrowIfCancellationRequested();
                    _environment.StartApplication(application.ExecutablePath);
                    result.StartedCount++;

                    reportStatus?.Invoke($"已发出启动请求，等待{application.DisplayName}窗口出现…");
                    await WaitForInstanceIncreaseAsync(application, beforeLaunch, cancellationToken);
                }
            }

            result.AfterCount = GetInstanceCount(application);
            if (result.AfterCount < 0) return Unavailable(result, application);
            result.Success = result.AfterCount >= targetCount;
            result.Message = result.Success
                ? $"{application.DisplayName}已达到目标数量：{result.AfterCount} 个。"
                :  $"{application.DisplayName}当前 {result.AfterCount} 个，目标 {targetCount} 个";
            return result;
        }

        public async Task<ExitAllResult> ExitAllInstancesAsync(
            AppDefinition application,
            Action<string> reportStatus,
            CancellationToken cancellationToken)
        {
            var result = new ExitAllResult();
            if (application == null || !application.IsAvailable)
            {
                result.Message = "未找到可用的程序文件。";
                return result;
            }

            if (_environment is IClientShutdownEnvironment shutdown)
            {
                result = await ClientShutdownWorkflow.RunAsync(shutdown, _environment, application, reportStatus, cancellationToken);
                RecordExitResult(application, result);
                return result;
            }

            result.BeforeCount = GetInstanceCount(application);
            if (result.BeforeCount < 0) { result.Message = "客户端状态暂时无法核实"; return result; }
            if (result.BeforeCount == 0)
            {
                result.Success = true;
                result.Message = "当前没有正在运行的" + application.DisplayName + "窗口。";
                return result;
            }

            var processIds = GetApplicationProcessIds(application);
            reportStatus?.Invoke("正在退出" + application.DisplayName + "…");
            var closeSummary = await Task.Run(() => _environment.CloseProcesses(
                processIds, application.ExecutablePath, TimeSpan.FromSeconds(2),
                cancellationToken), cancellationToken);

            result.GracefulProcessCount = closeSummary.GracefulExitCount;
            result.ForcedProcessCount = closeSummary.ForcedExitCount;
            result.AccessDeniedProcessCount = closeSummary.AccessDeniedProcessCount;
            // Legacy injected environments still receive a short settling window rather than one stale check.
            for (var sample = 0; sample < 4; sample++)
            {
                result.AfterCount = GetInstanceCount(application);
                if (result.AfterCount == 0) break;
                await _environment.DelayAsync(TimeSpan.FromMilliseconds(250), cancellationToken);
            }
            result.RemainingProcessCount = GetApplicationProcessIds(application).Count;
            result.Success = result.RemainingProcessCount == 0;
            if (result.Success) result.AfterCount = result.AccessDeniedProcessCount = 0;
            result.Message = ClientShutdownWorkflow.FormatResult(application.DisplayName, result, false);
            RecordExitResult(application, result);
            return result;
        }

        // A passive follow-up can update a late result. It must never send another close request.
        public async Task<bool> ConfirmExitAsync(AppDefinition application, CancellationToken token)
        {
            if (!(_environment is IClientShutdownEnvironment shutdown)) return false;
            using (var session = shutdown.BeginClientShutdown(application))
            {
                for (var i = 0; i < 3; i++)
                {
                    if (i > 0) await _environment.DelayAsync(TimeSpan.FromMilliseconds(250), token);
                    var state = await Task.Run(session.Refresh, token);
                    if (state.InspectionFailed || state.UnverifiedProcessCount > 0 || state.Processes.Count != 0)
                        return false;
                }
            }
            RecordExitResult(application, new ExitAllResult { Success = true, WindowCountKnown = true,
                Message = application.DisplayName + "已全部退出" });
            return true;
        }

        private void RecordExitResult(AppDefinition application, ExitAllResult result)
        {
            if (_lastExitResults.Count >= 16) _lastExitResults.Clear();
            _lastExitResults[application.Kind + "|" + application.ExecutablePath] = result;
        }

        internal ExitAllResult GetLastExitResult(AppDefinition application) => application != null &&
            _lastExitResults.TryGetValue(application.Kind + "|" + application.ExecutablePath, out var result) ? result : null;

        public int GetKnownBackgroundProcessCount(AppDefinition application) =>
            _environment is IClientShutdownEnvironment shutdown ? shutdown.GetKnownClientProcessCount(application) : 0;

        public HashSet<int> GetApplicationProcessIds(AppDefinition application)
        {
            var result = new HashSet<int>();
            if (application == null)
            {
                return result;
            }

            var currentSession = _environment.CurrentSessionId;
            foreach (var process in _environment.FindProcesses(application.ProcessNames))
            {
                try
                {
                    if (process.SessionId != currentSession || !process.IsCurrentUser)
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(application.ExecutablePath) &&
                        (string.IsNullOrWhiteSpace(process.ExecutablePath) ||
                         !PathsEqual(process.ExecutablePath, application.ExecutablePath)))
                    {
                        continue;
                    }

                    result.Add(process.Id);
                }
                catch (Exception)
                {
                    // A process can exit or a test snapshot can be incomplete.
                }
            }

            return result;
        }

        private async Task WaitForInstanceIncreaseAsync(AppDefinition application, int previousCount, CancellationToken cancellationToken)
        {
            for (var attempt = 0; attempt < 32; attempt++)
            {
                await _environment.DelayAsync(TimeSpan.FromMilliseconds(250), cancellationToken);
                if (GetInstanceCount(application) > previousCount)
                {
                    // Give the client enough time to establish its single-instance lock before
                    // the next loop tries to release it.
                    var settleDelay = application.Kind == AppKind.WeCom ? 800 : 350;
                    await _environment.DelayAsync(TimeSpan.FromMilliseconds(settleDelay), cancellationToken);
                    return;
                }
            }
        }

        internal static bool PathsEqual(string left, string right)
        {
            try
            {
                return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private sealed class EmptyLaunchScope : IDisposable
        {
            internal static readonly EmptyLaunchScope Instance = new EmptyLaunchScope();

            public void Dispose()
            {
            }
        }

    }
}
