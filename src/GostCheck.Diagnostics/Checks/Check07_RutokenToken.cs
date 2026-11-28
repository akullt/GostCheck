using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Management;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check07_RutokenToken : ICheck
{
    public int Number => 7;
        // ТЗ п. 7: ключ Рутокен ЭЦП 3.0 подключён по USB
    public string DisplayName => "Рутокен ЭЦП 3.0 (подключение по USB)";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var details = new Dictionary<string, string>();

        try
        {
            var found = new List<string>();
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID, Status FROM Win32_PnPEntity " +
                "WHERE PNPDeviceID LIKE '%VID_0A89%' OR Name LIKE '%Rutoken%'");

            using var results = searcher.Get();
            foreach (var o in results)
            {
                using (o)
                {
                    var name = o["Name"]?.ToString() ?? "";
                    var id = o["PNPDeviceID"]?.ToString() ?? "";
                    var status = o["Status"]?.ToString() ?? "";
                    found.Add(name + " [" + id + "] Status=" + status);
                }
            }
            sw.Stop();

            if (found.Count > 0)
            {
                details["Устройства"] = string.Join("; ", found);
                return Task.FromResult(new CheckResult(CheckStatus.Success,
                    "Рутокен подключён к USB-порту (найдено устройств: " + found.Count + ")",
                    sw.Elapsed, details));
            }

            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Ключ Рутокен не обнаружен в USB-портах — подключите ключ к АРМ",
                sw.Elapsed, details));
        }
        catch (Exception ex)
        {
            sw.Stop();
            details["Ошибка"] = ex.Message;
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Не удалось опросить USB-устройства: " + ex.Message, sw.Elapsed, details));
        }
    }
}
