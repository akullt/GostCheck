using System.Diagnostics;

namespace GostCheck.Setup.Actions;

/// <summary>Проверка запущенного именно Яндекс Браузера, а не других продуктов Яндекса.</summary>
public static class BrowserProcessHelper
{
    public static bool IsRunning(out List<string> names)
    {
        names = Process.GetProcesses()
            .Where(IsYandexBrowser)
            .Select(p => p.ProcessName)
            .Distinct()
            .ToList();
        return names.Count > 0;
    }

    private static bool IsYandexBrowser(Process process)
    {
        try
        {
            string? path = process.MainModule?.FileName;
            return !string.IsNullOrEmpty(path)
                && path.Contains("YandexBrowser", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
