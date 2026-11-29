using System.Text.Json.Nodes;

namespace GostCheck.Setup.Actions;

/// <summary>Чистые функции правки JSON-конфигурации Яндекс Браузера.</summary>
public static class BrowserConfigHelper
{
    public static string EnableGost(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new FormatException("Пустой JSON");
        var ssl = root["ssl"] as JsonObject ?? new JsonObject();
        var gost = ssl["tlsgost"] as JsonObject ?? new JsonObject();
        gost["enabled"] = 1;
        ssl["tlsgost"] = gost;
        root["ssl"] = ssl;
        return root.ToJsonString();
    }

    public static string EnableExtension(string json, string extensionId)
    {
        if (string.IsNullOrWhiteSpace(extensionId)) return json;
        var root = JsonNode.Parse(json) ?? throw new FormatException("Пустой JSON");
        var extensions = root["extensions"] as JsonObject ?? new JsonObject();
        var settings = extensions["settings"] as JsonObject ?? new JsonObject();
        var entry = settings[extensionId] as JsonObject ?? new JsonObject();
        entry["state"] = 1;
        entry.Remove("disable_reasons");
        settings[extensionId] = entry;
        extensions["settings"] = settings;
        root["extensions"] = extensions;
        return root.ToJsonString();
    }

    /// <summary>Ищет ID расширений Рутокен в каталогах профилей браузера.</summary>
    public static List<string> FindRutokenExtensionIds(string userDataDirectory)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(userDataDirectory)) return ids.ToList();

        foreach (string profile in Directory.GetDirectories(userDataDirectory))
        {
            string extensionsRoot = Path.Combine(profile, "Extensions");
            if (!Directory.Exists(extensionsRoot)) continue;
            foreach (string id in Directory.GetDirectories(extensionsRoot))
            {
                foreach (string versionDir in Directory.GetDirectories(id))
                {
                    string manifest = Path.Combine(versionDir, "manifest.json");
                    if (!File.Exists(manifest)) continue;
                    try
                    {
                        string text = File.ReadAllText(manifest);
                        if (text.Contains("Рутокен", StringComparison.OrdinalIgnoreCase)
                            || text.Contains("Rutoken", StringComparison.OrdinalIgnoreCase))
                            ids.Add(Path.GetFileName(id));
                    }
                    catch { }
                }
            }
        }
        return ids.ToList();
    }
}
