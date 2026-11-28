using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace GostCheck.Core.Checks;

public sealed class Check12_TlsGost : ICheck
{
    public int Number => 12;
    public string DisplayName => "TLS-ГОСТ (порт 9443)";
    public bool IsNetwork => true;

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        const string Host = "corporate.psbank.ru";
        const int Port = 9443;

        try
        {
            using var tcp = new System.Net.Sockets.TcpClient();
            var connect = tcp.ConnectAsync(Host, Port);
            var done = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(7), ct)).ConfigureAwait(false);
            if (done != connect)
                return new CheckResult(CheckStatus.Fail,
                    $"TCP-подключение к {Host}:{Port} не выполнено (таймаут)",
                    TimeSpan.FromSeconds(7), new Dictionary<string, string>());
            await connect.ConfigureAwait(false);

            using var sslStream = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);

            X509Certificate2? serverCert = null;
            SslPolicyErrors policyErrors = SslPolicyErrors.None;

            var options = new SslClientAuthenticationOptions
            {
                TargetHost = Host,
                EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12,
                // Рукопожатие пропускаем всегда (ГОСТ-цепочка может не проходить стандартную
                // валидацию .NET), но фиксируем сертификат и ошибки политики, чтобы оценить
                // подлинность узла отдельно после рукопожатия.
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    policyErrors = errors;
                    if (cert != null) serverCert = new X509Certificate2(cert);
                    return true;
                }
            };

            await sslStream.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);

            var cipher = sslStream.NegotiatedCipherSuite;
            var cipherInt = (int)cipher;
            var isGost = cipherInt is 0xFF85 or 0xFF86 or 0x0081 or 0x0082 or 0x0083 or 0x0084 or 0xC100 or 0xC101;

            // Признак подмены сертификата прокси/DLP — несовпадение имени узла.
            var hostMismatch = policyErrors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch);
            var chainError = policyErrors.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors);

            var details = new Dictionary<string, string>
            {
                ["CipherSuiteHex"] = $"0x{cipherInt:X4}",
                ["CipherSuiteName"] = cipher.ToString(),
                ["IsGost"] = isGost.ToString(),
                ["HostNameMismatch"] = hostMismatch.ToString(),
                ["ChainError"] = chainError.ToString()
            };

            if (serverCert is X509Certificate2 x)
            {
                details["Subject"] = x.Subject;
                details["Issuer"] = x.Issuer;
                details["NotAfter"] = x.NotAfter.ToString("yyyy-MM-dd");
                details["Thumbprint"] = x.Thumbprint ?? string.Empty;
                x.Dispose();
            }

            CheckStatus status;
            string msg;
            if (hostMismatch)
            {
                status = CheckStatus.Fail;
                msg = "Сертификат сервера не соответствует узлу — возможна подмена прокси/DLP";
            }
            else if (isGost)
            {
                status = CheckStatus.Success;
                msg = $"ГОСТ-шифронабор согласован: 0x{cipherInt:X4}";
            }
            else
            {
                status = CheckStatus.Fail;
                msg = $"Соединение установлено, но ГОСТ-набор не согласован (получен 0x{cipherInt:X4})";
            }

            return new CheckResult(status, msg, TimeSpan.Zero, details);
        }
        catch (Exception ex)
        {
            return new CheckResult(CheckStatus.Fail,
                $"TLS-рукопожатие не удалось: {ex.Message}",
                TimeSpan.Zero,
                new Dictionary<string, string> { ["Hint"] = "Проверьте установку КриптоПро CSP и доступность порта 9443" });
        }
    }
}
