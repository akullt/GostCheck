using System.Diagnostics;
using System.Net;
using System.Net.Http;
using GostCheck.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Общие операции загрузки с сайтов вендоров через ProxySettings.</summary>
public static class DownloadHelper
{
    public static HttpClient CreateHttpClient(ProxySettings? proxy)
    {
        HttpMessageHandler handler;
        if (proxy != null && proxy.IsConfigured)
        {
            var webProxy = new WebProxy(proxy.Host, proxy.Port);
            if (!string.IsNullOrEmpty(proxy.User))
                webProxy.Credentials = new NetworkCredential(proxy.User, proxy.Password);
            handler = new SocketsHttpHandler { Proxy = webProxy, UseProxy = true };
        }
        else
        {
            handler = new SocketsHttpHandler { UseProxy = false };
        }

        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        // API документации ДБО отклоняет запросы без браузерного User-Agent (403).
        // Представляемся продуктом, а не выдаём себя за браузер: серверу достаточно
        // непустого UA, а нам важно, чтобы запросы были идентифицируемы.
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GostCheck/2.0 (+https://october-art.ru/)");
        client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        return client;
    }

    public static async Task<string> GetTextAsync(HttpClient http, string url, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
    }

    public static async Task<byte[]> DownloadAsync(HttpClient http, string url, CancellationToken ct,
        Action<string>? report = null)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? 0;
        using var bufferStream = new MemoryStream();
        using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var buffer = new byte[81920];
        long readTotal = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await bufferStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            readTotal += read;
            if (report != null && total > 0 && readTotal % (5L * 1024 * 1024) < buffer.Length)
                report($"Скачано {readTotal / (1024 * 1024)} МБ из {total / (1024 * 1024)} МБ");
        }
        return bufferStream.ToArray();
    }

    /// <summary>
    /// Проверяет подпись и (если задан) отпечаток сертификата издателя.
    /// Возвращает (Valid, Status|Thumbprint): Valid означает, что подпись
    /// действительна и (если задан отпечаток) издатель совпадает с ожидаемым.
    /// </summary>
    public static async Task<(bool Valid, string Status)> VerifyAuthenticodeAsync(string file,
        CancellationToken ct, string? expectedThumbprint = null)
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
        psi.ArgumentList.Add("$s=Get-AuthenticodeSignature -LiteralPath '" +
            file.Replace("'", "''") + "'; " +
            "if($s.SignerCertificate){ \"$($s.Status)|$($s.SignerCertificate.Thumbprint)\" } " +
            "else { \"$($s.Status)|\" }");

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Не удалось запустить PowerShell");
        string output = await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        string[] parts = output.Trim().Split('|');
        string status = parts[0];
        string thumbprint = parts.Length > 1 ? parts[1] : string.Empty;
        bool valid = status.Equals("Valid", StringComparison.OrdinalIgnoreCase)
            && (expectedThumbprint == null ||
                thumbprint.Equals(expectedThumbprint, StringComparison.OrdinalIgnoreCase));
        return (valid, string.IsNullOrEmpty(thumbprint) ? status : status + " / " + thumbprint);
    }
}
