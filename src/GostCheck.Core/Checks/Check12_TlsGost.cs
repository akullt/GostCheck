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

            var options = new SslClientAuthenticationOptions
            {
                TargetHost = Host,
                EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12,
                // Валидация сертификата — ручная (спайк), для тестирования согласования набора
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            };

            await sslStream.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);

            var cipher = sslStream.NegotiatedCipherSuite;
            var cipherInt = (int)cipher;
            var isGost = cipherInt is 0xFF85 or 0xFF86 or 0x0081 or 0x0082 or 0x0083 or 0x0084 or 0xC100 or 0xC101;

            var details = new Dictionary<string, string>
            {
                ["CipherSuiteHex"] = $"0x{cipherInt:X4}",
                ["CipherSuiteName"] = cipher.ToString(),
                ["IsGost"] = isGost.ToString()
            };

            if (sslStream.RemoteCertificate is X509Certificate remote)
            {
                var x = new X509Certificate2(remote);
                details["Subject"] = x.Subject;
                details["Issuer"] = x.Issuer;
                details["NotAfter"] = x.NotAfter.ToString("yyyy-MM-dd");
            }

            CheckStatus status;
            string msg;
            if (isGost)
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
