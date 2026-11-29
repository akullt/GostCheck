using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using Microsoft.Win32;

namespace GostCheck.Setup.Actions;

/// <summary>Установка Рутокен Плагина с страницы документации ДБО.</summary>
public sealed class InstallRutokenPluginAction : SetupActionBase
{
    private const string DocumentationUrl =
        "https://corporate.psbank.ru/login/documentation?categoryId=7";

    public InstallRutokenPluginAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Поиск ссылки на Рутокен Плагин 4.12.2.0");
        string html = await DownloadHelper.GetTextAsync(http, DocumentationUrl, ct).ConfigureAwait(false);
        var links = DownloadHelper.ExtractLinks(html, DocumentationUrl)
            .Where(u => u.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                     || u.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
            .Where(u => u.Contains("rutoken", StringComparison.OrdinalIgnoreCase)
                     || u.Contains("rtp", StringComparison.OrdinalIgnoreCase)
                     || u.Contains("4.12.2.0"))
            .ToList();

        if (links.Count == 0)
            return ActionResult.Fail(
                "Ссылка на установщик не найдена на странице ДБО (требуется авторизация). " +
                "Откройте страницу вручную: " + DocumentationUrl);

        string url = links.FirstOrDefault(u => u.Contains("4.12.2.0")) ?? links[0];
        report("Скачивание: " + url);
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "RutokenPlugin" + Path.GetExtension(url));
        await File.WriteAllBytesAsync(file,
            await DownloadHelper.DownloadAsync(http, url, ct, report).ConfigureAwait(false), ct)
            .ConfigureAwait(false);

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(file, ct).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись установщика не действительна: " + signature.Status);

        report("Подпись действительна. Установка...");
        int code = Credential == null
            ? await RunInstallerCoreAsync(file, ct).ConfigureAwait(false)
            : await Elevation.RunAsync(Credential, () => RunInstallerCoreAsync(file, ct))
                .ConfigureAwait(false);
        return code == 0
            ? ActionResult.Ok("Рутокен Плагин установлен")
            : ActionResult.Fail("Установщик завершился с кодом " + code);
    }

    private static async Task<int> RunInstallerCoreAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            Arguments = "/S",
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить установщик");
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(3), ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return -1;
        }
        await wait.ConfigureAwait(false);
        return process.ExitCode;
    }
}

/// <summary>Установка расширения «Адаптер Рутокен Плагин» через политику браузера.</summary>
public sealed class InstallRutokenExtensionAction : SetupActionBase
{
    private const string ExtensionId = "ohedcglhbbfdgaogjhcclacoccbagkjg";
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
        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Проверка доступности CRX расширения");
        using (var response = await http.GetAsync(CrxUrl, HttpCompletionOption.ResponseHeadersRead, ct)
                   .ConfigureAwait(false))
            response.EnsureSuccessStatusCode();

        using var key = Registry.CurrentUser.CreateSubKey(PolicyKey);
        if (key == null)
            return ActionResult.Fail("Не удалось открыть политику браузера в HKCU");

        string previous = key.GetValue("1") as string ?? string.Empty;
        string value = ExtensionId + ";" + CrxUrl;
        try
        {
            key.SetValue("1", value, RegistryValueKind.String);
            report("Политика ExtensionInstallForcelist задана");
            return ActionResult.Ok(
                "Расширение будет установлено при следующем запуске Яндекс Браузера. " +
                "Проверьте версию 1.1.0.0 повторным тестом.");
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrEmpty(previous)) key.SetValue("1", previous, RegistryValueKind.String);
            else key.DeleteValue("1", false);
            return ActionResult.Fail("Не удалось задать политику расширения: " + ex.Message);
        }
    }
}

/// <summary>Установка корневых сертификатов УЦ в доверенные корневые центры пользователя.</summary>
public sealed class InstallRootCertificatesAction : SetupActionBase
{
    private const string DocumentationUrl =
        "https://corporate.psbank.ru/login/documentation?categoryId=7";

