using GostCheck.Diagnostics;
using GostCheck.Setup.Actions;
using Xunit;

namespace GostCheck.Tests;

public class SetupActionTests
{
    [Fact]
    public void Catalog_ContainsSevenUniqueActionsWithValidCheckNumbers()
    {
        var definitions = SetupActionCatalog.Definitions;

        Assert.Equal(7, definitions.Count);
        Assert.Equal(7, definitions.Select(d => d.Id).Distinct().Count());
        Assert.All(definitions, d =>
        {
            Assert.False(string.IsNullOrWhiteSpace(d.Name));
            Assert.InRange(d.RelatedCheckNumber, 1, 14);
        });
    }

    [Fact]
    public void Catalog_CreatesConcreteActionsForBrowserAndCryptoPro()
    {
        var journal = new ActionJournal();
        var proxy = new ProxySettings();

        var browser = SetupActionCatalog.Create(SetupActionCatalog.Definitions[0], journal, proxy);
        var cryptopro = SetupActionCatalog.Create(
            SetupActionCatalog.Definitions.Single(d => d.Id == "cryptopro"), journal, proxy);

        Assert.IsType<InstallYandexBrowserAction>(browser);
        Assert.IsType<OpenUrlAction>(cryptopro);
    }

    [Fact]
    public void ActionJournal_RecordsResultsWithoutSecrets()
    {
        var journal = new ActionJournal();
        var definition = SetupActionCatalog.Definitions[0];
        var action = SetupActionCatalog.Create(definition, journal, new ProxySettings());

        journal.Add(ActionResult.Ok("установлено"), action);

        string text = journal.BuildText();
        Assert.Contains(definition.Name, text);
        Assert.Contains("установлено", text);
        Assert.Contains("ЖУРНАЛ НАСТРОЙКИ", text);
        Assert.DoesNotContain("password", text, StringComparison.OrdinalIgnoreCase);
    }
}
