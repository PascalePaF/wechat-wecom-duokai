using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using WechatDuokai.Core;
using WechatDuokai.Presentation;

namespace WechatDuokai.App
{
    public partial class MainWindow
    {
        internal ClientReading[] SampleClients(params AppDefinition[] clients)
        {
            var readings = new ClientReading[clients.Length];
            var available = Array.ConvertAll(clients, client => client?.IsAvailable == true ? client : null);
            try
            {
                var counts = _instanceManager.GetInstanceCounts(available);
                for (int i = 0; i < counts.Length; i++)
                    if (available[i] != null)
                        readings[i] = new ClientReading(counts[i], counts[i] == 0 ?
                            _instanceManager.GetKnownBackgroundProcessCount(available[i]) : 0);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.GetType().Name);
                for (int i = 0; i < available.Length; i++)
                    if (available[i] != null) readings[i] = new ClientReading(-1);
            }
            return readings;
        }

        private async Task RefreshClientStatusAsync()
        {
            if (_busy || _lifetimeToken.IsCancellationRequested) return;
            if (_refreshing) { _refreshAgain = true; return; }
            _refreshing = true;
            try
            {
                do
                {
                    _refreshAgain = false;
                    var generation = _generation;
                    var clients = new[] { _qq, _weChat, _weCom };
                    var readings = await Task.Run(() => SampleClients(clients));
                    if (_lifetimeToken.IsCancellationRequested || _busy) break;
                    if (generation == _generation) PresentCounts(readings[0], readings[1], readings[2]);
                } while (_refreshAgain);
            }
            finally { _refreshing = false; }
        }

        private sealed class PendingExit(AppDefinition app)
        {
            public AppDefinition Client { get; } = app;
        }

        internal void TrackExit(AppDefinition app) => _pendingExits[app.Kind] = new PendingExit(app);

        internal async Task RefreshPendingExitAsync()
        {
            if (_pendingExits.Count == 0 || _recheckingExit || _lifetimeToken.IsCancellationRequested) return;
            _recheckingExit = true;
            try
            {
                var pending = new System.Collections.Generic.List<PendingExit>(_pendingExits.Values);
                foreach (var item in pending)
                {
                    var app = item.Client;
                    if (!_pendingExits.TryGetValue(app.Kind, out var current) || current != item) continue;
                    try
                    {
                        var complete = await Task.Run(() => _instanceManager.ConfirmExitAsync(app, _lifetimeToken), _lifetimeToken);
                        if (_lifetimeToken.IsCancellationRequested) return;
                        if (!complete || !_pendingExits.TryGetValue(app.Kind, out current) || current != item) continue;
                        _pendingExits.Remove(app.Kind);
                        if (!_busy) SetStatus(app.DisplayName + "已全部退出", "SuccessBrush");
                    }
                    catch (OperationCanceledException) when (_lifetimeToken.IsCancellationRequested) { return; }
                    catch (Exception ex) { Debug.WriteLine(ex.GetType().Name); }
                }
            }
            finally { _recheckingExit = false; }
        }
    }
}
