using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using GostCheck.Agent;
using Xunit;

namespace GostCheck.Tests;

/// <summary>
/// Группа Agent: тесты поднимают настоящий локальный агент (Kestrel на loopback)
/// и проверяют API, CORS/PNA, токен и полный прогон 14 проверок.
/// </summary>
[Trait("Group", "Agent")]
public sealed class AgentApiTests : IClassFixture<AgentApiFixture>
{
    private readonly AgentApiFixture _fixture;

    public AgentApiTests(AgentApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Status_ReturnsVersionChecksTokenAndCorsHeaders()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/status");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        using var response = await _fixture.Client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.Equal(AgentApiFixture.AllowedOrigin,
            response.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal("1.1", root.GetProperty("version").GetString());
        Assert.Equal(14, root.GetProperty("checks").GetInt32());
        Assert.Equal(3, root.GetProperty("groups").GetProperty("browser").GetInt32());
        Assert.Equal(11, root.GetProperty("groups").GetProperty("agent").GetInt32());
        Assert.Equal(48, root.GetProperty("token").GetString()!.Length);
    }

    [Fact]
    public async Task Status_AllowsHttpsLocalOriginAndPrivateNetworkHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/status");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.LocalOrigin);
        using var response = await _fixture.Client.SendAsync(request);

        response.EnsureSuccessStatusCode();
        Assert.Equal(AgentApiFixture.LocalOrigin,
            response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true",
            response.Headers.GetValues("Access-Control-Allow-Private-Network").Single());
    }

    [Fact]
    public async Task Preflight_AllowsPrivateNetworkAndTokenHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "api/checks/run");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "POST");
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Headers",
            "content-type,x-request-token");
        request.Headers.TryAddWithoutValidation("Access-Control-Request-Private-Network", "true");

        using var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(AgentApiFixture.AllowedOrigin,
            response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Equal("true",
            response.Headers.GetValues("Access-Control-Allow-Private-Network").Single());
        string allowHeaders = response.Headers.GetValues("Access-Control-Allow-Headers").Single();
        Assert.Contains("x-request-token", allowHeaders, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ForeignOrigin_IsRejectedForStateChangingRequest()
    {
        string token = await GetTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/checks/run");
        request.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
        request.Headers.TryAddWithoutValidation("X-Request-Token", token);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await _fixture.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task RunAndResults_RequireToken()
    {
        using var run = new HttpRequestMessage(HttpMethod.Post, "api/checks/run");
        run.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        run.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var runResponse = await _fixture.Client.SendAsync(run);
        Assert.Equal(HttpStatusCode.Forbidden, runResponse.StatusCode);

        using var progress = new HttpRequestMessage(HttpMethod.Get,
            "api/checks/00000000000000000000000000000000/progress");
        progress.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        using var progressResponse = await _fixture.Client.SendAsync(progress);
        Assert.Equal(HttpStatusCode.Forbidden, progressResponse.StatusCode);
    }

    [Fact]
    public async Task Run_ExecutesAll14ChecksAndReturnsReport()
    {
        string token = await GetTokenAsync();
        string runId = await StartRunAsync(token);

        var deadline = DateTime.UtcNow.AddMinutes(2);
        JsonDocument? progress = null;
        while (DateTime.UtcNow < deadline)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"api/checks/{runId}/progress");
            request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
            request.Headers.TryAddWithoutValidation("X-Request-Token", token);
            using var response = await _fixture.Client.SendAsync(request);
            response.EnsureSuccessStatusCode();

            progress?.Dispose();
            progress = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (progress.RootElement.GetProperty("completed").GetBoolean()) break;

            await Task.Delay(250);
        }

        Assert.NotNull(progress);
        Assert.True(progress!.RootElement.GetProperty("completed").GetBoolean(),
            "прогон должен завершиться за 2 минуты");

        using var resultsRequest = new HttpRequestMessage(HttpMethod.Get,
            $"api/checks/{runId}/results");
        resultsRequest.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        resultsRequest.Headers.TryAddWithoutValidation("X-Request-Token", token);
        using var resultsResponse = await _fixture.Client.SendAsync(resultsRequest);
        resultsResponse.EnsureSuccessStatusCode();

        using var results = JsonDocument.Parse(await resultsResponse.Content.ReadAsStringAsync());
        var root = results.RootElement;
        Assert.True(root.GetProperty("completed").GetBoolean());
        Assert.Equal(14, root.GetProperty("total").GetInt32());
        Assert.Equal(14, root.GetProperty("items").GetArrayLength());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("verdict").GetString()));

        int success = root.GetProperty("success").GetInt32();
        int fail = root.GetProperty("fail").GetInt32();
        int skipped = root.GetProperty("skipped").GetInt32();
        Assert.Equal(14, success + fail + skipped);

        foreach (var item in root.GetProperty("items").EnumerateArray())
        {
            string status = item.GetProperty("status").GetString()!;
            Assert.Contains(status, new[] { "Success", "Fail", "Skipped" });
            Assert.Equal("agent", item.GetProperty("source").GetString());
            Assert.InRange(item.GetProperty("number").GetInt32(), 1, 14);
            Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("name").GetString()));
        }

        progress.Dispose();
    }

    [Fact]
    public async Task Proxy_IsKeptInMemoryAndPasswordIsNotReturned()
    {
        string token = await GetTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/proxy");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        request.Headers.TryAddWithoutValidation("X-Request-Token", token);
        request.Content = JsonContent.Create(new
        {
            host = "127.0.0.1",
            port = 3128,
            user = "proxy-user",
            password = "super-secret-password",
        });

        using var response = await _fixture.Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        string body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("super-secret-password", body);
        Assert.DoesNotContain("proxy-user", body);
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.GetProperty("configured").GetBoolean());
        Assert.Equal("127.0.0.1", doc.RootElement.GetProperty("host").GetString());
        Assert.Equal(3128, doc.RootElement.GetProperty("port").GetInt32());

        await ClearSessionAsync(token);
    }

    [Fact]
    public async Task Shutdown_RequiresToken()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/shutdown");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await _fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<string> GetTokenAsync()
    {
        using var response = await _fixture.Client.GetAsync("api/status");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("token").GetString()!;
    }

    private async Task<string> StartRunAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/checks/run");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        request.Headers.TryAddWithoutValidation("X-Request-Token", token);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await _fixture.Client.SendAsync(request);
        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            using var conflict = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return conflict.RootElement.GetProperty("runId").GetString()!;
        }

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("runId").GetString()!;
    }

    private async Task ClearSessionAsync(string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/session/clear");
        request.Headers.TryAddWithoutValidation("Origin", AgentApiFixture.AllowedOrigin);
        request.Headers.TryAddWithoutValidation("X-Request-Token", token);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await _fixture.Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }
}

