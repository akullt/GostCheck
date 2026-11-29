using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace GostCheck.Astra.Diagnostics.Checks;

/// <summary>Базовая проверка TCP-порта с поддержкой HTTP CONNECT.</summary>
public abstract class EndpointCheckBase : ICheck, IProxyAware
{
    public abstract int Number { get; }
    public abstract string DisplayName { get; }
    public virtual bool IsNetwork => true;
    public virtual string Host => "corporate.psbank.ru";
    public virtual int Port => 443;
    public virtual int TimeoutMs => 6000;
    public ProxySettings? Proxy { get; set; }

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string> { ["Host"] = Host, ["Port"] = Port.ToString() };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var tunnel = await ProxyConnector.OpenAsync(Host, Port, Proxy,
                TimeSpan.FromMilliseconds(TimeoutMs), ct).ConfigureAwait(false);
            sw.Stop();
            if (tunnel.ViaProxy && Proxy != null)
                details["Прокси"] = Proxy.Host + ":" + Proxy.Port;
            details["Время подключения, мс"] = sw.ElapsedMilliseconds.ToString();
            return new CheckResult(CheckStatus.Success, $"Порт {Port} доступен", sw.Elapsed, details);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return new CheckResult(CheckStatus.Fail, "Проверка отменена", sw.Elapsed, details);
        }
        catch (Exception ex)
        {
            sw.Stop();
            details["Ошибка"] = ex.Message;
            return new CheckResult(CheckStatus.Fail, "Подключение не удалось: " + ex.Message, sw.Elapsed, details);
        }
    }
}

public sealed class Check10_Port443 : EndpointCheckBase
{
    public override int Number => 10;
    public override string DisplayName => "Порт 443 (corporate.psbank.ru)";
    public override int Port => 443;
}

public sealed class Check11_Port9443 : EndpointCheckBase
{
    public override int Number => 11;
    public override string DisplayName => "Порт 9443 (corporate.psbank.ru)";
    public override int Port => 9443;
}

public sealed class Check01_YandexBrowser : ICheck
{
    public int Number => 1;
    public string DisplayName => "Яндекс Браузер (версия)";
    public bool IsNetwork => false;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        string? version = await LinuxOps.PackageVersionAsync("yandex-browser-stable", ct).ConfigureAwait(false);
        if (version == null)
            version = await LinuxOps.PackageVersionAsync("yandex-browser", ct).ConfigureAwait(false);
        if (version == null && File.Exists("/opt/YandexBrowser/browser"))
            version = "установлен из /opt/YandexBrowser";
        if (version == null)
            return new CheckResult(CheckStatus.Fail, "Яндекс Браузер не найден", TimeSpan.Zero, details);

        details["Version"] = version;
        details["Source"] = "dpkg / /opt/YandexBrowser";
        return new CheckResult(CheckStatus.Success, "Найдена версия " + version, TimeSpan.Zero, details);
    }
}

public sealed class Check02_GostBrowser : ICheck
{
    public int Number => 2;
    public string DisplayName => "ГОСТ в Яндекс Браузере";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        string path = Path.Combine(LinuxOps.Home, ".config", "yandex-browser", "Local State");
        var details = new Dictionary<string, string> { ["Path"] = path };
        if (!File.Exists(path))
            return Task.FromResult(new CheckResult(CheckStatus.Fail, "Не найден Local State браузера", TimeSpan.Zero, details));

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            bool enabled = doc.RootElement.TryGetProperty("ssl", out var ssl)
                && ssl.TryGetProperty("tlsgost", out var gost)
                && gost.TryGetProperty("enabled", out var flag)
                && flag.GetInt32() == 1;
            details["ssl.tlsgost.enabled"] = enabled ? "1" : "0";
            return Task.FromResult(enabled
                ? new CheckResult(CheckStatus.Success, "ГОСТ-режим включён", TimeSpan.Zero, details)
                : new CheckResult(CheckStatus.Fail, "ГОСТ-шифрование отключено в браузере", TimeSpan.Zero, details));
        }
        catch (Exception ex)
        {
            details["Ошибка"] = ex.Message;
            return Task.FromResult(new CheckResult(CheckStatus.Fail, "Не удалось прочитать настройки браузера", TimeSpan.Zero, details));
        }
    }
}

