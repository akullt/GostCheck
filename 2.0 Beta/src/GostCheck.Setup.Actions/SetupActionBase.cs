using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Базовый класс действия: ведёт шаги, обнуляет исключения и пишет журнал
/// без конфиденциальных данных.
/// </summary>
public abstract class SetupActionBase : ISetupAction
{
    private readonly ActionJournal _journal;

    protected SetupActionBase(string name, int relatedCheckNumber, ActionJournal journal,
        ProxySettings? proxy = null, AdminCredential? credential = null)
    {
        Name = name;
        RelatedCheckNumber = relatedCheckNumber;
        _journal = journal;
        Proxy = proxy;
        Credential = credential;
    }

    /// <summary>Настройки прокси, общие с проверками.</summary>
    protected ProxySettings? Proxy { get; }

    /// <summary>Учётные данные для точечного повышения (только в памяти).</summary>
    protected AdminCredential? Credential { get; }

    public string Name { get; }

    public int RelatedCheckNumber { get; }

    public async Task<ActionResult> ExecuteAsync(IProgress<string> progress, CancellationToken ct)
    {
        var steps = new List<string>();

        void Report(string step)
        {
            steps.Add(step);
            progress.Report(step);
        }

        ActionResult result;
        try
        {
            Report("Старт: " + Name);
            result = await ExecuteCoreAsync(Report, ct).ConfigureAwait(false);
            Report(result.Success ? "Готово: " + Name : "Ошибка: " + result.Message);
        }
        catch (OperationCanceledException)
        {
            result = ActionResult.Fail("Операция отменена", steps);
            Report("Операция отменена");
        }
        catch (Exception ex)
        {
            result = ActionResult.Fail("Непредвиденная ошибка: " + ex.Message, steps);
            Report("Непредвиденная ошибка: " + ex.Message);
        }

        var final = new ActionResult(result.Success, result.Message, steps);
        _journal.Add(final, this);
        return final;
    }

    protected abstract Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct);

    /// <summary>Обнуление копии секрета после использования.</summary>
    protected static void ZeroSecret(string? value) => SecretCleaner.Zero(value);
}
