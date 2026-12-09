using GostCheck.Diagnostics;
using Xunit;

namespace GostCheck.Tests;

/// <summary>Тесты новых и пограничных сценариев генератора отчёта.</summary>
[Trait("Group", "NoAgent")]
public class TxtReportWriterTests
{
    [Fact]
    public void BuildReport_HandlesMissingResultsWithoutCrash()
    {
        var checks = new ICheck[] { new FakeCheck(1), new FakeCheck(2) };
        var results = new[] { Ok() };

        var report = TxtReportWriter.BuildReport(checks, results);

        Assert.Contains("01.", report);
        Assert.Contains("02.", report);
        Assert.Contains("СЕРЫЙ (не проверялся)", report);
    }

    [Fact]
    public void BuildReport_ContainsVerdictForFailures()
    {
        var checks = new ICheck[] { new FakeCheck(1), new FakeCheck(2) };
        var results = new[]
        {
            Ok(),
            new CheckResult(CheckStatus.Fail, "нет ключа", TimeSpan.Zero,
                new Dictionary<string, string> { ["Hint"] = "подключите токен" }),
        };

        var report = TxtReportWriter.BuildReport(checks, results);

        Assert.Contains("АРМ НЕ ГОТОВА К РАБОТЕ", report);
        Assert.Contains("нет ключа", report);
        Assert.Contains("подключите токен", report); // детали только в отчёте
    }

    [Fact]
    public void BuildReport_DoesNotIncludeProxyCredentials()
    {
        var checks = new ICheck[] { new FakeCheck(1) };
        var results = new[]
        {
            new CheckResult(CheckStatus.Success, "ok", TimeSpan.Zero,
                new Dictionary<string, string>
                {
                    ["Прокси"] = "proxy.company.local:8080",
                    ["User"] = "secret-user",
                    ["Password"] = "secret-password",
                }),
        };

        var report = TxtReportWriter.BuildReport(checks, results);

        Assert.DoesNotContain("secret-user", report);
        Assert.DoesNotContain("secret-password", report);
    }

    [Fact]
    public void BuildReport_DoesNotIncludeCustomerAttribution()
    {
        var checks = new ICheck[] { new FakeCheck(1) };
        var report = TxtReportWriter.BuildReport(checks, new[] { Ok() });

        Assert.DoesNotContain("Заказчик", report);
        Assert.DoesNotContain("ПАО", report);
        Assert.DoesNotContain("corporate@psbank.ru", report);
        Assert.DoesNotContain("8 800 222 00 05", report);
    }

    [Fact]
    public void BuildReport_SuccessVerdictWhenAllChecksPass()
    {
        var checks = new ICheck[] { new FakeCheck(1), new FakeCheck(2) };
        var report = TxtReportWriter.BuildReport(checks, new[] { Ok(), Ok() });

        Assert.Contains("АРМ ГОТОВА К РАБОТЕ", report);
        Assert.Contains("Пройдено: 2", report);
    }

    private static CheckResult Ok()
        => new(CheckStatus.Success, "ok", TimeSpan.Zero, new Dictionary<string, string>());

    private sealed class FakeCheck : ICheck
    {
        public FakeCheck(int number) => Number = number;
        public int Number { get; }
        public string DisplayName => "Проверка " + Number;
        public bool IsNetwork => false;
        public Task<CheckResult> ExecuteAsync(CancellationToken ct) => Task.FromResult(Ok());
    }
}