public sealed class Check03_CryptoPro : ICheck
{
    public int Number => 3;
    public string DisplayName => "КриптоПро CSP (наличие)";
    public bool IsNetwork => false;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        string[] packages = { "cryptopro-csp", "cryptopro-csp-5.0", "cryptopro-csp-5.0.13000" };
        string? found = null;
        foreach (string p in packages)
        {
            string? v = await LinuxOps.PackageVersionAsync(p, ct).ConfigureAwait(false);
            if (v != null) { found = p + " " + v; break; }
        }
        if (found == null && Directory.Exists("/opt/cryptopro"))
            found = " каталог /opt/cryptopro";

        bool vipnet = await LinuxOps.HasPackageAsync("vipnet-csp", ct).ConfigureAwait(false);
        details["ViPNetInstalled"] = vipnet.ToString();
        if (vipnet)
            return new CheckResult(CheckStatus.Fail, "Обнаружен конфликтующий ViPNet CSP", TimeSpan.Zero, details);
        if (found == null)
            return new CheckResult(CheckStatus.Fail, "КриптоПро CSP не найден", TimeSpan.Zero, details);

        details["CryptoPro"] = found;
        return new CheckResult(CheckStatus.Success, "Найден " + found.Trim(), TimeSpan.Zero, details);
    }
}

public sealed class Check04_CryptoProVersion : ICheck
{
    public int Number => 4;
    public string DisplayName => "КриптоПро CSP (версия)";
    public bool IsNetwork => false;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        string? version = null;
        foreach (string p in new[] { "cryptopro-csp", "cryptopro-csp-5.0", "cryptopro-csp-5.0.13000" })
        {
            version = await LinuxOps.PackageVersionAsync(p, ct).ConfigureAwait(false);
            if (version != null) break;
        }
        if (version == null)
            return new CheckResult(CheckStatus.Fail, "Версия КриптоПро не определена", TimeSpan.Zero, details);

        details["Version"] = version;
        bool allowed = version.StartsWith("5.0.13000", StringComparison.Ordinal)
            || version.StartsWith("5.0.13003", StringComparison.Ordinal);
        return new CheckResult(allowed ? CheckStatus.Success : CheckStatus.Fail,
            allowed ? "Версия " + version + " поддерживается" : "Неподдерживаемая версия " + version,
            TimeSpan.Zero, details);
    }
}

public sealed class Check05_RutokenPlugin : ICheck
{
    public int Number => 5;
    public string DisplayName => "Рутокен Плагин";
    public bool IsNetwork => false;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        string? version = null;
        foreach (string p in new[] { "rutoken-plugin", "rutoken-plugin-amd64" })
        {
            version = await LinuxOps.PackageVersionAsync(p, ct).ConfigureAwait(false);
            if (version != null) break;
        }
        string[] files =
        {
            "/usr/lib/x86_64-linux-gnu/npRtpPlugin.so",
            "/usr/lib/mozilla/plugins/npRtpPlugin.so",
            "/usr/lib/rutoken-plugin/npRtpPlugin.so",
        };
        string? file = files.FirstOrDefault(File.Exists);
        if (version == null && file == null)
            return new CheckResult(CheckStatus.Fail, "Рутокен Плагин не найден", TimeSpan.Zero, details);

        if (version != null) details["Version"] = version;
        if (file != null) details["Path"] = file;
        return new CheckResult(CheckStatus.Success,
            "Рутокен Плагин установлен" + (version != null ? " (" + version + ")" : ""), TimeSpan.Zero, details);
    }
}

