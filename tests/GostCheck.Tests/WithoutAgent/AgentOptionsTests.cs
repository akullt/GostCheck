using GostCheck.Agent;
using Xunit;

namespace GostCheck.Tests;

/// <summary>
/// Группа NoAgent: проверка конфигурации агента без его запуска.
/// </summary>
[Trait("Group", "NoAgent")]
public class AgentOptionsTests
{
    [Fact]
    public void DefaultOrigins_AllowProductionAndLocalHttpAndHttps()
    {
        var origins = AgentOptions.DefaultOrigins();

        Assert.Contains("https://october-art.ru", origins);
        Assert.Contains("https://www.october-art.ru", origins);
        Assert.Contains("http://october-art.local", origins);
        Assert.Contains("https://october-art.local", origins);
        Assert.Contains("http://www.october-art.local", origins);
        Assert.Contains("https://www.october-art.local", origins);
        Assert.Contains("http://127.0.0.1", origins);
        Assert.Contains("http://localhost", origins);

        Assert.DoesNotContain("*", origins);
    }

    [Fact]
    public void Parse_AddsCustomOriginAndNormalizesTrailingSlash()
    {
        var options = AgentOptions.Parse(new[]
        {
            "--origin", "https://example.test/",
            "--port", "18090",
            "--idle-timeout", "0",
        });

        Assert.Contains("https://example.test", options.AllowedOrigins);
        Assert.Equal(18090, options.Port);
        Assert.Equal(TimeSpan.Zero, options.IdleTimeout);
    }
}
