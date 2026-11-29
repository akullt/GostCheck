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
        report("Поиск Рутокен Плагина через API документации ДБО");
        var files = await DboFileApi.GetFilesAsync(http, ct).ConfigureAwait(false);
        var candidates = files
            .Where(f => f.Extension.Equals("msi", StringComparison.OrdinalIgnoreCase)
                     && f.Name.Contains("RutokenPlugin", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Math.Abs(f.Size - 5L * 1024 * 1024))
            .ToList();
        if (candidates.Count == 0)
            return ActionResult.Fail("Установщик Рутокен Плагина не найден в каталоге файлов ДБО");

        var selected = candidates[0];
        report($"Выбран файл {selected.Name} ({selected.Id}, {selected.Size} байт)");
        byte[] bytes = await DboFileApi.DownloadAsync(http, selected.Id, ct).ConfigureAwait(false);
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "RutokenPlugin.msi");
        await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);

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
        var psi = new ProcessStartInfo("msiexec.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            Arguments = $"/i \"{file}\" /qn /norestart",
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
        report("Поиск корневых сертификатов через API документации ДБО");
        var files = await DboFileApi.GetFilesAsync(http, ct).ConfigureAwait(false);
        var certificates = files
            .Where(f => f.Extension.Equals("cer", StringComparison.OrdinalIgnoreCase)
                     || f.Extension.Equals("crt", StringComparison.OrdinalIgnoreCase)
                     || f.Extension.Equals("p7b", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (certificates.Count == 0)
            return ActionResult.Fail("Сертификаты УЦ не найдены в каталоге файлов ДБО");

        var added = new List<string>();
        using var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);
        try
        {
            int count = 0;
            foreach (var certFile in certificates)
            {
                report($"Скачивание сертификата {certFile.Name} ({certFile.Id})");
                byte[] bytes = await DboFileApi.DownloadAsync(http, certFile.Id, ct).ConfigureAwait(false);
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
