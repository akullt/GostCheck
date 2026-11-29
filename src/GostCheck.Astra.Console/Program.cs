using GostCheck.Astra.Diagnostics;

var checks = CheckCatalog.CreateAll();
var runner = new CheckRunner(checks,
    new Progress<(int Number, CheckResult Result)>(r =>
        Console.WriteLine($"{r.Number:D2} {checks[r.Number - 1].DisplayName}: {r.Result.Status} - {r.Result.Message}")));

Console.WriteLine("=== GostCheck: диагностика АРМ Astra Linux ===");
Console.WriteLine();

var results = await runner.RunAllAsync(CancellationToken.None);

Console.WriteLine();
Console.WriteLine("=== Итоги ===");
int success = 0, fail = 0, skipped = 0;
for (int i = 0; i < checks.Count; i++)
{
    var result = results[i];
    Console.WriteLine($"{checks[i].Number:D2}. {checks[i].DisplayName,-42} [{result.Status}] {result.Message}");
    switch (result.Status)
    {
        case CheckStatus.Success: success++; break;
        case CheckStatus.Fail: fail++; break;
        default: skipped++; break;
    }
}

Console.WriteLine();
Console.WriteLine($"Пройдено: {success}, не пройдено: {fail}, пропущено: {skipped}");
Console.WriteLine(fail == 0 && skipped == 0
    ? "АРМ ГОТОВА К РАБОТЕ"
    : "АРМ НЕ ГОТОВА К РАБОТЕ. Сформируйте отчёт и обратитесь в поддержку.");

try
{
    string report = TxtReportWriter.BuildReport(checks, results);
    string path = Path.Combine(Path.GetTempPath(),
        "GostCheck_Report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
    File.WriteAllText(path, report, System.Text.Encoding.UTF8);
    Console.WriteLine("Отчёт сохранён: " + path);
}
catch (Exception ex)
{
    Console.WriteLine("Не удалось сохранить отчёт: " + ex.Message);
}

return 0;
