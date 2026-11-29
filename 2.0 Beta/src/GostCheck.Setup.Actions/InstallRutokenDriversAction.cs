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

    public InstallRutokenDriversAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "rtDrivers.exe");

        report("Скачивание драйверов с сайта производителя");
        bool downloaded = await DownloadAsync(file, ct).ConfigureAwait(false);
        if (!downloaded || !File.Exists(file))
            return ActionResult.Fail("Не удалось скачать драйверы с " + DriverUrl);

        long length = new FileInfo(file).Length;
        if (length < 10L * 1024 * 1024)
            return ActionResult.Fail($"Файл драйверов слишком мал ({length} байт) — загрузка неполная");
        report($"Скачано {length / (1024 * 1024)} МБ");

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(file, ct).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись драйверов не действительна: " + signature.Status);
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
            return ActionResult.Ok("Драйверы Рутокен установлены (5.4.0.0)");
        if (code == -1223)
            return ActionResult.Fail("Установка отменена в окне UAC. Подтвердите повышение прав " +
                "или введите учётные данные администратора на вкладке «Настройка».");
        if (code == 740)
            return ActionResult.Fail("Для установки драйверов нужны права администратора. " +
                "Подтвердите UAC или введите учётные данные администратора.");
        return ActionResult.Fail("Установщик драйверов завершился с кодом " + code);
    }

    /// <summary>Загрузка через curl.exe: надёжнее при больших файлах, чем веб-клиент PowerShell.</summary>
    private static async Task<bool> DownloadAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("curl.exe")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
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

        var started = Process.Start(psi);
        if (started == null) return false;
        using var process = started;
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
            throw new InvalidOperationException("curl: " + error.Trim());
        return true;
    }

    private static async Task<int> RunInstallerAsync(string file, bool useRunAs, CancellationToken ct)
    {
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
