namespace GostCheck.Diagnostics;

/// <summary>Единая проверка поддерживаемой версии КриптоПро CSP.</summary>
public static class CryptoProVersion
{
    public static readonly Version Minimum = new(5, 0, 13000);

    public static bool IsSupported(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return false;
        string baseVersion = version.Split(' ')[0];
        return Version.TryParse(baseVersion, out var parsed) && parsed >= Minimum;
    }
}