public sealed class Check06_RutokenExtension : ICheck
{
    public int Number => 6;
    public string DisplayName => "Адаптер Рутокен: наличие";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var manifests = RutokenExtensionLocator.FindManifests();
        var details = new Dictionary<string, string> { ["Найдено"] = manifests.Count.ToString() };
        return Task.FromResult(manifests.Count > 0
            ? new CheckResult(CheckStatus.Success, "Расширение найдено: " + manifests.Count, TimeSpan.Zero, details)
            : new CheckResult(CheckStatus.Fail, "Расширение «Адаптер Рутокен» не найдено", TimeSpan.Zero, details));
    }
}

public sealed class Check13_RutokenExtensionStatus : ICheck
{
    public int Number => 13;
    public string DisplayName => "Адаптер Рутокен: статус";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        foreach (string profile in LinuxOps.BrowserProfiles())
        {
            foreach (string prefFile in new[] { "Preferences", "Secure Preferences" })
            {
                string path = Path.Combine(profile, prefFile);
                if (!File.Exists(path)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    if (!doc.RootElement.TryGetProperty("extensions", out var ext)
                        || !ext.TryGetProperty("settings", out var settings)) continue;
                    foreach (var prop in settings.EnumerateObject())
                    {
                        if (!RutokenExtensionLocator.IsRutoken(prop.Name)) continue;
                        int state = prop.Value.TryGetProperty("state", out var s) ? s.GetInt32() : 0;
                        details[prop.Name] = "state=" + state;
                        if (state == 1)
                            return Task.FromResult(new CheckResult(CheckStatus.Success,
                                "Расширение включено", TimeSpan.Zero, details));
                    }
                }
                catch (Exception ex) { details["Ошибка"] = ex.Message; }
            }
        }
        return Task.FromResult(new CheckResult(CheckStatus.Fail,
            "Включённое расширение Рутокен не найдено", TimeSpan.Zero, details));
    }
}

public sealed class Check14_RutokenExtensionVersion : ICheck
{
    public int Number => 14;
    public string DisplayName => "Адаптер Рутокен: версия";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        Version? max = null;
        foreach (string manifest in RutokenExtensionLocator.FindManifests())
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
                if (!doc.RootElement.TryGetProperty("version", out var v)) continue;
                if (!Version.TryParse(v.GetString(), out var version)) continue;
                if (max == null || version > max) max = version;
                details[Path.GetFileName(Path.GetDirectoryName(manifest) ?? string.Empty)] = version.ToString();
            }
            catch (Exception ex) { details["Ошибка"] = ex.Message; }
        }
        if (max == null)
            return Task.FromResult(new CheckResult(CheckStatus.Fail, "Версия расширения не определена", TimeSpan.Zero, details));

        bool ok = max >= new Version(1, 1, 0, 0);
        return Task.FromResult(new CheckResult(ok ? CheckStatus.Success : CheckStatus.Fail,
            ok ? "Версия " + max + " не ниже 1.1.0.0" : "Устаревшая версия " + max, TimeSpan.Zero, details));
    }
}

internal static class RutokenExtensionLocator
{
    public static bool IsRutoken(string text)
        => text.Contains("Рутокен", StringComparison.OrdinalIgnoreCase)
        || text.Contains("Rutoken", StringComparison.OrdinalIgnoreCase);

    public static List<string> FindManifests()
    {
        var result = new List<string>();
        foreach (string profile in LinuxOps.BrowserProfiles())
        {
            string extRoot = Path.Combine(profile, "Extensions");
            if (!Directory.Exists(extRoot)) continue;
            foreach (string id in Directory.GetDirectories(extRoot))
            {
                foreach (string verDir in Directory.GetDirectories(id))
                {
                    string manifest = Path.Combine(verDir, "manifest.json");
                    if (!File.Exists(manifest)) continue;
                    try
                    {
                        string text = File.ReadAllText(manifest);
                        if (IsRutoken(text)) result.Add(manifest);
                    }
                    catch { }
                }
            }
        }
        return result;
    }
}

public sealed class Check07_RutokenToken : ICheck
{
    public int Number => 7;
    public string DisplayName => "Ключ Рутокен ЭЦП 3.0 (USB)";
    public bool IsNetwork => false;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        var (_, output) = await LinuxOps.RunAsync("lsusb", Array.Empty<string>(), ct, 4000).ConfigureAwait(false);
        bool found = output.Contains("0a89", StringComparison.OrdinalIgnoreCase)
            || output.Contains("Rutoken", StringComparison.OrdinalIgnoreCase);
        if (found) details["Source"] = "lsusb";

