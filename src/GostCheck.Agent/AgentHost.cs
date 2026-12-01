namespace GostCheck.Agent;

/// <summary>
/// Запуск агента внутри процесса. Используется интеграционными тестами:
/// поднимается настоящий Kestrel на loopback и настоящий CheckRunner.
/// </summary>
public sealed class AgentHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly AgentState _state;

    private AgentHost(WebApplication app, AgentState state, int port)
    {
        _app = app;
        _state = state;
        BaseAddress = new Uri($"http://127.0.0.1:{port}/");
    }

    public Uri BaseAddress { get; }
    public string Token => _state.Token;

    public static async Task<AgentHost> StartAsync(AgentOptions options,
        CancellationToken ct = default)
    {
        var state = new AgentState(options);
        var app = AgentServer.Build(options, state);
        await app.StartAsync(ct);
        return new AgentHost(app, state, options.Port);
    }

    public async Task WaitForShutdownAsync(CancellationToken ct = default)
        => await _app.WaitForShutdownAsync(ct);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _app.StopAsync(TimeSpan.FromSeconds(5));
        }
        catch
        {
            // хост мог уже остановиться по /api/shutdown
        }
        finally
        {
            await _app.DisposeAsync();
        }
    }
}
