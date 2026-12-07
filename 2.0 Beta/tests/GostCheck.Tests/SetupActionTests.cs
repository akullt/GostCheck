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
    public void DownloadHelper_SendsProductUserAgent()
    {
        using var http = DownloadHelper.CreateHttpClient(null);

        Assert.Contains("GostCheck", http.DefaultRequestHeaders.UserAgent.ToString(),
            StringComparison.Ordinal);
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
        Assert.IsType<InstallCryptoProAction>(cryptopro);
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
    public void CryptoProInstaller_UsesFullySilentArguments()
    {
        var args = InstallCryptoProAction.BuildArguments(@"C:\Temp\csp-install.log");

        Assert.Equal("-gm2", args[0]);
        Assert.Contains("-silent", args);
        Assert.Contains("-norestart", args);
        Assert.Contains("-noyandex", args);
        Assert.DoesNotContain("-noreboot", args);
        Assert.DoesNotContain("-nodlg", args);
        Assert.Contains("-cadesargs", args);
        int index = args.ToList().IndexOf("-args");
        Assert.True(index >= 0);
        string msiexec = args[index + 1];
        Assert.Contains("/qn /norestart KCLEVEL=1", msiexec);
        Assert.Contains("/L*v " + @"C:\Temp\csp-install.log", msiexec);
        Assert.DoesNotContain("\\\"", msiexec);
    }

    [Fact]
    public void CryptoProDownload_ReadsVendorHeaders()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "HTTP/1.1 200 OK\r\nVersion: 5.0.13000\r\nMD5: abc123\r\n\r\n");
            Assert.Equal("5.0.13000", InstallCryptoProAction.ReadHeader(file, "version"));
            Assert.Equal("abc123", InstallCryptoProAction.ReadHeader(file, "MD5"));
        }
        finally
        {
            File.Delete(file);
        }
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
