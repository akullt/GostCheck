using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Описание кнопки вкладки «Настройка».</summary>
public sealed record ActionDefinition(string Id, string Name, int RelatedCheckNumber, string ToolTip);

/// <summary>
/// Каталог действий. Пока возвращает заглушки; конкретные реализации добавляются
/// на последующих шагах этапа 2–3 плана.
/// </summary>
public static class SetupActionCatalog
{
    public static readonly IReadOnlyList<ActionDefinition> Definitions = new[]
    {
        new ActionDefinition("install-browser", "Установить Яндекс браузер", 1,
            "Скачать последнюю версию с официального сайта и установить для пользователя"),
        new ActionDefinition("configure-browser", "Настроить Яндекс браузер", 2,
            "Включить TLS/ГОСТ и расширение «Адаптер Рутокен Плагин»"),
        new ActionDefinition("cryptopro", "КриптоПро", 3,
            "Открыть страницу загрузки КриптоПро CSP"),
        new ActionDefinition("rutoken-plugin", "Рутокен Плагин", 5,
            "Скачать и установить Рутокен Плагин 4.12.2.0 с сайта ДБО"),
        new ActionDefinition("rutoken-extension", "Расширение Адаптер Рутокен", 6,
            "Установить расширение версии 1.1.0.0 в Яндекс Браузер"),
        new ActionDefinition("root-certs", "Корневые сертификаты", 8,
            "Установить корневые сертификаты УЦ в доверенные корневые центры пользователя"),
        new ActionDefinition("crl", "СОС/CRL", 9,
            "Добавить CRL из проверки №9 в промежуточные центры пользователя"),
    };

    public static ISetupAction Create(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy = null, AdminCredential? credential = null)
        => definition.Id switch
        {
            "cryptopro" => new OpenUrlAction(definition, journal),
            "install-browser" => new InstallYandexBrowserAction(definition, journal, proxy, credential),
            "configure-browser" => new ConfigureYandexBrowserAction(definition, journal),
            "rutoken-plugin" => new InstallRutokenPluginAction(definition, journal, proxy, credential),
            "rutoken-extension" => new InstallRutokenExtensionAction(definition, journal, proxy),
            "root-certs" => new InstallRootCertificatesAction(definition, journal, proxy),
            "crl" => new InstallCrlAction(definition, journal, proxy),
            _ => new PendingSetupAction(definition, journal, proxy, credential),
        };

    private sealed class PendingSetupAction : SetupActionBase
    {
        public PendingSetupAction(ActionDefinition definition, ActionJournal journal,
            ProxySettings? proxy, AdminCredential? credential)
            : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
        {
        }

        protected override Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
        {
            report("Реализация действия готовится");
            return Task.FromResult(ActionResult.Fail("Действие ещё не реализовано в 2.0 beta"));
        }
    }
}
