using System.Net.Sockets;
using System.Text;

namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Устанавливает TCP-соединение напрямую или через HTTP-прокси (CONNECT).
/// По умолчанию (настройки отсутствуют или выключены) используется прямое
/// соединение — системные прокси не применяются.
/// </summary>
public static class ProxyConnector
{
    /// <summary>Открытый канал до целевого узла.</summary>
    public sealed class Tunnel : IDisposable
    {
        private readonly TcpClient _client;

        internal Tunnel(TcpClient client, Stream stream, bool viaProxy)
        {
            _client = client;
            Stream = stream;
            ViaProxy = viaProxy;
        }

        public Stream Stream { get; }

        public bool ViaProxy { get; }

        public void Dispose()
        {
            Stream.Dispose();
            _client.Dispose();
        }
    }

    public static async Task<Tunnel> OpenAsync(string host, int port, ProxySettings? proxy,
        TimeSpan timeout, CancellationToken ct)
    {
        var client = new TcpClient();
        bool viaProxy;
        try
        {
            viaProxy = proxy != null && proxy.IsConfigured;
            string connectHost = viaProxy ? proxy!.Host : host;
            int connectPort = viaProxy ? proxy!.Port : port;

            await WithTimeoutAsync(client.ConnectAsync(connectHost, connectPort), timeout, ct)
                .ConfigureAwait(false);

            if (!viaProxy)
                return new Tunnel(client, client.GetStream(), viaProxy: false);

            var stream = client.GetStream();
            var request = new StringBuilder();
            request.Append("CONNECT ").Append(host).Append(':').Append(port).Append(" HTTP/1.1\r\n");
            request.Append("Host: ").Append(host).Append(':').Append(port).Append("\r\n");
            if (!string.IsNullOrEmpty(proxy!.User))
            {
                byte[] credentials = SecretCleaner.EncodeCredentials(proxy.User, proxy.Password);
                try
                {
                    request.Append("Proxy-Authorization: Basic ")
                        .Append(Encoding.ASCII.GetString(credentials)).Append("\r\n");
                }
                finally
                {
                    System.Security.Cryptography.CryptographicOperations.ZeroMemory(credentials);
                }
            }
            request.Append("\r\n");

            byte[] requestBytes = Encoding.ASCII.GetBytes(request.ToString());
            try
            {
                await WithTimeoutAsync(stream.WriteAsync(requestBytes, ct).AsTask(), timeout, ct)
                    .ConfigureAwait(false);
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(requestBytes);
            }

            string response = await ReadHeadersAsync(stream, timeout, ct).ConfigureAwait(false);
            string status = response.Split('\n')[0].Trim();
            if (!status.StartsWith("HTTP/1.1 200", StringComparison.Ordinal) &&
                !status.StartsWith("HTTP/1.0 200", StringComparison.Ordinal))
                throw new IOException("Прокси-сервер отклонил CONNECT: " + status);

            return new Tunnel(client, stream, viaProxy: true);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static async Task<string> ReadHeadersAsync(Stream stream, TimeSpan timeout, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[256];
        while (true)
        {
            string soFar = Encoding.ASCII.GetString(buffer.ToArray());
            if (soFar.Contains("\r\n\r\n", StringComparison.Ordinal)) break;

            int read = await WithTimeoutAsync(
                stream.ReadAsync(chunk, ct).AsTask(), timeout, ct).ConfigureAwait(false);
            if (read == 0) break;
            buffer.Write(chunk, 0, read);
        }
        return Encoding.ASCII.GetString(buffer.ToArray());
    }

    private static async Task<T> WithTimeoutAsync<T>(Task<T> task, TimeSpan timeout, CancellationToken ct)
    {
        var delay = Task.Delay(timeout, ct);
        var completed = await Task.WhenAny(task, delay).ConfigureAwait(false);
        if (completed != task)
        {
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            throw new TimeoutException("Превышен таймаут подключения (" + timeout.TotalMilliseconds + " мс)");
        }
        return await task.ConfigureAwait(false);
    }

    private static async Task WithTimeoutAsync(Task task, TimeSpan timeout, CancellationToken ct)
    {
        var delay = Task.Delay(timeout, ct);
        var completed = await Task.WhenAny(task, delay).ConfigureAwait(false);
        if (completed != task)
        {
            if (ct.IsCancellationRequested)
                throw new OperationCanceledException(ct);
            throw new TimeoutException("Превышен таймаут подключения (" + timeout.TotalMilliseconds + " мс)");
        }
        await task.ConfigureAwait(false);
    }
}
