using System.Diagnostics;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Скачивает установщик Яндекс Браузера с официального адреса, проверяет
/// подпись и устанавливает его для текущего пользователя.
/// </summary>
public sealed class InstallYandexBrowserAction : SetupActionBase
{
    private const string DownloadUrl = "https://browser.yandex.ru/download/";

    public InstallYandexBrowserAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string dir = SecureTemp.CreateActionDirectory("yandex");
        string file = Path.Combine(dir, "YandexBrowserSetup.exe");

        using var http = DownloadHelper.CreateHttpClient(Proxy);
        report("Запрос последней версии: " + DownloadUrl);
        using var response = await http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long total = response.Content.Headers.ContentLength ?? 0;
        await using (var output = File.Create(file))
        {
            using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            var buffer = new byte[81920];
            long readTotal = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                readTotal += read;
                if (total > 0 && readTotal % (20L * 1024 * 1024) < buffer.Length)
                    report($"Скачано {readTotal / (1024 * 1024)} МБ из {total / (1024 * 1024)} МБ");
            }
        }
        report("Файл сохранён: " + file);

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(file, ct).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись установщика не действительна: " + signature.Status);

        report("Подпись установщика действительна. Установка для текущего пользователя...");
        bool installed = await InstallAsync(file, ct).ConfigureAwait(false);
        return installed
            ? ActionResult.Ok("Яндекс Браузер установлен для текущего пользователя")
            : ActionResult.Fail("Установка не завершилась успешно (код возврата не 0)");
    }

    private async Task<bool> InstallAsync(string file, CancellationToken ct)
    {
        if (Credential != null)
            return await Elevation.RunAsync(Credential, () => InstallCoreAsync(file, ct))
                .ConfigureAwait(false);
        return await InstallCoreAsync(file, ct).ConfigureAwait(false);
    }

    private static async Task<bool> InstallCoreAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            Arguments = "/S",
        };
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить установщик");
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(5), ct)).ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return false;
        }
        await wait.ConfigureAwait(false);
        return process.ExitCode == 0;
    }
}
