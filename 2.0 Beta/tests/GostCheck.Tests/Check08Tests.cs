using GostCheck.Diagnostics.Checks;
using Xunit;

namespace GostCheck.Tests;

/// <summary>
/// Проверка 08 не должна засчитывать произвольный сертификат по нечёткому
/// совпадению названия.
/// </summary>
public class Check08Tests
{
    [Theory]
    [InlineData("CN=ПСБ-Лизинг, O=ООО «ПСБ-Лизинг»", false)]
    [InlineData("CN=\"ПАО \"\"Банк ПСБ\"\"\", O=\"ПАО \"\"Банк ПСБ\"\"\"", true)]
    [InlineData("CN=Банк ПСБ", true)]
    [InlineData("CN=Корневой Сертификат УЦ Банка", true)]
    public void BankRootFragments_DoNotMatchArbitraryNames(string subject, bool expected)
    {
        Assert.Equal(expected, Check08_RootCerts.Matches(subject, Check08_RootCerts.BankRootFragments));
    }

    [Theory]
    [InlineData("CN=УЦ Минцифры России", true)]
    [InlineData("CN=Минкомсвязь России", true)]
    [InlineData("CN=Банк ПСБ", false)]
    public void MincifryFragments_MatchOnlyMinistryRoots(string subject, bool expected)
    {
        Assert.Equal(expected, Check08_RootCerts.Matches(subject, Check08_RootCerts.MincifryFragments));
    }

    [Fact]
    public void ExpectedFragments_DoNotContainBarePsbMarker()
    {
        Assert.DoesNotContain("ПСБ", Check08_RootCerts.ExpectedFragments);
    }
}
