using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Установка драйверов Рутокен с сайта производителя.
/// Прямой адрес получен через публичную страницу https://www.rutoken.ru/support/download/windows/
/// (страница загрузки → принятие лицензии → download.rutoken.ru).
/// </summary>
public sealed class InstallRutokenDriversAction : SetupActionBase
{
    private const string DriverUrl =
        "https://download.rutoken.ru/Rutoken/Drivers/Current/rtDrivers.exe";

    /// <summary>Отпечаток EV-сертификата Aktiv-Soft Joint-stock company.</summary>
    private const string ExpectedSignerThumbprint =
        "4B453385AC2C028A4786F2D47C34EF2699E14416";

    public InstallRutokenDriversAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string dir = SecureTemp.CreateActionDirectory("drivers");
        string file = Path.Combine(dir, "rtDrivers.exe");

        report("Скачивание драйверов с сайта производителя");
        bool downloaded = await DownloadAsync(file, ct).ConfigureAwait(false);
        if (!downloaded || !File.Exists(file))
            return ActionResult.Fail("Не удалось скачать драйверы с " + DriverUrl);

        long length = new FileInfo(file).Length;
        if (length < 10L * 1024 * 1024)
            return ActionResult.Fail($"Файл драйверов слишком мал ({length} байт) — загрузка неполная");
        report($"Скачано {length / (1024 * 1024)} МБ");

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(
            file, ct, ExpectedSignerThumbprint).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись или издатель драйверов не совпадает: " + signature.Status);
        report("Подпись Aktiv-Soft действительна. Установка драйверов...");

        bool alreadyElevated = new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);

        int code;
        if (Credential != null)
            code = await Elevation.RunAsync(Credential,
                () => RunInstallerAsync(file, useRunAs: false, ct)).ConfigureAwait(false);
        else
            code = await RunInstallerAsync(file, useRunAs: !alreadyElevated, ct).ConfigureAwait(false);

        if (code == 0)
            return ActionResult.Ok("Драйверы Рутокен установлены с сайта производителя");
        if (code == -2)
            return ActionResult.Fail("Драйверы изменены после проверки подписи — установка отменена");
        if (code == -1223)
            return ActionResult.Fail("Установка отменена в окне UAC. Подтвердите повышение прав " +
                "или введите учётные данные администратора на вкладке «Настройка».");
        if (code == 740)
            return ActionResult.Fail("Для установки драйверов нужны права администратора. " +
                "Подтвердите UAC или введите учётные данные администратора.");
        return ActionResult.Fail("Установщик драйверов завершился с кодом " + code);
    }

    /// <summary>Загрузка через curl.exe: надёжнее при больших файлах, чем веб-клиент PowerShell.</summary>
    private async Task<bool> DownloadAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("curl.exe")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-L");
        psi.ArgumentList.Add("--fail");
        psi.ArgumentList.Add("--retry");
        psi.ArgumentList.Add("3");
        psi.ArgumentList.Add("--max-time");
        psi.ArgumentList.Add("300");
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add(file);
        psi.ArgumentList.Add(DriverUrl);

        string? proxyConfig = null;
        if (Proxy != null && Proxy.IsConfigured)
        {
            psi.ArgumentList.Add("--proxy");
            psi.ArgumentList.Add("http://" + Proxy.Host + ":" +
                Proxy.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(Proxy.User))
            {
                psi.ArgumentList.Add("--config");
                psi.ArgumentList.Add("-");
                string credentials = Proxy.User + ":" + Proxy.Password;
                if (credentials.Contains('\r') || credentials.Contains('\n'))
                    throw new InvalidOperationException("Недопустимые символы в учётных данных прокси");
                proxyConfig = "proxy-user = \"" + credentials.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"\n";
            }
        }

        var started = Process.Start(psi);
        if (started == null) return false;
        using var process = started;
        if (proxyConfig != null)
        {
            await process.StandardInput.WriteAsync(proxyConfig.AsMemory(), ct).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        string error = await process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
        await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(6), ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return false;
        }
        await wait.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            // stderr может содержать учётные данные прокси — в журнал не попадает.
            System.Diagnostics.Debug.WriteLine("curl: " + error.Trim());
            throw new InvalidOperationException("curl завершился с кодом " + process.ExitCode);
        }
        return true;
    }

    private static async Task<int> RunInstallerAsync(string file, bool useRunAs, CancellationToken ct)
    {
        var recheck = await DownloadHelper.VerifyAuthenticodeAsync(
            file, ct, ExpectedSignerThumbprint).ConfigureAwait(false);
        if (!recheck.Valid)
            return -2;

        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = useRunAs,
            CreateNoWindow = !useRunAs,
            Arguments = "/quiet /norestart",
        };
        if (useRunAs)
            psi.Verb = "runas";

        Process? process;
        try
        {
            process = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return -1223; // пользователь отказал в UAC
        }
        if (process == null)
            throw new InvalidOperationException("Не удалось запустить установщик драйверов");
        using (process)
        {
            var wait = process.WaitForExitAsync(ct);
            var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(10), ct)).ConfigureAwait(false);
            if (completed != wait)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return -1;
            }
            await wait.ConfigureAwait(false);
            return process.ExitCode;
        }
    }
}
