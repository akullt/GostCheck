using GostCheck.Diagnostics.Checks;

namespace GostCheck.Diagnostics;

/// <summary>
/// Единый каталог всех 14 проверок. Используется консолью, тестами и GUI,
/// чтобы список проверок не расходился между точками входа.
/// </summary>
public static class CheckCatalog
{
    public static IReadOnlyList<ICheck> CreateAll() => new ICheck[]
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
}
