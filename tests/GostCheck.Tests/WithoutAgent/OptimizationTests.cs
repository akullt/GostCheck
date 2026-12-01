using System.Net;
using System.Net.Sockets;
using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;
using Xunit;

namespace GostCheck.Tests;

/// <summary>Тесты таймаутов и отсутствия блокирующих вызовов в сетевых проверках.</summary>
[Trait("Group", "NoAgent")]
public class OptimizationTests
{
    [Fact]
    public async Task EndpointCheck_TimesOutWithinBudget()
    {
        // TEST-NET-1: подключение не должно завершиться успешно.
        var check = new BlackholeCheck("192.0.2.1", 81, 400);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var result = await check.ExecuteAsync(CancellationToken.None);

        sw.Stop();
        Assert.Equal(CheckStatus.Fail, result.Status);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3),
            "таймаут проверки не должен блокировать поток дольше заданного бюджета");
    }

    [Fact]
    public async Task EndpointCheck_CancellationIsNotReportedAsTimeout()
    {
        // Локальный прокси принимает CONNECT, но не отвечает — отмена должна
        // произойти на чтении заголовков, а не из-за сетевой ошибки.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();
            var buffer = new byte[256];
            await stream.ReadAsync(buffer);
            await Task.Delay(1500);
        });

        var check = new BlackholeCheck("example.com", 443, 5000)
        {
            Proxy = new ProxySettings { Enabled = true, Host = "127.0.0.1", Port = port },
        };
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(100);

        var result = await check.ExecuteAsync(cts.Token);

        await server;
        listener.Stop();
        Assert.Equal(CheckStatus.Fail, result.Status);
        Assert.Equal("Проверка отменена", result.Message);
    }

    private sealed class BlackholeCheck : EndpointCheckBase
    {
        private readonly string _host;
        private readonly int _port;
        private readonly int _timeout;

        public BlackholeCheck(string host, int port, int timeout)
        {
            _host = host;
            _port = port;
            _timeout = timeout;
        }

        public override int Number => 99;
        public override string DisplayName => "Чёрная дыра";
        public override string Host => _host;
        public override int Port => _port;
        public override int TimeoutMs => _timeout;
    }
}
