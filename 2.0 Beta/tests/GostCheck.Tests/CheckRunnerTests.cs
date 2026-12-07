using GostCheck.Diagnostics;
using Xunit;

namespace GostCheck.Tests;

/// <summary>Тесты устойчивости оркестратора к ошибкам и отмене.</summary>
public class CheckRunnerTests
{
    [Fact]
    public async Task RunAllAsync_ConvertsExceptionToFailAndKeepsOtherResults()
    {
        var bad = new FakeCheck(1, false, ct => throw new InvalidOperationException("boom"));
        var good = new FakeCheck(2, false, _ => Task.FromResult(Ok()));

        var results = await new CheckRunner(new ICheck[] { bad, good })
            .RunAllAsync(CancellationToken.None);

        Assert.Equal(CheckStatus.Fail, results[0].Status);
        Assert.Contains("boom", results[0].Message);
        Assert.Equal(CheckStatus.Success, results[1].Status);
    }

    [Fact]
    public async Task RunAllAsync_HandlesChecksWithGappedNumbers()
    {
        var results = await new CheckRunner(new ICheck[]
        {
            new FakeCheck(5, false, _ => Task.FromResult(Ok()))
        })
            .RunAllAsync(CancellationToken.None);
        Assert.Single(results);
        Assert.Equal(CheckStatus.Success, results[0].Status);
    }

    [Fact]
    public async Task RunAllAsync_ReportsCancellationAsFail()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var check = new FakeCheck(1, false,
            ct => Task.FromException<CheckResult>(new OperationCanceledException(ct)));

        var results = await new CheckRunner(new[] { check }).RunAllAsync(cts.Token);

        Assert.Equal(CheckStatus.Fail, results[0].Status);
        Assert.Equal("Отменено", results[0].Message);
    }

    [Fact]
    public async Task RunCheckAsync_RunsOnlyRequestedCheck()
    {
        int secondRuns = 0;
        var first = new FakeCheck(1, false, _ => Task.FromResult(Ok()));
        var second = new FakeCheck(2, false, _ =>
        {
            secondRuns++;
            return Task.FromResult(Ok());
        });

        var result = await new CheckRunner(new[] { first, second })
            .RunCheckAsync(2, CancellationToken.None);

        Assert.Equal(CheckStatus.Success, result.Status);
        Assert.Equal(1, secondRuns);
    }

    [Fact]
    public async Task RunCheckAsync_ThrowsForUnknownNumber()
    {
        var runner = new CheckRunner(new[] { new FakeCheck(1, false, _ => Task.FromResult(Ok())) });

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            runner.RunCheckAsync(99, CancellationToken.None));
    }

    [Fact]
    public async Task RunAllAsync_PublishesProgressForEveryCheck()
    {
        var seen = new List<int>();
        var progress = new SyncProgress(x => seen.Add(x.Number));
        var checks = new ICheck[]
        {
            new FakeCheck(1, false, _ => Task.FromResult(Ok())),
            new FakeCheck(2, false, _ => Task.FromResult(Ok())),
        };

        await new CheckRunner(checks, progress).RunAllAsync(CancellationToken.None);

        Assert.Equal(new[] { 1, 2 }, seen.OrderBy(x => x));
    }

    [Fact]
    public async Task NetworkChecks_RunConcurrently()
    {
        var firstDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondDone = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var checks = new ICheck[]
        {
            new FakeCheck(1, true, async _ =>
            {
                firstDone.TrySetResult(true);
                await Task.WhenAny(secondDone.Task, Task.Delay(3000));
                Assert.True(secondDone.Task.IsCompletedSuccessfully,
                    "сетевые проверки должны выполняться параллельно");
                return Ok();
            }),
            new FakeCheck(2, true, async _ =>
            {
                secondDone.TrySetResult(true);
                await Task.WhenAny(firstDone.Task, Task.Delay(3000));
                Assert.True(firstDone.Task.IsCompletedSuccessfully,
                    "сетевые проверки должны выполняться параллельно");
                return Ok();
            }),
        };

        var run = new CheckRunner(checks).RunAllAsync(CancellationToken.None);
        var completed = await Task.WhenAny(run, Task.Delay(5000));
        Assert.Same(run, completed);

        var results = await run;
        Assert.All(results, r => Assert.Equal(CheckStatus.Success, r.Status));
    }

    private static CheckResult Ok()
        => new(CheckStatus.Success, "ok", TimeSpan.Zero, new Dictionary<string, string>());

    private sealed class SyncProgress : IProgress<(int Number, CheckResult Result)>
    {
        private readonly Action<(int Number, CheckResult Result)> _report;
        public SyncProgress(Action<(int Number, CheckResult Result)> report) => _report = report;
        public void Report((int Number, CheckResult Result) value) => _report(value);
    }

    private sealed class FakeCheck : ICheck
    {
        private readonly Func<CancellationToken, Task<CheckResult>> _run;

        public FakeCheck(int number, bool isNetwork, Func<CancellationToken, Task<CheckResult>> run)
        {
            Number = number;
            IsNetwork = isNetwork;
            _run = run;
        }

        public int Number { get; }
        public string DisplayName => "Тестовая проверка";
        public bool IsNetwork { get; }
        public Task<CheckResult> ExecuteAsync(CancellationToken ct) => _run(ct);
    }
}
