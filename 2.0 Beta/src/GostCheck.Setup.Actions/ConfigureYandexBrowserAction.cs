using System.Diagnostics;
using System.Text;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Включает ГОСТ/TLS и расширение «Адаптер Рутокен Плагин» в профилях
/// Яндекс Браузера с резервной копией и откатом при ошибке.
/// </summary>
public sealed class ConfigureYandexBrowserAction : SetupActionBase
{
    public ConfigureYandexBrowserAction(ActionDefinition definition, ActionJournal journal)
        : base(definition.Name, definition.RelatedCheckNumber, journal)
    {
    }

    protected override Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string userData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Yandex", "YandexBrowser", "User Data");

        var running = Process.GetProcesses()
            .Where(IsYandexBrowserProcess)
            .Select(p => p.ProcessName)
            .Distinct()
            .ToList();
        if (running.Count > 0)
            return Task.FromResult(ActionResult.Fail(
                "Закройте Яндекс Браузер перед настройкой (запущен: " + string.Join(", ", running) + ")"));

        string localState = Path.Combine(userData, "Local State");
        if (!File.Exists(localState))
            return Task.FromResult(ActionResult.Fail("Не найден файл Local State Яндекс Браузера"));

        string backupDir = Path.Combine(Path.GetTempPath(), "GostCheck", "Backup",
            DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupDir);
        var backups = new Dictionary<string, string>();

        void Backup(string path)
        {
            if (!File.Exists(path) || backups.ContainsKey(path)) return;
            string copy = Path.Combine(backupDir, Path.GetFileName(path) + "." + backups.Count);
            File.Copy(path, copy, true);
            backups[path] = copy;
        }

        try
        {
            report("Включение ГОСТ в Local State");
            Backup(localState);
            string stateJson = File.ReadAllText(localState, Encoding.UTF8);
            File.WriteAllText(localState, BrowserConfigHelper.EnableGost(stateJson), Encoding.UTF8);

            var ids = BrowserConfigHelper.FindRutokenExtensionIds(userData);
            report("Найдено расширений Рутокен: " + ids.Count);

            int modified = 0;
            foreach (string profile in Directory.GetDirectories(userData))
            {
                string name = Path.GetFileName(profile);
                if (name != "Default" && !name.StartsWith("Profile ", StringComparison.Ordinal))
                    continue;

                foreach (string fileName in new[] { "Preferences", "Secure Preferences" })
                {
                    string path = Path.Combine(profile, fileName);
                    if (!File.Exists(path) || ids.Count == 0) continue;
                    Backup(path);
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    foreach (string id in ids)
                        json = BrowserConfigHelper.EnableExtension(json, id);
                    File.WriteAllText(path, json, Encoding.UTF8);
                    modified++;
                }
            }

            string message = "ГОСТ-режим включён; обновлено профилей: " + modified
                + (ids.Count == 0 ? ". Расширение Рутокен не найдено — установите его отдельно." : "");
            return Task.FromResult(ActionResult.Ok(message));
        }
        catch (Exception ex)
        {
            foreach (var (original, copy) in backups)
            {
                try { File.Copy(copy, original, true); } catch { }
            }
            report("Выполнен откат изменений");
            return Task.FromResult(ActionResult.Fail(
                "Не удалось изменить настройки браузера, изменения откачены: " + ex.Message));
        }
    }

    private static bool IsYandexBrowserProcess(Process process)
    {
        try
        {
            // Яндекс.Диск и другие продукты тоже содержат "Yandex" в имени —
            // проверяем именно путь исполняемого файла браузера.
            string? path = process.MainModule?.FileName;
            return !string.IsNullOrEmpty(path)
                && path.Contains("YandexBrowser", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
