using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Principal;
using GostCheck.Diagnostics;
using GostCheck.Diagnostics.Checks;

namespace GostCheck.Setup.Actions;

/// <summary>
/// Полностью автоматическая тихая установка КриптоПро CSP 5.0.13000 (R3).
/// Дистрибутив берётся без входа в личный кабинет; подпись и контрольная сумма
/// проверяются до запуска установщика.
/// </summary>
public sealed class InstallCryptoProAction : SetupActionBase
{
    internal const string TargetVersion = "5.0.13000";

    /// <summary>Подписанная сборка 5.0.13000 (awi-сертификат CRYPTO-PRO LLC).</summary>
    internal const string MirrorUrl = "https://ecp-shop.ru/files/CryptoPro-5.0.13000.exe";

    internal const string ExpectedSha256 =
        "924F9EFE0EB367F44063284671EF6D5C349B98265264E056AE74FE2795CCC115";

    /// <summary>SHA256 резервной сборки вендора 5.0.13840.</summary>
    internal const string FallbackSha256 =
        "B2873BE5AC61EA56254CAC78CBD5819BAFD9876A5147EFA6B84D4EA9E8429681";

    /// <summary>Отпечаток EV-сертификата CRYPTO-PRO LLC.</summary>
    internal const string ExpectedSignerThumbprint =
        "EF7CCF3819D7F5B04B11B6875F86130DA4BD99C6";

    /// <summary>Резервный публичный endpoint вендора (без регистрации, но последняя сборка).</summary>
    internal const string VendorUrl = "https://cryptopro.ru/products/downloads/getfast";

    private const string TrialForm =
        "name=GostCheck&email=gostcheck%40example.com&organization=GostCheck" +
        "&signature=true&os=Windows&product=csp";

    public InstallCryptoProAction(ActionDefinition definition, ActionJournal journal,
        ProxySettings? proxy, AdminCredential? credential)
        : base(definition.Name, definition.RelatedCheckNumber, journal, proxy, credential)
    {
    }

