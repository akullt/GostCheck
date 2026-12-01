using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using Xunit;

namespace GostCheck.Tests;

[Trait("Group", "NoAgent")]
public class SmokeTests
{
    [Fact]
    public void AllChecks_HaveUniqueNumbers_1_to_14()
    {
        var checks = AllChecks();
        var numbers = checks.Select(c => c.Number).OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(1, 14), numbers);
    }

    [Fact]
    public void AllChecks_HaveDisplayName()
    {
        foreach (var c in AllChecks())
            Assert.False(string.IsNullOrWhiteSpace(c.DisplayName));
    }

    [Fact]
    public void AllowedCryptoProVersions_AreCorrect()
    {
        var check = new Check04_CryptoProVersion();
        Assert.Equal(4, check.Number);
    }

    [Fact]
    public void Check11_HasCorrectPort()
    {
        var check = new Check11_Port9443();
        Assert.Equal(9443, check.Port);
    }

    [Fact]
    public async Task CheckRunner_NotifiesAboutStartedCheck()
    {
        var events = new List<string>();
        var check = new FakeCheck(1, () =>
        {
            events.Add("execute");
            return Task.FromResult(new CheckResult(CheckStatus.Success, "ok",
                TimeSpan.Zero, new Dictionary<string, string>()));
        });

        var runner = new CheckRunner(new[] { check }, null, n => events.Add($"start:{n}"));
        await runner.RunAllAsync(CancellationToken.None);

        Assert.Equal(new[] { "start:1", "execute" }, events);
    }

    private static List<ICheck> AllChecks() => CheckCatalog.CreateAll().ToList();

    private sealed class FakeCheck : ICheck
    {
        private readonly Func<Task<CheckResult>> _execute;

        public FakeCheck(int number, Func<Task<CheckResult>> execute)
        {
            Number = number;
            _execute = execute;
        }

        public int Number { get; }
        public string DisplayName => "Тестовая проверка";
        public bool IsNetwork => false;
        public Task<CheckResult> ExecuteAsync(CancellationToken ct) => _execute();
    }
}
