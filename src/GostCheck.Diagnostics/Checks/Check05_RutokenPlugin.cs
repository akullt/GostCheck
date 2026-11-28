using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check05_RutokenPlugin : ICheck
{
    public int Number => 5;
    public string DisplayName => "Рутокен Плагин";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var details = new Dictionary<string, string>();

        var found = FindInstalled(new[] { "Рутокен Плагин" }, excludeFragments: new[] { "Адаптер" });
        sw.Stop();

        if (found.Count > 0)
        {
            var versions = new List<string>();
            foreach (var (name, version) in found)
            {
                versions.Add(string.IsNullOrEmpty(version) ? name : name + " (версия " + version + ")");
            }
            details["Найдено"] = string.Join("; ", versions);
            return Task.FromResult(new CheckResult(
                CheckStatus.Success,
                "Рутокен Плагин установлен",
                sw.Elapsed, details));
        }

        return Task.FromResult(new CheckResult(
            CheckStatus.Fail,
            "Рутокен Плагин не найден среди установленных программ",
            sw.Elapsed, details));
    }

    private static List<(string Name, string Version)> FindInstalled(string[] fragments, string[] excludeFragments)
    {
        var found = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                if (key == null) continue;

                foreach (var sub in key.GetSubKeyNames())
                {
                    using var item = key.OpenSubKey(sub);
                    var name = item?.GetValue("DisplayName") as string;
                    if (string.IsNullOrEmpty(name)) continue;

                    bool excluded = false;
                    foreach (var ex in excludeFragments)
                    {
                        if (name!.IndexOf(ex, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            excluded = true;
                            break;
                        }
                    }
                    if (excluded) continue;

                    bool matched = false;
                    foreach (var frag in fragments)
                    {
                        if (name!.IndexOf(frag, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            matched = true;
                            break;
                        }
                    }
                    if (!matched) continue;

                    var version = item?.GetValue("DisplayVersion") as string ?? string.Empty;
                    var identity = name + "|" + version;
                    if (seen.Add(identity))
                    {
                        found.Add((name!, version));
                    }
                }
            }
        }

        return found;
    }
}
