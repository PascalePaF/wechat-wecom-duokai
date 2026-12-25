using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WechatDuokai.Core
{
    // One process enumeration and at most one parent table for the whole batch.
    // A negative result is deliberately distinct from a confirmed empty client.
    internal sealed class ClientSampler(IProcessEnvironment environment)
    {
        internal const int Unknown = -1;

        public int[] Read(AppDefinition[] clients)
        {
            var result = new int[clients.Length];
            var names = clients.Where(x => x != null).SelectMany(x => x.ProcessNames)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (names.Length == 0) return result;
            var session = environment.CurrentSessionId;
            var processes = environment.FindProcesses(names);
            IReadOnlyDictionary<int, int> parents = null;
            for (var i = 0; i < clients.Length; i++)
            {
                var client = clients[i];
                if (client == null) continue;
                var ids = new HashSet<int>();
                foreach (var process in processes)
                {
                    if (process.SessionId != session) continue;
                    if (process.InspectionUnavailable || (process.IsCurrentUser && string.IsNullOrWhiteSpace(process.ExecutablePath)))
                    {
                        if (string.IsNullOrEmpty(process.ProcessName) ||
                            client.ProcessNames.Contains(process.ProcessName, StringComparer.OrdinalIgnoreCase))
                        {
                            result[i] = Unknown;
                            break;
                        }
                        continue;
                    }
                    if (!process.IsCurrentUser) continue;
                    if (string.IsNullOrWhiteSpace(client.ExecutablePath))
                    {
                        var name = process.ProcessName ?? Path.GetFileNameWithoutExtension(process.ExecutablePath);
                        if (!client.ProcessNames.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                    }
                    else if (!InstanceManager.PathsEqual(process.ExecutablePath, client.ExecutablePath)) continue;
                    ids.Add(process.Id);
                }
                if (result[i] == Unknown || ids.Count == 0) continue;

                parents ??= environment.GetParentProcessMap() ?? new Dictionary<int, int>();
                if (ids.Any(id => !parents.ContainsKey(id))) { result[i] = Unknown; continue; }
                var roots = ids.Count(id => !ids.Contains(parents[id]));
                result[i] = roots == 0 ? Unknown : roots;
            }
            return result;
        }
    }
}
