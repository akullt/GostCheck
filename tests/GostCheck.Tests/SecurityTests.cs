using System.Net;
using System.Net.Sockets;
using System.Text;
using GostCheck.Diagnostics;
using Xunit;

namespace GostCheck.Tests;

/// <summary>Тесты безопасности: прокси, секреты, конфигурация публикации и манифест.</summary>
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

    [Fact]
    public void AppManifest_RequestsAsInvokerAndPerMonitorV2()
    {
        string root = FindRepositoryRoot();
        string manifest = File.ReadAllText(Path.Combine(root, "src", "GostCheck.App", "app.manifest"));
        string project = File.ReadAllText(Path.Combine(root, "src", "GostCheck.App", "GostCheck.App.csproj"));

        Assert.Contains("level=\"asInvoker\"", manifest);
        Assert.Contains("PerMonitorV2", project);
        Assert.Contains("UseWindowsForms", project);
    }

    [Fact]
    public void PublishProfiles_SelfContainedAndFrameworkDependentAreConfigured()
    {
        string root = FindRepositoryRoot();
        string profiles = Path.Combine(root, "src", "GostCheck.App", "Properties", "PublishProfiles");
        var files = Directory.GetFiles(profiles, "*.pubxml");

        Assert.Equal(3, files.Length);

        foreach (string file in files.Where(f => f.Contains("SelfContained")))
        {
            string xml = File.ReadAllText(file);
            Assert.Contains("<SelfContained>true</SelfContained>", xml);
            Assert.Contains("<PublishSingleFile>true</PublishSingleFile>", xml);
            Assert.Contains("<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>", xml);
        }

        string fd = files.Single(f => f.Contains("FrameworkDependent"));
        string fdXml = File.ReadAllText(fd);
        Assert.Contains("<SelfContained>false</SelfContained>", fdXml);
        Assert.Contains("<PublishSingleFile>true</PublishSingleFile>", fdXml);
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GostCheck.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Не найден корень репозитория (GostCheck.sln)");
    }
}
