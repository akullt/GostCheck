using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check14_RutokenExtensionVersion : ICheck
{
    public int Number => 14;
        // ТЗ п. 6.3: версия расширения не ниже 1.1.0.0
    public string DisplayName => "Адаптер Рутокен Плагин (версия 1.1.0.0 и выше)";
    public bool IsNetwork => false;

    private static readonly Version Required = new(1, 1, 0, 0);

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var found = RutokenExtensionLocator.FindAll();
        var details = new Dictionary<string, string>();

        if (found.Count == 0)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Расширение не установлено — версию проверить нельзя", TimeSpan.Zero, details));
        }

        Version? best = null;
        foreach (var e in found)
        {
            details[e.Profile] = "версия " + e.Version;
            if (Version.TryParse(e.Version, out var v) && (best == null || v > best))
            {
                best = v;
            }
        }

        if (best == null)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Расширение установлено, но версию определить не удалось — проверьте вручную",
                TimeSpan.Zero, details));
        }

        details["Максимальная версия"] = best.ToString() ?? string.Empty;

        if (best >= Required)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Success,
                "Версия расширения " + best.ToString() + " (требуется не ниже 1.1.0.0)",
                TimeSpan.Zero, details));
        }

        return Task.FromResult(new CheckResult(CheckStatus.Fail,
            "Версия расширения " + best.ToString() + ", а требуется не ниже 1.1.0.0 — обновите Рутокен Плагин",
            TimeSpan.Zero, details));
    }
}
