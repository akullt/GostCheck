using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks;

internal static class RutokenExtensionLocator
{
    public const string MarkerName = "Рутокен";

    public static List<(string Profile, string ExtId, string Version, string Name, string RootPath)> FindAll()
    {
        var result = new List<(string, string, string, string, string)>();
        var userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data");
        if (!Directory.Exists(userData)) return result;

        foreach (var profileDir in Directory.GetDirectories(userData))
        {
            var extRoot = Path.Combine(profileDir, "Extensions");
            if (!Directory.Exists(extRoot)) continue;

            foreach (var extDir in Directory.GetDirectories(extRoot))
            {
                foreach (var verDir in Directory.GetDirectories(extDir))
                {
                    var manifestPath = Path.Combine(verDir, "manifest.json");
                    if (!File.Exists(manifestPath)) continue;
                    try
                    {
                        using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                        var name = ReadName(doc.RootElement, verDir);
                        if (name == null ||
                            name.IndexOf(MarkerName, StringComparison.OrdinalIgnoreCase) < 0) continue;

                        var version = doc.RootElement.TryGetProperty("version", out var v)
                            ? (v.GetString() ?? Path.GetFileName(verDir))
                            : Path.GetFileName(verDir);
                        result.Add((Path.GetFileName(profileDir), Path.GetFileName(extDir),
                            version, name, verDir));
                    }
                    catch { /* некорректный manifest — пропускаем */ }
                }
            }
        }
        return result;
    }

    private static string ReadName(JsonElement root, string verDir)
    {
        if (!root.TryGetProperty("name", out var n)) return string.Empty;
        var s = n.GetString() ?? string.Empty;

        if (!s.StartsWith("__MSG_", StringComparison.Ordinal)) return s;

        // Локализованное имя: ищем текст в _locales
        var key = s.Replace("__MSG_", "").TrimEnd('_');
        var localesDir = Path.Combine(verDir, "_locales");
        if (Directory.Exists(localesDir))
        {
            foreach (var localeDir in Directory.GetDirectories(localesDir))
            {
                var msgs = Path.Combine(localeDir, "messages.json");
                if (!File.Exists(msgs)) continue;
                try
                {
                    using var m = JsonDocument.Parse(File.ReadAllText(msgs));
                    if (m.RootElement.TryGetProperty(key, out var entry) &&
                        entry.TryGetProperty("message", out var msg))
                    {
                        var text = msg.GetString();
                        if (!string.IsNullOrEmpty(text)) return text!;
                    }
                }
                catch { }
            }
        }
        return s;
    }

    /// <summary>Возвращает "включено", "отключено" или null, если статус определить не удалось.</summary>
        public static string? GetState((string Profile, string ExtId, string Version, string Name, string RootPath) ext)
    {
        // verDir = ...\Профиль\Extensions\<id>\<версия> — нужно подняться на 3 уровня до папки профиля
        var profileDir = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(ext.RootPath)));
        if (profileDir == null) return null;

        foreach (var prefsName in new[] { "Secure Preferences", "Preferences" })
        {
            var prefsPath = Path.Combine(profileDir, prefsName);
            if (!File.Exists(prefsPath)) continue;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(prefsPath));
                if (!doc.RootElement.TryGetProperty("extensions", out var extensions) ||
                    !extensions.TryGetProperty("settings", out var settings)) continue;

                foreach (var prop in settings.EnumerateObject())
                {
                    var val = prop.Value;
                    if (val.ValueKind != JsonValueKind.Object) continue;

                    string? manifestName = null;
                    if (val.TryGetProperty("manifest", out var mf) && mf.ValueKind == JsonValueKind.Object &&
                        mf.TryGetProperty("name", out var mn))
                        manifestName = mn.GetString();

                    bool byName = manifestName != null &&
                        manifestName.IndexOf(MarkerName, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool byId = string.Equals(prop.Name, ext.ExtId, StringComparison.OrdinalIgnoreCase);
                    if (!byName && !byId) continue;

                    int state = 1;
                    if (val.TryGetProperty("state", out var st) && st.ValueKind == JsonValueKind.Number)
                        state = st.GetInt32();

                    bool disabledByReasons = false;
                    if (val.TryGetProperty("disable_reasons", out var dr))
                    {
                        if (dr.ValueKind == JsonValueKind.Array) disabledByReasons = dr.GetArrayLength() > 0;
                        else if (dr.ValueKind == JsonValueKind.Number) disabledByReasons = dr.GetInt32() != 0;
                    }

                    return (state == 0 || disabledByReasons) ? "отключено" : "включено";
                }
            }
            catch { }
        }
        return null;
    }

}

public sealed class Check06_RutokenExtension : ICheck
{
    public int Number => 6;
        // ТЗ п. 6.1: наличие расширения Адаптер Рутокен Плагин в браузере
    public string DisplayName => "Адаптер Рутокен Плагин (наличие расширения)";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var found = RutokenExtensionLocator.FindAll();
        var details = new Dictionary<string, string>();
        foreach (var e in found)
        {
            details[e.Profile] = e.ExtId + " версия " + e.Version;
        }

        if (found.Count > 0)
        {
            return Task.FromResult(new CheckResult(CheckStatus.Success,
                "Расширение найдено в Яндекс Браузере: " + found.Count, TimeSpan.Zero, details));
        }

        return Task.FromResult(new CheckResult(CheckStatus.Fail,
            "Расширение «Адаптер Рутокен Плагин» не найдено в Яндекс Браузере", TimeSpan.Zero, details));
    }
}
