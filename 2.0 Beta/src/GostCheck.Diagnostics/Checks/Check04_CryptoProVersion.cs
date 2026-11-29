namespace GostCheck.Diagnostics.Checks;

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

        // Берём только числовую часть версии (до первого пробела) и сверяем точно,
        // чтобы версия вида "5.0.130001" не прошла как допустимая "5.0.13000".
        var baseVersion = version.Split(' ')[0];
        var ok = Version.TryParse(baseVersion, out var parsed)
                 && Allowed.Any(a => Version.TryParse(a, out var allowed) && parsed == allowed);

        return Task.FromResult(new CheckResult(
            ok ? CheckStatus.Success : CheckStatus.Fail,
            ok ? $"Версия {version} поддерживается"
               : $"Версия {version} не входит в допустимый список",
            TimeSpan.Zero,
            new Dictionary<string, string> { ["Allowed"] = string.Join(", ", Allowed) }));
    }
}
