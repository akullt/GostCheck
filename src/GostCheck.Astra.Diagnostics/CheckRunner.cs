namespace GostCheck.Astra.Diagnostics;

public sealed class CheckRunner
{
    private readonly IReadOnlyList<ICheck> _checks;
    private readonly IProgress<(int Number, CheckResult Result)>? _progress;
    private readonly Action<int>? _onCheckStarted;

    /// <summary>
    /// <paramref name="onCheckStarted"/> вызывается перед запуском каждой проверки
    /// и используется GUI для жёлтого мигающего состояния диода.
    /// </summary>
    public CheckRunner(IEnumerable<ICheck> checks,
        IProgress<(int Number, CheckResult Result)>? progress = null,
        Action<int>? onCheckStarted = null)
    {
        _checks = checks.OrderBy(c => c.Number).ToList();
        _progress = progress;
        _onCheckStarted = onCheckStarted;
    }

    public IReadOnlyList<ICheck> Checks => _checks;

    public async Task<IReadOnlyList<CheckResult>> RunAllAsync(CancellationToken ct)
    {
        var results = new CheckResult[_checks.Count];
        var network = _checks.Where(c => c.IsNetwork).ToList();
        var local = _checks.Where(c => !c.IsNetwork).ToList();

        var networkTask = Task.WhenAll(network.Select(async c =>
        {
            var r = await RunOneAsync(c, ct).ConfigureAwait(false);
            lock (results) results[c.Number - 1] = r;
        }));

        foreach (var c in local)
        {
            var r = await RunOneAsync(c, ct).ConfigureAwait(false);
            results[c.Number - 1] = r;
        }

        await networkTask.ConfigureAwait(false);
        return results;
    }

    private async Task<CheckResult> RunOneAsync(ICheck check, CancellationToken ct)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _onCheckStarted?.Invoke(check.Number);
        CheckResult result;
        try
        {
            result = await check.ExecuteAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = new CheckResult(CheckStatus.Fail, "Отменено", TimeSpan.Zero,
                new Dictionary<string, string>());
        }
        catch (Exception ex)
        {
            result = new CheckResult(CheckStatus.Fail, $"Ошибка: {ex.Message}",
                TimeSpan.Zero, new Dictionary<string, string>());
        }
        sw.Stop();
        _progress?.Report((check.Number, result));
        return result;
    }
}
