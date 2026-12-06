using System.Text.RegularExpressions;
using Xunit;

namespace GostCheck.Tests;

/// <summary>
/// Группа NoAgent: проверки страницы и переносимого агента без запуска
/// локального агента. Эти тесты можно выполнять в CI и на машине без агента.
/// </summary>
[Trait("Group", "NoAgent")]
public class WebPageTests
{
    [Fact]
    public void WebPage_IsSingleHtmlFileWith14ChecksAndCorrectGroups()
    {
        string html = File.ReadAllText(WebPagePath());

        Assert.DoesNotContain("<script src=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link rel=\"stylesheet\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Content-Security-Policy", html);

        var matches = Regex.Matches(html,
            @"\{\s*n:\s*(\d+),\s*name:\s*'([^']*)',\s*group:\s*'([AB])'\s*\}");
        Assert.Equal(14, matches.Count);

        var numbers = matches.Select(m => int.Parse(m.Groups[1].Value)).OrderBy(n => n).ToArray();
        Assert.Equal(Enumerable.Range(1, 14), numbers);

        var withoutAgent = matches
            .Where(m => m.Groups[3].Value == "A")
            .Select(m => int.Parse(m.Groups[1].Value))
            .OrderBy(n => n)
            .ToArray();
        var withAgent = matches.Count(m => m.Groups[3].Value == "B");

        Assert.Equal(new[] { 1, 10, 11 }, withoutAgent);
        Assert.Equal(11, withAgent);
    }

    [Fact]
    public void WebPage_UsesOnlyLoopbackAgentAndHttpsTargets()
    {
        string html = File.ReadAllText(WebPagePath());

        Assert.Contains("const AGENT = 'http://127.0.0.1:17890'", html);
        Assert.Contains("'http://localhost:17890'", html);
        Assert.Contains("connect-src 'self' http://127.0.0.1:17890 http://localhost:17890", html);
        Assert.Contains("https://corporate.psbank.ru:9443", html);
        Assert.Contains("btnAgentRetry", html);
        Assert.False(html.Contains("ws://", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("WebSocket", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("download/GostCheck.Agent.exe", html);
    }

    [Fact]
    public void WebPage_DoesNotPersistOrWriteUserData()
    {
        string html = File.ReadAllText(WebPagePath());

        Assert.False(html.Contains("localStorage", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("sessionStorage", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("indexedDB", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("document.cookie", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("showSaveFilePicker", StringComparison.OrdinalIgnoreCase));
        Assert.False(html.Contains("URL.createObjectURL", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("form-action 'none'", html);
    }

    [Fact]
    public void WebPage_ContainsProductNameAndNoSupportContacts()
    {
        string html = File.ReadAllText(WebPagePath());

        Assert.Contains("Тест шифрованного канала TLS ГОСТ", html);
        Assert.False(html.Contains("Тест и настройка шифрованного канала", StringComparison.Ordinal),
            "старое название не должно встречаться");
        Assert.Contains("assets/logo-tls-gost.png", html);
        Assert.Contains("download/GostCheck.Agent.cer", html);
        Assert.Contains("самоподписанным сертификатом", html);
        Assert.Contains("Скачайте агент кнопкой выше", html);
        Assert.DoesNotContain("Поддержка:", html);
        Assert.DoesNotContain("8 800 222 00 05", html);
        Assert.DoesNotContain("777 40 59", html);
        Assert.DoesNotContain("777 40 58", html);
        Assert.DoesNotContain("corporate@psbank.ru", html);
    }

    [Fact]
    public void AgentProject_IsPortableSingleFileWithoutInstaller()
    {
        string root = FindRepositoryRoot();
        string project = File.ReadAllText(Path.Combine(root, "src", "GostCheck.Agent",
            "GostCheck.Agent.csproj"));
        string profile = File.ReadAllText(Path.Combine(root, "src", "GostCheck.Agent",
            "Properties", "PublishProfiles", "PortableWinX64.pubxml"));

        Assert.Contains("<SelfContained>true</SelfContained>", profile);
        Assert.Contains("<PublishSingleFile>true</PublishSingleFile>", profile);
        Assert.Contains("<RuntimeIdentifier>win-x64</RuntimeIdentifier>", profile);
        Assert.Contains("<PublishTrimmed>false</PublishTrimmed>", profile);
        Assert.Contains("<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>",
            profile);

        Assert.False(project.Contains("WiX", StringComparison.OrdinalIgnoreCase));
        Assert.False(project.Contains("GostCheck.Installer", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("GostCheck.Diagnostics.csproj", project);
    }

    [Fact]
    public void AgentSource_DoesNotInstallItselfOrWriteFiles()
    {
        string root = FindRepositoryRoot();
        string agentDir = Path.Combine(root, "src", "GostCheck.Agent");
        string source = string.Join("\n", Directory.GetFiles(agentDir, "*.cs")
            .Select(File.ReadAllText));

        Assert.Contains("WebApplication.CreateSlimBuilder", source);
        Assert.False(source.Contains("File.Write", StringComparison.Ordinal),
            "агент не должен писать файлы");
        Assert.False(source.Contains("Directory.Create", StringComparison.Ordinal),
            "агент не должен создавать каталоги");
        Assert.False(source.Contains("CurrentVersion\\\\Run", StringComparison.Ordinal),
            "агент не должен прописываться в автозапуск");
        Assert.False(source.Contains("ServiceInstaller", StringComparison.Ordinal),
            "агент не должен устанавливать службу");
        Assert.False(source.Contains("Registry", StringComparison.Ordinal),
            "агент не должен изменять реестр");
    }

    [Fact]
    public void LocalSiteFiles_ContainPageAndDownloadInstructions()
    {
        string root = FindRepositoryRoot();
        string downloadDir = Path.Combine(root, "web", "download");

        Assert.True(Directory.Exists(downloadDir));
        Assert.True(File.Exists(Path.Combine(downloadDir, "README.md")));
        Assert.True(File.Exists(Path.Combine(downloadDir, ".gitignore")));
    }

    private static string WebPagePath() =>
        Path.Combine(FindRepositoryRoot(), "web", "index.html");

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
