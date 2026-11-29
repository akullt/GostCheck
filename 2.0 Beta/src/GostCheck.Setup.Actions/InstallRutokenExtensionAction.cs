using System.Text.Json.Nodes;
using GostCheck.Diagnostics;
using Microsoft.Win32;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Устанавливает расширение «Адаптер Рутокен Плагин» 1.1.0.0 из CRX в профили
/// Яндекс Браузера и дополнительно задаёт политику автозагрузки.
/// </summary>
public sealed class InstallRutokenExtensionAction : SetupActionBase
{
    public const string ExtensionId = "ohedcglhbbfdgaogjhcclacoccbagkjg";
    private const string CrxUrl = "https://clients2.google.com/service/update2/crx?response=redirect" +
        "&prodversion=999.0.0.0&acceptformat=crx2,crx3&x=id%3D" + ExtensionId + "%26uc";
    private const string PolicyKey = @"Software\Policies\Yandex\YandexBrowser\ExtensionInstallForcelist";

    public InstallRutokenExtensionAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        if (BrowserProcessHelper.IsRunning(out var running))
            return ActionResult.Fail("Закройте Яндекс Браузер перед установкой расширения (запущен: "
                + string.Join(", ", running) + ")");

        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Скачивание CRX расширения");
        byte[] crx = await DownloadHelper.DownloadAsync(http, CrxUrl, ct, report).ConfigureAwait(false);
        string version = CrxHelper.ExtractVersion(crx);
        if (version != "1.1.0.0")
            return ActionResult.Fail("Получена версия расширения " + version + ", ожидалась 1.1.0.0");

        string unpacked = Path.Combine(Path.GetTempPath(), "GostCheck", "Extension", ExtensionId);
        if (Directory.Exists(unpacked)) Directory.Delete(unpacked, true);
        CrxHelper.ExtractTo(crx, unpacked);
        report("Распакована версия " + version);

        string userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data");
        if (!Directory.Exists(userData))
            return ActionResult.Fail("Не найден каталог профилей Яндекс Браузера: " + userData);

        var backups = new Dictionary<string, string>();
        string backupDir = Path.Combine(Path.GetTempPath(), "GostCheck", "Backup",
            DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupDir);

        void Backup(string path)
        {
            if (!File.Exists(path) || backups.ContainsKey(path)) return;
            string copy = Path.Combine(backupDir, Path.GetFileName(path) + "." + backups.Count);
            File.Copy(path, copy, true);
            backups[path] = copy;
        }

        try
        {
            var manifestNode = JsonNode.Parse(File.ReadAllText(Path.Combine(unpacked, "manifest.json")))!;
            int updated = 0;
            foreach (string profile in Directory.GetDirectories(userData))
            {
                string name = Path.GetFileName(profile);
                if (name != "Default" && !name.StartsWith("Profile ", StringComparison.Ordinal))
                    continue;

                string targetDir = Path.Combine(profile, "Extensions", ExtensionId, version);
                Directory.CreateDirectory(targetDir);
                foreach (string file in Directory.GetFiles(unpacked, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(unpacked, file);
                    string dest = Path.Combine(targetDir, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest, true);
                }

                foreach (string fileName in new[] { "Preferences", "Secure Preferences" })
                {
                    string path = Path.Combine(profile, fileName);
                    if (!File.Exists(path)) continue;
                    Backup(path);
                    var root = JsonNode.Parse(File.ReadAllText(path)) ?? new JsonObject();
                    var extensions = root["extensions"] as JsonObject ?? new JsonObject();
                    var settings = extensions["settings"] as JsonObject ?? new JsonObject();
                    var entry = settings[ExtensionId] as JsonObject ?? new JsonObject();
                    entry["state"] = 1;
                    entry["location"] = 1;
                    entry["path"] = version;
                    entry["manifest"] = manifestNode.DeepClone();
                    entry.Remove("disable_reasons");
                    settings[ExtensionId] = entry;
                    extensions["settings"] = settings;
                    root["extensions"] = extensions;
                    File.WriteAllText(path, root.ToJsonString());
                    updated++;
                }
            }

            // Политика — дополнительный способ автозагрузки при запуске браузера.
            using (var key = Registry.CurrentUser.CreateSubKey(PolicyKey))
                key?.SetValue("1", ExtensionId + ";" + CrxUrl, RegistryValueKind.String);

            report("Обновлено профилей: " + updated);
            return ActionResult.Ok("Расширение 1.1.0.0 установлено в " + updated
                + " профиль(ей). Для применения требуется перезапуск Яндекс Браузера.");
        }
        catch (Exception ex)
        {
            foreach (var (original, copy) in backups)
            {
                try { File.Copy(copy, original, true); } catch { }
            }
            return ActionResult.Fail("Не удалось установить расширение, изменения откачены: " + ex.Message);
        }
    }
}