    protected override async Task<ActionResult> ExecuteCoreAsync(Action<string> report, CancellationToken ct)
    {
        string dir = SecureTemp.CreateActionDirectory("csp");
        string file = Path.Combine(dir, "CryptoPro-5.0.13000.exe");
        string log = Path.Combine(dir, "csp-install.log");
        string headers = Path.Combine(dir, "csp-download-headers.txt");

        report("Скачивание КриптоПро CSP " + TargetVersion);
        bool downloaded = await DownloadAsync(file, MirrorUrl, null, null, ct).ConfigureAwait(false);
        string version = TargetVersion;

        if (!downloaded || !File.Exists(file))
        {
            report("Зеркало недоступно — запрос ознакомительной сборки на сайте вендора");
            downloaded = await DownloadAsync(file, VendorUrl, TrialForm, headers, ct)
                .ConfigureAwait(false);
            if (!downloaded || !File.Exists(file))
                return ActionResult.Fail("Не удалось скачать дистрибутив КриптоПро CSP");

            version = ReadHeader(headers, "Version") ?? "последняя";
            if (!Sha256(file).Equals(FallbackSha256, StringComparison.OrdinalIgnoreCase))
                return ActionResult.Fail("SHA256 резервной сборки вендора не совпал — установка отменена");
        }
        else if (!Sha256(file).Equals(ExpectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            return ActionResult.Fail("SHA256 дистрибутива не совпал с ожидаемым — установка отменена");
        }

        long length = new FileInfo(file).Length;
        if (length < 5L * 1024 * 1024)
            return ActionResult.Fail($"Файл дистрибутива слишком мал ({length} байт) — загрузка неполная");
        report($"Скачано {length / (1024 * 1024)} МБ, версия {version}");

        var signature = await DownloadHelper.VerifyAuthenticodeAsync(
            file, ct, ExpectedSignerThumbprint).ConfigureAwait(false);
        if (!signature.Valid)
            return ActionResult.Fail("Подпись или издатель дистрибутива не совпадает: " + signature.Status);
        report("Подпись CRYPTO-PRO LLC действительна. Тихая установка...");

        if (File.Exists(log)) File.Delete(log);
        DateTime started = DateTime.Now.AddSeconds(-5);

        bool alreadyElevated = new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);

        int code;
        if (Credential != null)
            code = await Elevation.RunAsync(Credential,
                () => RunInstallerAsync(file, log, useRunAs: false, ct)).ConfigureAwait(false);
        else
            code = await RunInstallerAsync(file, log, useRunAs: !alreadyElevated, ct)
                .ConfigureAwait(false);

        // 3010 — успех, требуется перезагрузка (мы её подавляем /norestart).
        if (code != 0 && code != 3010)
        {
            if (code == -2)
                return ActionResult.Fail("Дистрибутив изменён после проверки подписи — установка отменена");
            if (code == -1223)
                return ActionResult.Fail("Установка отменена в окне UAC. Подтвердите повышение прав " +
                    "или введите учётные данные администратора на вкладке «Настройка».");
            if (code == 740)
                return ActionResult.Fail("Для установки нужны права администратора. " +
                    "Подтвердите UAC или введите учётные данные администратора.");
            return ActionResult.Fail("Установщик КриптоПро завершился с кодом " + code +
                ". Журнал: " + log);
        }

        // Бутстреппер может показать справку и завершиться с кодом 0, но после
        // исправления ключей этого не происходит. Дополнительно фиксируем,
        // писался ли лог MSI: если компоненты уже установлены, бандл ничего
        // не переустанавливает и лога нет — это нормально.
        bool hasMsiLog =
            File.Exists(log) && File.ReadAllText(log).Contains("completed successfully",
                StringComparison.OrdinalIgnoreCase);
        if (!hasMsiLog)
        {
            hasMsiLog = Directory.GetFiles(Path.GetTempPath(), "*.msi_*.log")
                .Any(f => File.GetLastWriteTime(f) >= started &&
                    (File.ReadAllText(f).Contains("completed successfully",
                        StringComparison.OrdinalIgnoreCase) ||
                     File.ReadAllText(f).Contains("успешно завершена",
                        StringComparison.OrdinalIgnoreCase)));
        }
        report(hasMsiLog ? "Установка подтверждена логом MSI" : "Лог MSI не создан (компоненты уже установлены)");

        string? installed = Check03_CryptoPro.GetCspVersion();
        report("Проверка установленной версии: " + (installed ?? "не найдена"));
        if (installed == null)
            return ActionResult.Fail("Установщик завершился, но КриптоПро CSP не найден в реестре");

        if (!CryptoProVersion.IsSupported(installed))
            return ActionResult.Fail($"В системе КриптоПро CSP {installed}, ожидалось {TargetVersion} или новее");

        return ActionResult.Ok($"КриптоПро CSP {version} установлен в тихом режиме " +
            $"(версия в системе: {installed})");
    }

    /// <summary>Аргументы бутстреппера: распаковка и установка без единого диалога.</summary>
    public static IReadOnlyList<string> BuildArguments(string log) => new[]
    {
        "-gm2",                  // распаковка без диалога (должен быть первым)
        "-silent",               // подавить диалоги бутстреппера
        "-norestart",            // не перезагружать компьютер
        "-noyandex",             // не устанавливать Яндекс Браузер из состава бандла
        "-lang", "rus",
        // Бутстреппер не понимает вложенные кавычки: путь к логу должен быть без пробелов.
        "-cadesargs", "/qn /norestart",
        "-args", "/qn /norestart KCLEVEL=1 /L*v " + ShortPath(log),
    };

