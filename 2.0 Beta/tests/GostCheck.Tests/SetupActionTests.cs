using System.Text.Json.Nodes;
using GostCheck.Diagnostics;
using GostCheck.Setup.Actions;
using Xunit;

namespace GostCheck.Tests;

public class SetupActionTests
{
    [Fact]
    public void Catalog_ContainsEightUniqueActionsWithValidCheckNumbers()
    {
        var definitions = SetupActionCatalog.Definitions;

        Assert.Equal(8, definitions.Count);
        Assert.Equal(8, definitions.Select(d => d.Id).Distinct().Count());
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

        var drivers = SetupActionCatalog.Create(
            SetupActionCatalog.Definitions.Single(d => d.Id == "rutoken-drivers"), journal, proxy);

        Assert.IsType<InstallYandexBrowserAction>(browser);
        Assert.IsType<OpenUrlAction>(cryptopro);
        Assert.IsType<InstallRutokenDriversAction>(drivers);
    }

    [Fact]
    public void Catalog_CreatesConcreteImplementationForEveryButton()
    {
        var journal = new ActionJournal();
        var proxy = new ProxySettings();

        foreach (var definition in SetupActionCatalog.Definitions)
        {
            var action = SetupActionCatalog.Create(definition, journal, proxy);
            Assert.DoesNotContain("Pending", action.GetType().Name);
            Assert.Equal(definition.Name, action.Name);
            Assert.Equal(definition.RelatedCheckNumber, action.RelatedCheckNumber);
        }
    }

    [Fact]
    public void BrowserConfigHelper_EnablesGostWithoutLosingOtherSettings()
    {
        const string json = "{\"ssl\":{\"other\":true},\"browser\":{\"theme\":\"dark\"}}";

        var updated = JsonNode.Parse(BrowserConfigHelper.EnableGost(json))!;

        Assert.Equal(1, updated["ssl"]!["tlsgost"]!["enabled"]!.GetValue<int>());
        Assert.True(updated["ssl"]!["other"]!.GetValue<bool>());
        Assert.Equal("dark", updated["browser"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public void BrowserConfigHelper_EnablesExtensionAndClearsDisableReasons()
    {
        const string json = "{\"extensions\":{\"settings\":{\"abc\":{\"state\":0,\"disable_reasons\":5,\"path\":\"p\"}}}}";

        var updated = JsonNode.Parse(BrowserConfigHelper.EnableExtension(json, "abc"))!;
        var entry = updated["extensions"]!["settings"]!["abc"]!;

        Assert.Equal(1, entry["state"]!.GetValue<int>());
        Assert.Null(entry["disable_reasons"]);
        Assert.Equal("p", entry["path"]!.GetValue<string>());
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
