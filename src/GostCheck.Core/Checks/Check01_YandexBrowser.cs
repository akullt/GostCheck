using Microsoft.Win32;

namespace GostCheck.Core.Checks;

public sealed class Check01_YandexBrowser : ICheck
{
    public int Number => 1;
    public string DisplayName => "Яндекс Браузер";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var (found, version, path) = Detect();
        var status = found ? CheckStatus.Success : CheckStatus.Fail;
        var msg = found ? $"Найдена версия {version}" : "Браузер не найден";
        return Task.FromResult(new CheckResult(status, msg, TimeSpan.Zero, new Dictionary<string, string>
        {
            ["Path"] = path ?? "не найден",
            ["Version"] = version ?? "-"
        }));
    }

    private (bool Found, string? Version, string? Path) Detect()
    {
        var uninstallKeys = new[]
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };

        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        foreach (var sub in uninstallKeys)
        {
            using var key = root.OpenSubKey(sub);
            if (key == null) continue;
            foreach (var name in key.GetSubKeyNames())
            {
                using var item = key.OpenSubKey(name);
                var display = item?.GetValue("DisplayName") as string;
                if (display == null) continue;
                if (display.Contains("Яндекс Браузер", StringComparison.OrdinalIgnoreCase) ||
                    display.Contains("Yandex Browser", StringComparison.OrdinalIgnoreCase))
                {
                    var version = item?.GetValue("DisplayVersion") as string;
                    var path = item?.GetValue("InstallLocation") as string;
                    return (true, version, path);
                }
            }
        }

        var candidates = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                + @"\Yandex\YandexBrowser\Application\browser.exe",
            @"C:\Program Files (x86)\Yandex\YandexBrowser\Application\browser.exe",
            @"C:\Program Files\Yandex\YandexBrowser\Application\browser.exe"
        };
        foreach (var p in candidates)
        {
            if (!File.Exists(p)) continue;
            var fi = System.Diagnostics.FileVersionInfo.GetVersionInfo(p);
            return (true, fi.FileVersion, p);
        }
        return (false, null, null);
    }
}
