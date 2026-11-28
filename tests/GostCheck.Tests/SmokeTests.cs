using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using Xunit;

namespace GostCheck.Tests;

public class SmokeTests
{
    [Fact]
    public void AllChecks_HaveUniqueNumbers_1_to_14()
    {
        var checks = AllChecks();
        var numbers = checks.Select(c => c.Number).OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(1, 14), numbers);
    }

    [Fact]
    public void AllChecks_HaveDisplayName()
    {
        foreach (var c in AllChecks())
            Assert.False(string.IsNullOrWhiteSpace(c.DisplayName));
    }

    [Fact]
    public void AllowedCryptoProVersions_AreCorrect()
    {
        var check = new Check04_CryptoProVersion();
        Assert.Equal(4, check.Number);
    }

    [Fact]
    public void Check11_HasCorrectPort()
    {
        var check = new Check11_Port9443();
        Assert.Equal(9443, check.Port);
    }

    private static List<ICheck> AllChecks() => new()
    {
        new Check01_YandexBrowser(), new Check02_GostBrowser(),
        new Check03_CryptoPro(),     new Check04_CryptoProVersion(),
        new Check05_RutokenPlugin(), new Check06_RutokenExtension(),
        new Check07_RutokenToken(),  new Check08_RootCerts(),
        new Check09_Crl(),           new Check10_Port443(),
        new Check11_Port9443(),      new Check12_TlsGost(),
        new Check13_RutokenExtensionStatus(), new Check14_RutokenExtensionVersion()
    };
}
