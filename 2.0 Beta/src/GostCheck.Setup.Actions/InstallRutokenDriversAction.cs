using System.Diagnostics;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Установка драйверов Рутокен ЭЦП 3.0 из каталога файлов ДБО.</summary>
public sealed class InstallRutokenDriversAction : SetupActionBase
{
    public InstallRutokenDriversAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Поиск драйверов Рутокен через API документации ДБО");
        var files = await DboFileApi.GetFilesAsync(http, ct).ConfigureAwait(false);
        var driver = files.FirstOrDefault(f =>
            f.Extension.Equals("exe", StringComparison.OrdinalIgnoreCase)
            && f.Name.Contains("rtDrivers", StringComparison.OrdinalIgnoreCase));
        if (driver == null)
            return ActionResult.Fail("Драйверы Рутокен не найдены в каталоге файлов ДБО");

        report($"Скачивание {driver.Name} ({driver.Id}, {driver.Size} байт)");
        byte[] bytes = await DboFileApi.DownloadAsync(http, driver.Id, ct).ConfigureAwait(false);
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "RutokenDrivers.exe");
        await File.WriteAllBytesAsync(file, bytes, ct).ConfigureAwait(false);

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(file, ct).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись драйверов не действительна: " + signature.Status);

        report("Подпись действительна. Установка драйверов...");
        int code = Credential == null
            ? await RunInstallerAsync(file, ct).ConfigureAwait(false)
            : await Elevation.RunAsync(Credential, () => RunInstallerAsync(file, ct))
                .ConfigureAwait(false);

        return code == 0
            ? ActionResult.Ok("Драйверы Рутокен установлены")
            : ActionResult.Fail("Установщик драйверов завершился с кодом " + code);
    }

    private static async Task<int> RunInstallerAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            Arguments = "/S",
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить установщик драйверов");
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(5), ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return -1;
        }
        await wait.ConfigureAwait(false);
        return process.ExitCode;
    }
}
