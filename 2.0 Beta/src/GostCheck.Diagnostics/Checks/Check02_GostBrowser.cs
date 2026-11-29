using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check02_GostBrowser : ICheck
{
    public int Number => 2;
    public string DisplayName => "ГОСТ в Яндекс Браузере";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        var localState = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data", "Local State");

        if (!File.Exists(localState))
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Файл Local State Яндекс Браузера не найден", TimeSpan.Zero, details));
        }

        int enabled;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(localState));
            if (!doc.RootElement.TryGetProperty("ssl", out var ssl) ||
                !ssl.TryGetProperty("tlsgost", out var tg) ||
                tg.ValueKind != JsonValueKind.Object ||
                !tg.TryGetProperty("enabled", out var en) ||
                en.ValueKind != JsonValueKind.Number)
            {
                return Task.FromResult(new CheckResult(CheckStatus.Fail,
                    "Поле ssl.tlsgost.enabled не найдено — откройте Настройки → Системные → Сеть, переключите галочку ГОСТ и закройте браузер, затем повторите прогон",
                    TimeSpan.Zero, details));
            }

            enabled = en.GetInt32();
        }
        catch (Exception ex)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Не удалось разобрать Local State: " + ex.Message, TimeSpan.Zero, details));
        }

        details["ssl.tlsgost.enabled"] = enabled.ToString();

        if (enabled == 1)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Success,
                "ГОСТ-режим включён (галочка «Шифрование по ГОСТ» активна)", TimeSpan.Zero, details));
        }

        return Task.FromResult(new CheckResult(CheckStatus.Fail,
            "ГОСТ-режим выключен — включите галочку в Настройки → Системные → Сеть («Подключаться к сайтам, использующим шифрование по ГОСТ»)",
            TimeSpan.Zero, details));
    }
}
