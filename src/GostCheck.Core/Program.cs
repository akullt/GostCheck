using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using System.Collections.Generic;

var checks = new List<ICheck>
{
    new Check01_YandexBrowser(),
    new Check02_GostBrowser(),
    new Check03_CryptoPro(),
    new Check04_CryptoProVersion(),
    new Check05_RutokenPlugin(),
    new Check06_RutokenExtension(),
    new Check07_RutokenToken(),
    new Check08_RootCerts(),
    new Check09_Crl(),
    new Check10_Port443(),
    new Check11_Port9443(),
    new Check12_TlsGost(),
    new Check13_RutokenExtensionStatus(),
    new Check14_RutokenExtensionVersion(),
};

var runner = new CheckRunner(checks,
    new Progress<(int Number, CheckResult Result)>(r =>
        Console.WriteLine($"{r.Number:D2} {checks[r.Number - 1].DisplayName}: {r.Result.Status} - {r.Result.Message}")));

Console.WriteLine("=== Запуск тестов АРМ (PSB Corporate) ===");
Console.WriteLine();

var results = await runner.RunAllAsync(CancellationToken.None);

Console.WriteLine();
Console.WriteLine("=== Итоги ===");

int success = 0, fail = 0, skipped = 0;
foreach (var c in checks)
{
    var r = results[c.Number - 1];
    Console.WriteLine($"{c.Number:D2}. {c.DisplayName,-30} [{r.Status}] {r.Message}");
    switch (r.Status)
    {
        case CheckStatus.Success: success++; break;
        case CheckStatus.Fail: fail++; break;
        default: skipped++; break;
    }
}

Console.WriteLine();
Console.WriteLine("Пройдено: " + success + ", не пройдено: " + fail + ", пропущено: " + skipped);

if (fail == 0 && skipped == 0)
{
    Console.WriteLine();
    Console.WriteLine("АРМ ГОТОВА К РАБОТЕ");
}
else
{
    Console.WriteLine();
    Console.WriteLine("АРМ НЕ ГОТОВА К РАБОТЕ. Что сделать:");
    foreach (var c in checks)
    {
        var r = results[c.Number - 1];
        if (r.Status != CheckStatus.Fail) continue;
        Console.WriteLine("- " + c.DisplayName + ": " + r.Message);
    }
}

// Сохранение отчёта в файл
string reportPath;
try
{
    var report = TxtReportWriter.BuildReport(checks, results);
    reportPath = TxtReportWriter.SaveToTemp(report);
    Console.WriteLine();
    Console.WriteLine("Отчёт сохранён: " + reportPath);
}
catch (Exception ex)
{
    Console.WriteLine();
    Console.WriteLine("Не удалось сохранить отчёт: " + ex.Message);
}

Console.WriteLine();
// При перенаправленном вводе (скрипт, CI) консоли нет — ReadKey бросит исключение,
// поэтому в этом случае завершаемся сразу.
if (Console.IsInputRedirected)
{
    Console.WriteLine("Готово.");
}
else
{
    Console.WriteLine("Готово. Нажмите любую клавишу...");
    Console.ReadKey();
}
