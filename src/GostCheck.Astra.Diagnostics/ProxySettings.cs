namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Параметры пользовательского прокси-сервера. Хранятся только в памяти
/// процесса; по умолчанию прокси выключен и сетевые проверки работают напрямую.
/// </summary>
public sealed class ProxySettings
{
    public bool Enabled { get; set; }

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 8080;

    public string User { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>Прокси реально используется только при заполненных адресе и порте.</summary>
    public bool IsConfigured => Enabled
        && !string.IsNullOrWhiteSpace(Host)
        && Port is > 0 and < 65536;

    /// <summary>Сброс параметров с обнулением копий секретов в памяти.</summary>
    public void Clear()
    {
        SecretCleaner.Zero(Host);
        SecretCleaner.Zero(User);
        SecretCleaner.Zero(Password);

        Enabled = false;
        Host = string.Empty;
        User = string.Empty;
        Password = string.Empty;
        Port = 8080;
    }
}
