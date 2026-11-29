using System.Diagnostics;
using System.Net;
using System.Net.Http;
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
        string dir = Path.Combine(Path.GetTempPath(), "GostCheck");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "YandexBrowserSetup.exe");

        using var http = CreateHttpClient();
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

        var signature = await VerifySignatureAsync(file, ct).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись установщика не действительна: " + signature.Status);

        report("Подпись установщика действительна. Установка для текущего пользователя...");
        bool installed = await InstallAsync(file, ct).ConfigureAwait(false);
        return installed
            ? ActionResult.Ok("Яндекс Браузер установлен для текущего пользователя")
            : ActionResult.Fail("Установка не завершилась успешно (код возврата не 0)");
    }

    private HttpClient CreateHttpClient()
    {
        HttpMessageHandler handler;
        if (Proxy != null && Proxy.IsConfigured)
        {
            var webProxy = new WebProxy(Proxy.Host, Proxy.Port);
            if (!string.IsNullOrEmpty(Proxy.User))
                webProxy.Credentials = new NetworkCredential(Proxy.User, Proxy.Password);
            handler = new SocketsHttpHandler { Proxy = webProxy, UseProxy = true };
        }
        else
        {
            handler = new SocketsHttpHandler { UseProxy = false };
        }
        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private static async Task<(bool Valid, string Status)> VerifySignatureAsync(string file, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add($"(Get-AuthenticodeSignature -LiteralPath '{file.Replace("'", "''")}').Status");

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить PowerShell");
        string output = await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        string status = output.Trim();
        return (status.Equals("Valid", StringComparison.OrdinalIgnoreCase), status);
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
