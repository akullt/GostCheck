using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Пиктограмма кнопки вкладки «Настройка».</summary>
public enum SetupIcon
{
    Browser,
    Settings,
    Shield,
    Driver,
    Plugin,
    Extension,
    Certificate,
    Crl,
}

/// <summary>Описание кнопки вкладки «Настройка».</summary>
public sealed record ActionDefinition(
    string Id,
    string Name,
    string ShortName,
    string Group,
    SetupIcon Icon,
    int RelatedCheckNumber,
    string ToolTip,
    bool RequiresConfirmation,
    bool ExcludeFromRecommendation = false);

/// <summary>Каталог действий настройки.</summary>
public static class SetupActionCatalog
{
    public static readonly IReadOnlyList<ActionDefinition> Definitions = new[]
    {
        new ActionDefinition("install-browser", "Установить Яндекс браузер", "Яндекс Браузер",
            "Браузер", SetupIcon.Browser, 1,
            "Скачать последнюю версию с официального сайта Яндекса и установить для пользователя", true),
        new ActionDefinition("configure-browser", "Настроить Яндекс браузер", "Настроить браузер",
            "Браузер", SetupIcon.Settings, 2,
            "Включить TLS/ГОСТ и расширение «Адаптер Рутокен Плагин» (с резервной копией)", true),
        new ActionDefinition("cryptopro", "КриптоПро", "КриптоПро",
            "Криптография и токен", SetupIcon.Shield, 3,
            "Скачать и тихо установить КриптоПро CSP 5.0.13000 (R3) без личного кабинета",
            false, ExcludeFromRecommendation: true),
        new ActionDefinition("rutoken-drivers", "Установить драйверы Рутокен", "Драйверы Рутокен",
            "Криптография и токен", SetupIcon.Driver, 7,
            "Скачать и установить драйверы Рутокен ЭЦП 3.0 с сайта производителя", true,
            ExcludeFromRecommendation: true),
        new ActionDefinition("rutoken-plugin", "Рутокен Плагин", "Рутокен Плагин",
            "Криптография и токен", SetupIcon.Plugin, 5,
            "Скачать и установить Рутокен Плагин 4.12.2.0 с сайта ДБО", true),
        new ActionDefinition("rutoken-extension", "Расширение Адаптер Рутокен", "Расширение Рутокен",
            "Криптография и токен", SetupIcon.Extension, 6,
            "Установить расширение версии 1.1.0.0 из CRX в Яндекс Браузер", true),
        new ActionDefinition("root-certs", "Корневые сертификаты", "Корневые сертификаты",
            "Сертификаты и сеть", SetupIcon.Certificate, 8,
            "Установить корневые сертификаты УЦ в доверенные корневые центры пользователя", true),
        new ActionDefinition("crl", "СОС/CRL", "СОС/CRL",
            "Сертификаты и сеть", SetupIcon.Crl, 9,
            "Добавить CRL из проверки №9 в промежуточные центры пользователя", true),
    };

    public static ISetupAction Create(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy = null, AdminCredential? credential = null)
        => definition.Id switch
        {
            "cryptopro" => new InstallCryptoProAction(definition, journal, proxy, credential),
            "install-browser" => new InstallYandexBrowserAction(definition, journal, proxy, credential),
            "configure-browser" => new ConfigureYandexBrowserAction(definition, journal),
            "rutoken-drivers" => new InstallRutokenDriversAction(definition, journal, proxy, credential),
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
