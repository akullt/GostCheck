using System.Net;
using System.Net.Sockets;
using System.Text;
using GostCheck.Diagnostics;
using Xunit;

namespace GostCheck.Tests;

[Trait("Group", "NoAgent")]
public class ProxyTests
{
    [Fact]
    public void SecretCleaner_EncodeCredentials_ReturnsBasicAuthToken()
    {
        string token = Encoding.ASCII.GetString(SecretCleaner.EncodeCredentials("user", "secret"));
        Assert.Equal(Convert.ToBase64String(Encoding.ASCII.GetBytes("user:secret")), token);
    }

    [Fact]
    public async Task ProxyConnector_SendsHttpConnectWhenProxyConfigured()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        string? request = null;

        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            var buffer = new byte[1024];
            int read = await stream.ReadAsync(buffer);
            request = Encoding.ASCII.GetString(buffer, 0, read);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 Connection Established\r\n\r\n"));
            await Task.Delay(200);
        });

        var proxy = new ProxySettings
        {
            Enabled = true,
            Host = "127.0.0.1",
            Port = port,
            User = "user",
            Password = "secret",
        };

        using (var tunnel = await ProxyConnector.OpenAsync("example.com", 9443, proxy,
            TimeSpan.FromSeconds(3), CancellationToken.None))
        {
            Assert.True(tunnel.ViaProxy);
        }

        await server;
        listener.Stop();

        Assert.NotNull(request);
        Assert.Contains("CONNECT example.com:9443 HTTP/1.1", request!);
        Assert.Contains("Proxy-Authorization: Basic", request!);
    }

    [Fact]
    public async Task ProxyConnector_UsesDirectConnectionByDefault()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            await Task.Delay(200);
        });

        using (var tunnel = await ProxyConnector.OpenAsync("127.0.0.1", port, new ProxySettings(),
            TimeSpan.FromSeconds(3), CancellationToken.None))
        {
            Assert.False(tunnel.ViaProxy);
        }

        await server;
        listener.Stop();
    }
}
