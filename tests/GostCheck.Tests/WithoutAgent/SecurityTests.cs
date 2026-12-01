using System.Net;
using System.Net.Sockets;
using System.Text;
using GostCheck.Diagnostics;
using Xunit;

namespace GostCheck.Tests;

/// <summary>Тесты безопасности: прокси, секреты, конфигурация публикации и манифест.</summary>
[Trait("Group", "NoAgent")]
public class SecurityTests
{
    [Fact]
    public void ProxySettings_Clear_ResetsAllFields()
    {
        var settings = new ProxySettings
        {
            Enabled = true,
            Host = "proxy.company.local",
            Port = 3128,
            User = "user",
            Password = "secret",
        };

        settings.Clear();

        Assert.False(settings.Enabled);
        Assert.Equal(string.Empty, settings.Host);
        Assert.Equal(string.Empty, settings.User);
        Assert.Equal(string.Empty, settings.Password);
        Assert.Equal(8080, settings.Port);
        Assert.False(settings.IsConfigured);
    }

    [Fact]
    public void CheckCatalog_InjectsProxyIntoAllNetworkChecks()
    {
        var proxy = new ProxySettings { Enabled = true, Host = "127.0.0.1", Port = 8080 };

        var checks = CheckCatalog.CreateAll(proxy);
        var networkAware = checks.OfType<IProxyAware>().Where(c => c is ICheck { IsNetwork: true }).ToList();

        Assert.Equal(4, networkAware.Count);
        Assert.All(networkAware, c => Assert.Same(proxy, c.Proxy));
    }

    [Fact]
    public async Task ProxyConnector_RejectsNonSuccessfulConnectResponse()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            var buffer = new byte[256];
            await stream.ReadAsync(buffer);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                "HTTP/1.1 407 Proxy Authentication Required\r\n\r\n"));
            await Task.Delay(100);
        });

        var proxy = new ProxySettings { Enabled = true, Host = "127.0.0.1", Port = port };
        await Assert.ThrowsAsync<IOException>(() => ProxyConnector.OpenAsync(
            "example.com", 443, proxy, TimeSpan.FromSeconds(3), CancellationToken.None));

        await server;
        listener.Stop();
    }

}