    /// <summary>8.3-путь без пробелов — бутстреппер не экранирует вложенные кавычки.</summary>
    private static string ShortPath(string path)
    {
        if (!path.Contains(' ')) return path;
        var buffer = new System.Text.StringBuilder(1024);
        uint length = GetShortPathName(path, buffer, (uint)buffer.Capacity);
        return length > 0 ? buffer.ToString() : path;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern uint GetShortPathName(string longPath, System.Text.StringBuilder shortPath, uint bufferSize);

    /// <summary>Чтение заголовка из файла, сохранённого curl через -D.</summary>
    public static string? ReadHeader(string headersFile, string name)
    {
        if (!File.Exists(headersFile)) return null;
        foreach (var line in File.ReadAllLines(headersFile))
        {
            int colon = line.IndexOf(':');
            if (colon > 0 &&
                line.Substring(0, colon).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                return line.Substring(colon + 1).Trim();
        }
        return null;
    }

    private static string Sha256(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>Загрузка через curl.exe: надёжнее при больших файлах, чем веб-клиент PowerShell.</summary>
    private async Task<bool> DownloadAsync(string file, string url, string? post,
        string? headersFile, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("curl.exe")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-L");
        psi.ArgumentList.Add("--fail");
        psi.ArgumentList.Add("--retry");
        psi.ArgumentList.Add("3");
        psi.ArgumentList.Add("--max-time");
        psi.ArgumentList.Add("300");
        psi.ArgumentList.Add("-A");
        psi.ArgumentList.Add("Mozilla/5.0");
        if (post != null)
        {
            psi.ArgumentList.Add("-e");
            psi.ArgumentList.Add("https://cryptopro.ru/products/csp?csp=download");
            psi.ArgumentList.Add("-d");
            psi.ArgumentList.Add(post);
        }
        if (headersFile != null)
        {
            psi.ArgumentList.Add("-D");
            psi.ArgumentList.Add(headersFile);
        }
        string? proxyConfig = null;
        if (Proxy != null && Proxy.IsConfigured)
        {
            psi.ArgumentList.Add("--proxy");
            psi.ArgumentList.Add("http://" + Proxy.Host + ":" +
                Proxy.Port.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(Proxy.User))
            {
                // Пароль не должен попадать в командную строку процесса (видна через WMI).
                psi.ArgumentList.Add("--config");
                psi.ArgumentList.Add("-");
                proxyConfig = "proxy-user = \"" + EscapeCurlConfig(Proxy.User + ":" + Proxy.Password) + "\"\n";
            }
        }
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add(file);
        psi.ArgumentList.Add(url);

        var started = Process.Start(psi);
        if (started == null) return false;
        using var process = started;
        if (proxyConfig != null)
        {
            await process.StandardInput.WriteAsync(proxyConfig.AsMemory(), ct).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        string error = await process.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
        await process.StandardOutput.ReadToEndAsync(ct).ConfigureAwait(false);
        var wait = process.WaitForExitAsync(ct);
        var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(6), ct))
            .ConfigureAwait(false);
        if (completed != wait)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return false;
        }
        await wait.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            ReportDownloadError(error);
            return false;
        }
        return true;
    }

    private static string EscapeCurlConfig(string value)
    {
        if (value.Contains('\r') || value.Contains('\n'))
            throw new InvalidOperationException("Недопустимые символы в учётных данных прокси");
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }

    private static void ReportDownloadError(string error)
    {
        // Секреты (пароль прокси) в сообщение не попадают — только код ошибки curl.
        System.Diagnostics.Debug.WriteLine("curl: " + error.Trim());
    }

    private static async Task<int> RunInstallerAsync(string file, string log,
        bool useRunAs, CancellationToken ct)
    {
        // Повторная проверка прямо перед запуском (в уже повышенном контексте)
        // исключает подмену файла между первой проверкой и стартом установщика.
        var recheck = await DownloadHelper.VerifyAuthenticodeAsync(
            file, ct, ExpectedSignerThumbprint).ConfigureAwait(false);
        if (!recheck.Valid)
            return -2;

        var psi = new ProcessStartInfo(file)
        {
            UseShellExecute = useRunAs,
            CreateNoWindow = !useRunAs,
        };
        foreach (string arg in BuildArguments(log))
            psi.ArgumentList.Add(arg);
        if (useRunAs)
            psi.Verb = "runas";

        Process? process;
        try
        {
            process = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return -1223; // пользователь отказал в UAC
        }
        if (process == null)
            throw new InvalidOperationException("Не удалось запустить установщик КриптоПро CSP");
        using (process)
        {
            var wait = process.WaitForExitAsync(ct);
            var completed = await Task.WhenAny(wait, Task.Delay(TimeSpan.FromMinutes(10), ct))
                .ConfigureAwait(false);
            if (completed != wait)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return -1;
            }
            await wait.ConfigureAwait(false);
            return process.ExitCode;
        }
    }
}