        if (!found && Directory.Exists("/sys/bus/usb/devices"))
        {
            foreach (string file in Directory.GetFiles("/sys/bus/usb/devices", "idVendor", SearchOption.AllDirectories))
            {
                string vendor = File.ReadAllText(file).Trim();
                if (vendor.Equals("0a89", StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    details["Source"] = file;
                    break;
                }
            }
        }

        return new CheckResult(found ? CheckStatus.Success : CheckStatus.Fail,
            found ? "Ключ Рутокен обнаружен" : "Ключ Рутокен не обнаружен", TimeSpan.Zero, details);
    }
}

public sealed class Check08_RootCerts : ICheck
{
    public int Number => 8;
    public string DisplayName => "Корневые сертификаты";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        try
        {
            using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadOnly);
            int found = 0;
            int expired = 0;
            foreach (var cert in store.Certificates)
            {
                string subject = cert.Subject;
                if (!(subject.Contains("Минцифры", StringComparison.OrdinalIgnoreCase)
                    || subject.Contains("Минкомсвязь", StringComparison.OrdinalIgnoreCase)
                    || subject.Contains("ПСБ", StringComparison.OrdinalIgnoreCase)
                    || subject.Contains("PSB", StringComparison.OrdinalIgnoreCase))) continue;
                if (DateTime.Now < cert.NotAfter && DateTime.Now > cert.NotBefore) found++;
                else expired++;
            }
            details["Действительные"] = found.ToString();
            details["Просроченные"] = expired.ToString();
            bool ok = found > 0 && expired == 0;
            return Task.FromResult(new CheckResult(ok ? CheckStatus.Success : CheckStatus.Fail,
                ok ? "Найдено " + found + " доверенных сертификатов"
                    : "Эталонные сертификаты отсутствуют или просрочены", TimeSpan.Zero, details));
        }
        catch (Exception ex)
        {
            details["Ошибка"] = ex.Message;
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "Не удалось прочитать хранилище сертификатов", TimeSpan.Zero, details));
        }
    }
}

public sealed class Check09_Crl : ICheck, IProxyAware
{
    public int Number => 9;
    public string DisplayName => "СОС / CRL";
    public bool IsNetwork => true;
    public ProxySettings? Proxy { get; set; }

    private static readonly (string Name, string[] Urls)[] Groups =
    {
        ("1-я группа (ЦБ РФ)", new[]
        {
            "http://crl1.ca.cbr.ru/aucbr-D944F67B23B815C9803690ECFE34B2C5F09652A2.crl",
            "http://crl2.ca.cbr.ru/aucbr-D944F67B23B815C9803690ECFE34B2C5F09652A2.crl"
        }),
        ("2-я группа (РТ/Ростелеком)", new[]
        {
            "http://reestr-pki.ru/cdp/guc2022.crl",
            "http://company.rt.ru/cdp/guc2022.crl",
            "http://rostelecom.ru/cdp/guc2022.crl"
        })
    };

    private static readonly HttpClient DirectHttp = new(new SocketsHttpHandler { UseProxy = false })
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        HttpClient? proxyHttp = null;
        if (Proxy != null && Proxy.IsConfigured)
        {
            var webProxy = new WebProxy(Proxy.Host, Proxy.Port);
            if (!string.IsNullOrEmpty(Proxy.User))
                webProxy.Credentials = new NetworkCredential(Proxy.User, Proxy.Password);
            proxyHttp = new HttpClient(new SocketsHttpHandler { Proxy = webProxy, UseProxy = true })
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            details["Прокси"] = Proxy.Host + ":" + Proxy.Port;
        }
        var http = proxyHttp ?? DirectHttp;
        bool allOk = true;
        try
        {
            foreach (var (groupName, urls) in Groups)
            {
                bool anyOk = false;
                var results = new List<string>();
                foreach (string url in urls)
                {
                    bool ok = await HttpOkAsync(http, url, ct).ConfigureAwait(false);
                    results.Add(url + "=" + (ok ? "OK" : "FAIL"));
                    if (ok) anyOk = true;
                }
                details[groupName] = string.Join("; ", results);
                if (!anyOk) allOk = false;
            }
            return new CheckResult(allOk ? CheckStatus.Success : CheckStatus.Fail,
                allOk ? "Доступен минимум один СОС из каждой группы"
                      : "Не доступен ни один СОС из одной из групп", TimeSpan.Zero, details);
        }
        finally
        {
            proxyHttp?.Dispose();
        }
    }

    private static async Task<bool> HttpOkAsync(HttpClient http, string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch { return false; }
    }
}

