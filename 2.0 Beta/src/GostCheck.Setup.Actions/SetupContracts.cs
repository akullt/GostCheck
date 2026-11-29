namespace GostCheck.Setup.Actions;

/// <summary>Результат одного действия настройки.</summary>
public sealed record ActionResult(bool Success, string Message, IReadOnlyList<string> Steps)
{
    public static ActionResult Ok(string message, IEnumerable<string>? steps = null)
        => new(true, message, (steps ?? Array.Empty<string>()).ToList());

    public static ActionResult Fail(string message, IEnumerable<string>? steps = null)
        => new(false, message, (steps ?? Array.Empty<string>()).ToList());
}

/// <summary>Действие настройки, связанное с одной или несколькими проверками.</summary>
public interface ISetupAction
{
    string Name { get; }

    /// <summary>Номер проверки, которую нужно повторить после успешного действия.</summary>
    int RelatedCheckNumber { get; }

    Task<ActionResult> ExecuteAsync(IProgress<string> progress, CancellationToken ct);
}

/// <summary>Запись журнала настройки (без конфиденциальных данных).</summary>
public sealed record ActionLogEntry(DateTime At, string Action, bool Success, string Message);

/// <summary>Журнал выполненных действий; если доступен, добавляется в отчёт.</summary>
public sealed class ActionJournal
{
    private readonly object _gate = new();
    private readonly List<ActionLogEntry> _entries = new();

    public IReadOnlyList<ActionLogEntry> Entries
    {
        get { lock (_gate) return _entries.ToList(); }
    }

    public void Add(ActionResult result, ISetupAction action)
    {
        lock (_gate)
            _entries.Add(new ActionLogEntry(DateTime.Now, action.Name, result.Success, result.Message));
    }

    public string BuildText()
    {
        lock (_gate)
        {
            if (_entries.Count == 0) return string.Empty;
            var lines = new List<string> { "----------------------------------------", "ЖУРНАЛ НАСТРОЙКИ" };
            foreach (var e in _entries)
                lines.Add($"{e.At:dd.MM.yyyy HH:mm:ss} | {e.Action} | {(e.Success ? "успешно" : "ошибка")} | {e.Message}");
            return string.Join(Environment.NewLine, lines);
        }
    }
}