public sealed class AgentApiFixture : IAsyncLifetime
{
    public const string AllowedOrigin = "https://october-art.ru";
    public const string LocalOrigin = "https://october-art.local";
    private AgentHost _host = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        int port = GetFreePort();
        _host = await AgentHost.StartAsync(new AgentOptions
        {
            Port = port,
            IdleTimeout = TimeSpan.Zero,
            AllowedOrigins = new HashSet<string>(StringComparer.Ordinal)
            {
                AllowedOrigin,
                LocalOrigin,
            },
        });
        Client = new HttpClient { BaseAddress = _host.BaseAddress };
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (_host != null) await _host.DisposeAsync();
    }

    private static int GetFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(
            System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}

/// <summary>Отдельный тест жизненного цикла: команда shutdown действительно останавливает агент.</summary>
[Trait("Group", "Agent")]
public sealed class AgentShutdownTests
{
    [Fact]
    public async Task Shutdown_StopsAgent()
    {
        int port = GetFreePort();
        await using var host = await AgentHost.StartAsync(new AgentOptions
        {
            Port = port,
            IdleTimeout = TimeSpan.Zero,
            AllowedOrigins = new HashSet<string>(StringComparer.Ordinal)
            {
                "https://october-art.ru",
            },
        });

        using var client = new HttpClient { BaseAddress = host.BaseAddress };
        using var status = await client.GetAsync("api/status");
        using var statusDoc = JsonDocument.Parse(await status.Content.ReadAsStringAsync());
        string token = statusDoc.RootElement.GetProperty("token").GetString()!;

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/shutdown");
        request.Headers.TryAddWithoutValidation("Origin", "https://october-art.ru");
        request.Headers.TryAddWithoutValidation("X-Request-Token", token);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();

        var shutdownTask = host.WaitForShutdownAsync();
        var completed = await Task.WhenAny(shutdownTask, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(shutdownTask, completed);
        await shutdownTask;
    }

    private static int GetFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(
            System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
