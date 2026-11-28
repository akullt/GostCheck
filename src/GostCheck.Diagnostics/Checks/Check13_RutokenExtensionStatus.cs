using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check13_RutokenExtensionStatus : ICheck
{
    public int Number => 13;
        // ТЗ п. 6.2: расширение включено
    public string DisplayName => "Адаптер Рутокен Плагин (включён)";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var found = RutokenExtensionLocator.FindAll();
        var details = new Dictionary<string, string>();

        if (found.Count == 0)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Расширение не установлено — статус проверить нельзя", TimeSpan.Zero, details));
        }

        bool anyEnabled = false;
        bool anyUnknown = false;
        foreach (var e in found)
        {
            var state = RutokenExtensionLocator.GetState(e);
            details[e.Profile] = (state ?? "не удалось определить") + " (версия " + e.Version + ")";
            if (state == "включено") anyEnabled = true;
            if (state == null) anyUnknown = true;
        }

        if (anyEnabled)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Success,
                "Расширение включено", TimeSpan.Zero, details));
        }
        if (anyUnknown)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Расширение установлено, но статус определить не удалось — проверьте вручную",
                TimeSpan.Zero, details));
        }

        return Task.FromResult(new CheckResult(CheckStatus.Fail,
            "Расширение установлено, но отключено — включите его в Яндекс Браузере",
            TimeSpan.Zero, details));
    }
}
