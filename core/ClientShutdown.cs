using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WechatDuokai.Core
{
    // Optional capability: legacy deterministic launch environments need not implement Windows shutdown.
    public interface IClientShutdownEnvironment
    {
        IClientShutdownSession BeginClientShutdown(AppDefinition application);
        int GetKnownClientProcessCount(AppDefinition application);
    }

    public interface IClientShutdownSession : IDisposable
    {
        ClientShutdownState Refresh();
        ProcessCloseSummary CloseCurrentProcesses(TimeSpan gracefulTimeout, CancellationToken cancellationToken);
    }

    public sealed class ClientShutdownState
    {
        public IReadOnlyList<ProcessSnapshot> Processes { get; set; } = new ProcessSnapshot[0];
        public int InstanceCount { get; set; }
        public int VisibleWindowCount { get; set; }
        public bool WindowInspectionSucceeded { get; set; }
        public int UnverifiedProcessCount { get; set; }
        public bool InspectionFailed { get; set; }
    }

    internal static class ClientShutdownWorkflow
    {
        internal static async Task<ExitAllResult> RunAsync(IClientShutdownEnvironment environment,
            IProcessEnvironment clock, AppDefinition application, Action<string> report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = new ExitAllResult();
            using (var session = environment.BeginClientShutdown(application))
            {
                var watch = Stopwatch.StartNew();
                var state = await Task.Run(session.Refresh, cancellationToken);
                result.BeforeCount = state.InstanceCount;
                var consecutiveEmpty = 0;
                var closePasses = 0;
                var readFailures = 0;
                var finalSample = 40;
                for (var sample = 0; ; sample++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // A late exit still needs two confirmation samples. Never send another close
                    // request during this short grace period.
                    if (watch.Elapsed >= TimeSpan.FromSeconds(14)) finalSample = Math.Min(finalSample, sample);
                    var empty = !state.InspectionFailed && state.UnverifiedProcessCount == 0 &&
                                state.Processes.Count == 0;
                    consecutiveEmpty = empty ? consecutiveEmpty + 1 : 0;
                    readFailures = state.InspectionFailed ? readFailures + 1 : 0;
                    if (consecutiveEmpty >= 3) { result.Success = true; break; }
                    if (readFailures >= 3 || sample >= finalSample + 2 ||
                        (sample >= finalSample && !empty && !state.InspectionFailed && state.UnverifiedProcessCount == 0)) break;
                    if (!state.InspectionFailed && state.Processes.Count > 0 && closePasses < 4 && sample < finalSample)
                    {
                        report?.Invoke(closePasses == 0 ? "正在退出" + application.DisplayName + "…"
                            : "正在关闭" + application.DisplayName + "后台…");
                        var timeout = closePasses++ == 0 ? TimeSpan.FromSeconds(3) : TimeSpan.FromMilliseconds(150);
                        var summary = await Task.Run(() => session.CloseCurrentProcesses(timeout, cancellationToken), cancellationToken);
                        result.GracefulProcessCount += summary.GracefulExitCount;
                        result.ForcedProcessCount += summary.ForcedExitCount;
                        result.AccessDeniedProcessCount = summary.AccessDeniedProcessCount;
                    }
                    await clock.DelayAsync(TimeSpan.FromMilliseconds(250), cancellationToken);
                    state = await Task.Run(session.Refresh, cancellationToken);
                }
                // Report the final observed state, not a stale pre-termination process count.
                result.AfterCount = state.WindowInspectionSucceeded ? state.VisibleWindowCount : state.InstanceCount;
                result.RemainingProcessCount = state.Processes.Count;
                result.AccessDeniedProcessCount = Math.Min(result.RemainingProcessCount, result.AccessDeniedProcessCount);
                result.UnverifiedProcessCount = state.UnverifiedProcessCount;
                result.InspectionFailed = state.InspectionFailed;
                result.WindowCountKnown = state.WindowInspectionSucceeded;
                result.Message = FormatResult(application.DisplayName, result, state.WindowInspectionSucceeded);
                return result;
            }
        }

        internal static string FormatResult(string name, ExitAllResult result, bool windowsKnown)
        {
            if (result.Success) return name + "已全部退出";
            if (result.InspectionFailed) return name + "状态读取失败，请重试";
            if (result.RemainingProcessCount == 0)
                return result.UnverifiedProcessCount > 0
                    ? name + " · " + result.UnverifiedProcessCount + " 个进程归属未知"
                    : name + "正在退出…";
            var detail = result.AccessDeniedProcessCount > 0 ? " · 权限不足" : string.Empty;
            if (windowsKnown && result.AfterCount == 0)
                return name + "窗口已关闭，后台运行 " + result.RemainingProcessCount + " 个进程" + detail;
            return windowsKnown
                ? name + "还有 " + result.AfterCount + " 个窗口" + detail
                : name + "还有 " + result.RemainingProcessCount + " 个进程" + detail;
        }
    }
}
