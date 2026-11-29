using System.Diagnostics;

namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Вспомогательные операции для проверок под Astra Linux: запуск системных
/// утилит, чтение домашнего каталога и файлов конфигурации браузера.
/// </summary>
public static class LinuxOps
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Выполняет команду с таймаутом; возвращает код выхода и объединённый вывод.</summary>
    public static async Task<(int ExitCode, string Output)> RunAsync(string file, string[] args,
        CancellationToken ct, int timeoutMs = 5000)
    {
        try
        {
            var psi = new ProcessStartInfo(file)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string arg in args)
                psi.ArgumentList.Add(arg);

            using var process = Process.Start(psi);
            if (process == null)
                return (-1, "не удалось запустить " + file);

            var outputTask = process.StandardOutput.ReadToEndAsync(ct);
            var errorTask = process.StandardError.ReadToEndAsync(ct);
            var waitTask = process.WaitForExitAsync(ct);
            var completed = await Task.WhenAny(waitTask, Task.Delay(timeoutMs, ct)).ConfigureAwait(false);
            if (completed != waitTask)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return (-2, "таймаут команды " + file);
            }

            await waitTask.ConfigureAwait(false);
            string output = await outputTask.ConfigureAwait(false);
            string error = await errorTask.ConfigureAwait(false);
            return (process.ExitCode, (output + "\n" + error).Trim());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (-1, ex.Message);
        }
    }

    /// <summary>Возвращает версию пакета через dpkg-query или null, если пакет не найден.</summary>
    public static async Task<string?> PackageVersionAsync(string package, CancellationToken ct)
    {
        var (code, output) = await RunAsync("dpkg-query",
            new[] { "-W", "-f=${Version}", package }, ct, 4000).ConfigureAwait(false);
        if (code != 0 || string.IsNullOrWhiteSpace(output) || output.Contains("no packages found"))
            return null;
        return output.Trim();
    }

    /// <summary>Проверяет наличие пакета через dpkg-query.</summary>
    public static async Task<bool> HasPackageAsync(string name, CancellationToken ct)
    {
        var (code, output) = await RunAsync("dpkg-query",
            new[] { "-W", "-f=${binary:Package}", name }, ct, 4000).ConfigureAwait(false);
        return code == 0 && output.Contains(name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Каталоги профилей Яндекс Браузера в Linux.</summary>
    public static IEnumerable<string> BrowserProfiles()
    {
        string root = Path.Combine(Home, ".config", "yandex-browser");
        if (!Directory.Exists(root)) yield break;
        foreach (string dir in Directory.GetDirectories(root))
        {
            string name = Path.GetFileName(dir);
            if (name == "Default" || name.StartsWith("Profile ", StringComparison.Ordinal))
                yield return dir;
        }
    }
}