public sealed class Check12_TlsGost : ICheck, IProxyAware
{
    public int Number => 12;
    public string DisplayName => "TLS-ГОСТ (порт 9443)";
    public bool IsNetwork => true;
    public ProxySettings? Proxy { get; set; }

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        const string Host = "corporate.psbank.ru";
        const int Port = 9443;
        try
        {
            using var tunnel = await ProxyConnector.OpenAsync(Host, Port, Proxy,
                TimeSpan.FromSeconds(7), ct).ConfigureAwait(false);
            using var ssl = new SslStream(tunnel.Stream, leaveInnerStreamOpen: false);

            X509Certificate2? serverCert = null;
            SslPolicyErrors errors = SslPolicyErrors.None;
            var options = new SslClientAuthenticationOptions
            {
                TargetHost = Host,
                EnabledSslProtocols = SslProtocols.Tls12,
                RemoteCertificateValidationCallback = (_, cert, _, policy) =>
                {
                    errors = policy;
                    if (cert != null) serverCert = new X509Certificate2(cert);
                    return true;
                }
            };
            await ssl.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);

            int cipher = (int)ssl.NegotiatedCipherSuite;
            bool gost = cipher is 0xFF85 or 0xFF86 or 0x0081 or 0x0082 or 0x0083 or 0x0084 or 0xC100 or 0xC101;
            bool target = cipher == 0xFF85;
            bool mismatch = errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch);

            var details = new Dictionary<string, string>
            {
                ["CipherSuiteHex"] = $"0x{cipher:X4}",
                ["TargetSuite"] = "0xFF85 TLS_GOSTR341112_256_WITH_28147_CNT_IMIT",
                ["HostNameMismatch"] = mismatch.ToString()
            };
            if (tunnel.ViaProxy && Proxy != null)
                details["Прокси"] = Proxy.Host + ":" + Proxy.Port;
            if (serverCert != null)
            {
                details["Subject"] = serverCert.Subject;
                details["Thumbprint"] = serverCert.Thumbprint ?? string.Empty;
                serverCert.Dispose();
            }

            if (mismatch)
                return new CheckResult(CheckStatus.Fail,
                    "Сертификат сервера не соответствует узлу — возможна подмена прокси/DLP", TimeSpan.Zero, details);
            if (target)
                return new CheckResult(CheckStatus.Success, "Согласован целевой ГОСТ-шифронабор 0xFF85", TimeSpan.Zero, details);
            if (gost)
                return new CheckResult(CheckStatus.Success, $"Согласован альтернативный ГОСТ-набор 0x{cipher:X4}", TimeSpan.Zero, details);
            return new CheckResult(CheckStatus.Fail, $"ГОСТ-шифронабор не согласован (0x{cipher:X4})", TimeSpan.Zero, details);
        }
        catch (OperationCanceledException)
        {
            return new CheckResult(CheckStatus.Fail, "Проверка отменена", TimeSpan.Zero, new Dictionary<string, string>());
        }
        catch (Exception ex)
        {
            return new CheckResult(CheckStatus.Fail, "TLS-рукопожатие не удалось: " + ex.Message, TimeSpan.Zero,
                new Dictionary<string, string> { ["Hint"] = "Проверьте КриптоПро CSP и доступность порта 9443" });
        }
    }
}
