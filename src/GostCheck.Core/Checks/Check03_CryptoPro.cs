using Microsoft.Win32;

namespace GostCheck.Core.Checks;

public sealed class Check03_CryptoPro : ICheck
{
    public int Number => 3;
    public string DisplayName => "КриптоПро CSP (наличие)";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var version = GetCspVersion();
        var vipNet = IsVipNetInstalled();

        CheckStatus status;
        string msg;
        if (version == null)
        {
            status = CheckStatus.Fail;
            msg = "КриптоПро CSP не найден";
        }
        else if (vipNet)
        {
            status = CheckStatus.Fail;
            msg = $"Найден КриптоПро {version}, но обнаружен конфликтующий ViPNet CSP";
        }
        else
        {
            status = CheckStatus.Success;
            msg = $"Найден КриптоПро CSP {version}";
        }

        return Task.FromResult(new CheckResult(status, msg, TimeSpan.Zero, new Dictionary<string, string>
        {
            ["CryptoProVersion"] = version ?? "-",
            ["ViPNetInstalled"] = vipNet.ToString()
        }));
    }

    public static string? GetCspVersion()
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
                if (display != null && display.Contains("КриптоПро CSP", StringComparison.OrdinalIgnoreCase))
                    return item?.GetValue("DisplayVersion") as string ?? display;
            }
        }
        return null;
    }

    private static bool IsVipNetInstalled()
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
                var d = item?.GetValue("DisplayName") as string;
                if (d != null && d.Contains("ViPNet", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }
}