    public InstallRootCertificatesAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Поиск сертификатов УЦ на странице ДБО");
        string html = await DownloadHelper.GetTextAsync(http, DocumentationUrl, ct).ConfigureAwait(false);
        var links = DownloadHelper.ExtractLinks(html, DocumentationUrl)
            .Where(u => u.EndsWith(".cer", StringComparison.OrdinalIgnoreCase)
                     || u.EndsWith(".crt", StringComparison.OrdinalIgnoreCase)
                     || u.EndsWith(".p7b", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (links.Count == 0)
            return ActionResult.Fail(
                "Сертификаты на странице ДБО не найдены (требуется авторизация). " +
                "Откройте страницу вручную: " + DocumentationUrl);

        var added = new List<string>();
        using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        try
        {
            int count = 0;
            foreach (string url in links)
            {
                report("Скачивание " + url);
                byte[] bytes = await DownloadHelper.DownloadAsync(http, url, ct, report).ConfigureAwait(false);
                var collection = new X509Certificate2Collection();
                collection.Import(bytes);
                foreach (var cert in collection)
                {
                    string thumb = cert.Thumbprint ?? string.Empty;
                    if (string.IsNullOrEmpty(thumb)) continue;
                    if (store.Certificates.Find(X509FindType.FindByThumbprint, thumb, false).Count > 0)
                        continue;
                    store.Add(cert);
                    added.Add(thumb);
                    count++;
                }
            }
            return ActionResult.Ok("Установлено корневых сертификатов: " + count);
        }
        catch (Exception ex)
        {
            foreach (string thumb in added)
            {
                try
                {
                    foreach (var cert in store.Certificates.Find(X509FindType.FindByThumbprint, thumb, false))
                        store.Remove(cert);
                }
                catch { }
            }
            return ActionResult.Fail("Не удалось установить сертификаты, изменения откачены: " + ex.Message);
        }
    }
}

/// <summary>Импорт CRL из проверки №9 в хранилище промежуточных центров пользователя.</summary>
public sealed class InstallCrlAction : SetupActionBase
{
    public InstallCrlAction(ActionDefinition definition, ActionJournal journal, ProxySettings? proxy)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        using var http = DownloadHelper.CreateHttpClient(Proxy);
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck", "CRL");
        Directory.CreateDirectory(dir);

        int imported = 0;
        var errors = new List<string>();
        foreach (string url in Check09_Crl.AllUrls)
        {
            ct.ThrowIfCancellationRequested();
            report("Скачивание CRL: " + url);
            try
            {
                byte[] bytes = await DownloadHelper.DownloadAsync(http, url, ct).ConfigureAwait(false);
                bool der = bytes.Length > 2 && bytes[0] == 0x30;
                bool pem = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(40, bytes.Length))
                    .Contains("BEGIN X509 CRL", StringComparison.OrdinalIgnoreCase);
                if (!der && !pem)
                {
                    errors.Add(url + ": не похоже на CRL");
                    continue;
                }

                string file = Path.Combine(dir,
                    "crl_" + Guid.NewGuid().ToString("N") + (pem ? ".pem" : ".crl"));
                await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);
                int code = await RunCertutilAsync("-addstore -user CA \"" + file + "\"", ct)
                    .ConfigureAwait(false);
                if (code == 0) imported++;
                else errors.Add(url + ": certutil вернул " + code);
            }
            catch (Exception ex)
            {
                errors.Add(url + ": " + ex.Message);
            }
        }

        string suffix = errors.Count == 0 ? "" : " Ошибки: " + string.Join("; ", errors);
        return imported > 0
            ? ActionResult.Ok("Импортировано CRL: " + imported + "." + suffix)
            : ActionResult.Fail("Не удалось импортировать ни одного CRL." + suffix);
    }

    private static async Task<int> RunCertutilAsync(string arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("certutil.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            Arguments = arguments,
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("certutil.exe не найден");
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromSeconds(60), ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return -1;
        }
        await wait.ConfigureAwait(false);
        return process.ExitCode;
    }
}
