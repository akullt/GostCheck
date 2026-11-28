namespace GostCheck.Core.Checks;

public sealed class Check04_CryptoProVersion : ICheck
{
    public int Number => 4;
    public string DisplayName => "КриптоПро CSP (версия)";
    public bool IsNetwork => false;

    private static readonly string[] Allowed = { "5.0.13000", "5.0.13003" };

    public Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var version = Check03_CryptoPro.GetCspVersion();
        if (string.IsNullOrWhiteSpace(version))
            return Task.FromResult(new CheckResult(CheckStatus.Fail,
                "КриптоПро CSP не установлен", TimeSpan.Zero, new Dictionary<string, string>()));

        var baseVersion = version.Split(' ')[0];
        var ok = Allowed.Any(a => baseVersion.StartsWith(a, StringComparison.Ordinal));

        return Task.FromResult(new CheckResult(
            ok ? CheckStatus.Success : CheckStatus.Fail,
            ok ? $"Версия {version} поддерживается"
               : $"Версия {version} не входит в допустимый список",
            TimeSpan.Zero,
            new Dictionary<string, string> { ["Allowed"] = string.Join(", ", Allowed) }));
    }
}
