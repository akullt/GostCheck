using System.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Открывает страницу загрузки КриптоПро CSP во внешнем браузере.</summary>
public sealed class OpenUrlAction : SetupActionBase
{
    private const string DownloadUrl = "https://cryptopro.ru/downloads";

    public OpenUrlAction(ActionDefinition definition, ActionJournal journal)
        : base(definition.Name, definition.RelatedCheckNumber, journal)
    {
    }

    protected override Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        report("Открытие " + DownloadUrl);
        try
        {
            Process.Start(new ProcessStartInfo(DownloadUrl) { UseShellExecute = true });
            return Task.FromResult(ActionResult.Ok(
                "Страница загрузки КриптоПро открыта. Установка CSP выполняется пользователем."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(ActionResult.Fail("Не удалось открыть страницу: " + ex.Message));
        }
    }
}
