using GostCheck.Astra.Diagnostics.Checks;

namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Единый каталог всех 14 проверок. Используется консолью, тестами и GUI,
/// чтобы список проверок не расходился между точками входа.
/// </summary>
public static class CheckCatalog
{
    /// <summary>
    /// Создаёт проверки и передаёт настройки прокси сетевым чекам. Один и тот же
    /// экземпляр <see cref="ProxySettings"/> используется всеми проверками,
    /// поэтому изменения вкладки прокси видны сразу.
    /// </summary>
    public static IReadOnlyList<ICheck> CreateAll(ProxySettings? proxy = null)
    {
        IReadOnlyList<ICheck> checks = new ICheck[]
        {
            new Check01_YandexBrowser(),
            new Check02_GostBrowser(),
            new Check03_CryptoPro(),
            new Check04_CryptoProVersion(),
            new Check05_RutokenPlugin(),
            new Check06_RutokenExtension(),
            new Check07_RutokenToken(),
            new Check08_RootCerts(),
            new Check09_Crl(),
            new Check10_Port443(),
            new Check11_Port9443(),
            new Check12_TlsGost(),
            new Check13_RutokenExtensionStatus(),
            new Check14_RutokenExtensionVersion(),
        };

        if (proxy != null)
        {
            foreach (var check in checks)
            {
                if (check is IProxyAware aware)
                    aware.Proxy = proxy;
            }
        }

        return checks;
    }
}
