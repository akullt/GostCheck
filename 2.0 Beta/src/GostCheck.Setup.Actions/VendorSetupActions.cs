using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using Microsoft.Win32;

namespace GostCheck.Setup.Actions;

/// <summary>Установка Рутокен Плагина с страницы документации ДБО.</summary>
public sealed class InstallRutokenPluginAction : SetupActionBase
{
    /// <summary>Отпечаток EV-сертификата Aktiv-Soft Joint-stock company.</summary>
    private const string ExpectedSignerThumbprint =
        "4B453385AC2C028A4786F2D47C34EF2699E14416";

    public InstallRutokenPluginAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy)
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
        string dir = SecureTemp.CreateActionDirectory("plugin");
        string file = Path.Combine(dir, "RutokenPlugin.msi");
        await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(
            file, ct, ExpectedSignerThumbprint).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись или издатель установщика не совпадает: " + signature.Status);

        report("Подпись действительна. Установка...");
        int code = await RunInstallerCoreAsync(file, ct).ConfigureAwait(false);
        if (code == Elevation.UserCancelled)
            return ActionResult.Fail("Установка отменена в окне UAC. Подтвердите повышение прав и повторите действие.");
        return code == 0
            ? ActionResult.Ok("Рутокен Плагин установлен")
            : ActionResult.Fail("Установщик завершился с кодом " + code);
    }

    private static async Task<int> RunInstallerCoreAsync(string file, CancellationToken ct)
    {
        // Инсталлятор запускается с реальным повышением прав. Если процесс уже
        // elevated, UAC не появится; иначе Windows покажет штатный запрос.
        bool useRunAs = !Elevation.IsElevated;
        var psi = new ProcessStartInfo("msiexec.exe")
        {
            UseShellExecute = useRunAs,
            CreateNoWindow = !useRunAs,
        };
        if (useRunAs)
            psi.Verb = "runas";
        psi.ArgumentList.Add("/i");
        psi.ArgumentList.Add(file);
        psi.ArgumentList.Add("/qn");
        psi.ArgumentList.Add("/norestart");

        Process? started;
        try
        {
            started = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == Elevation.UserCancelled)
        {
            return Elevation.UserCancelled;
        }
        using var process = started ?? throw new InvalidOperationException("Не удалось запустить установщик");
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
            var preExisting = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existing = store.Certificates;
                foreach (var cert in existing)
                    using (cert)
                        if (!string.IsNullOrEmpty(cert.Thumbprint)) preExisting.Add(cert.Thumbprint!);

            foreach (var certFile in certificates)
            {
                report($"Скачивание сертификата {certFile.Name} ({certFile.Id})");
                byte[] bytes = await DboFileApi.DownloadAsync(http, certFile.Id, ct).ConfigureAwait(false);
                var collection = new X509Certificate2Collection();
                collection.Import(bytes);
                foreach (var cert in collection)
                {
                    using (cert)
                    {
                        string thumb = cert.Thumbprint ?? string.Empty;
                        if (string.IsNullOrEmpty(thumb) || preExisting.Contains(thumb)) continue;

                        // В корневой хранилище допускаем только самоподписанные CA
                        // с ожидаемым субъектом — не произвольный сертификат из сети.
                        string subject = cert.Subject ?? string.Empty;
                        bool expected = Check08_RootCerts.ExpectedFragments.Any(f =>
                            subject.Contains(f, StringComparison.OrdinalIgnoreCase));
                        if (!expected || !IsSelfSignedCa(cert))
                        {
                            report("Пропущен посторонний сертификат: " + subject);
                            continue;
                        }

                        store.Add(cert);
                        added.Add(thumb);
                        count++;
                    }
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
                    var found = store.Certificates.Find(X509FindType.FindByThumbprint, thumb, false);
                    foreach (var cert in found)
                    {
                        store.Remove(cert);
                        cert.Dispose();
                    }
                }
                catch { }
            }
            return ActionResult.Fail("Не удалось установить сертификаты, изменения откачены: " + ex.Message);
        }
    }

    private static bool IsSelfSignedCa(X509Certificate2 cert)
    {
        if (!string.Equals(cert.Subject, cert.Issuer, StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (var extension in cert.Extensions)
            if (extension is X509BasicConstraintsExtension constraints)
                return constraints.CertificateAuthority;
        return false;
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
                int code = await RunCertutilAsync(file, ct).ConfigureAwait(false);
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

    private static async Task<int> RunCertutilAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("certutil.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-addstore");
        psi.ArgumentList.Add("-user");
        psi.ArgumentList.Add("CA");
        psi.ArgumentList.Add(file);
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
