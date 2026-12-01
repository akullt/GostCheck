using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;

namespace GostCheck.Agent;

/// <summary>Общее состояние процесса агента: токен, прокси и текущий прогон.</summary>
public sealed class AgentState
{
    private readonly object _sync = new();
    private RunState? _currentRun;

    public AgentState(AgentOptions options)
    {
        Options = options;
        Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
    }

    public AgentOptions Options { get; }
    public string Token { get; }
    public ProxySettings Proxy { get; } = new();
    public DateTimeOffset LastRequestUtc { get; private set; } = DateTimeOffset.UtcNow;

    public void Touch() => LastRequestUtc = DateTimeOffset.UtcNow;

    public bool IsTokenValid(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        var expected = Encoding.UTF8.GetBytes(Token);
        var actual = Encoding.UTF8.GetBytes(token);
        return expected.Length == actual.Length &&
               CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public RunState? CurrentRun
    {
        get { lock (_sync) return _currentRun; }
    }

    public (RunState? Started, string? ActiveRunId) TryStartRun()
    {
        lock (_sync)
        {
            if (_currentRun is { Completed: false })
                return (null, _currentRun.Id);

            _currentRun = new RunState();
            return (_currentRun, null);
        }
    }

    public RunState? FindRun(string id)
    {
        lock (_sync)
        {
            return _currentRun != null && string.Equals(_currentRun.Id, id, StringComparison.Ordinal)
                ? _currentRun
                : null;
        }
    }

    public void ClearSession()
    {
        lock (_sync)
        {
            _currentRun?.Cts.Cancel();
            _currentRun = null;
        }
        Proxy.Clear();
    }

    public async Task ExecuteRunAsync(RunState run)
    {
        var proxy = CloneProxy(Proxy);
        var checks = CheckCatalog.CreateAll(proxy);

        var progress = new SyncProgress(item =>
        {
            run.Results[item.Number] = item.Result;
        });

        var runner = new CheckRunner(checks, progress, number =>
        {
            run.Results[number] = new CheckResult(CheckStatus.Running, "Выполняется…",
                TimeSpan.Zero, new Dictionary<string, string>());
        });

        try
        {
            var results = await runner.RunAllAsync(run.Cts.Token).ConfigureAwait(false);
            for (int i = 0; i < checks.Count; i++)
            {
                run.Results[checks[i].Number] = results[i];
            }
        }
        catch (Exception ex)
        {
            run.Error = "Внутренняя ошибка агента: " + ex.Message;
        }
        finally
        {
            run.MarkCompleted();
            Touch();
        }
    }

    private static ProxySettings CloneProxy(ProxySettings source) => new()
    {
        Enabled = source.Enabled,
        Host = source.Host,
        Port = source.Port,
        User = source.User,
        Password = source.Password,
    };

    private sealed class SyncProgress : IProgress<(int Number, CheckResult Result)>
    {
        private readonly Action<(int Number, CheckResult Result)> _report;
        public SyncProgress(Action<(int Number, CheckResult Result)> report) => _report = report;
        public void Report((int Number, CheckResult Result) value) => _report(value);
    }
}

/// <summary>Один прогон 14 проверок, результаты хранятся только в памяти.</summary>
public sealed class RunState
{
    private int _completed;

    public string Id { get; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FinishedAt { get; private set; }
    public bool Completed => Volatile.Read(ref _completed) == 1;
    public string? Error { get; set; }
    public CancellationTokenSource Cts { get; } = new();
    public ConcurrentDictionary<int, CheckResult> Results { get; } = new();

    public void MarkCompleted()
    {
        FinishedAt = DateTimeOffset.UtcNow;
        Volatile.Write(ref _completed, 1);
    }
}
