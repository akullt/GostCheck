namespace GostCheck.Astra.Diagnostics;

public enum CheckStatus { Success, Fail, Skipped, Running }

public sealed record CheckResult(
    CheckStatus Status,
    string Message,
    TimeSpan Duration,
    IReadOnlyDictionary<string, string> Details);

public interface ICheck
{
    /// <summary>Номер чека в ТЗ (1..12).</summary>
    int Number { get; }

    /// <summary>Короткое название для диода.</summary>
    string DisplayName { get; }

    /// <summary>Сетевые чеки можно выполнять параллельно.</summary>
    bool IsNetwork { get; }

    Task<CheckResult> ExecuteAsync(CancellationToken ct);
}
