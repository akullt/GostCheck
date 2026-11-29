namespace GostCheck.Diagnostics.Checks;

public sealed class Check04_CryptoProVersion : ICheck
{
    public int Number => 4;
    public string DisplayName => "КриптоПро CSP (версия)";
    public bool IsNetwork => false;

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var version = Check03_CryptoPro.GetCspVersion();
        if (string.IsNullOrWhiteSpace(version))
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "КриптоПро CSP не установлен", TimeSpan.Zero, new Dictionary<string, string>()));

        var ok = CryptoProVersion.IsSupported(version);

        return Task.FromResult(new CheckResult(
            ok ? CheckStatus.Success : CheckStatus.Fail,
            ok ? $"Версия {version} поддерживается"
               : $"Версия {version} ниже минимальной поддерживаемой",
            TimeSpan.Zero,
            new Dictionary<string, string> { ["Minimum"] = CryptoProVersion.Minimum.ToString() }));
    }
}
