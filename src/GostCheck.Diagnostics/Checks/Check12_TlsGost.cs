using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check12_TlsGost : ICheck, IProxyAware
{
    public int Number => 12;
    public string DisplayName => "TLS-ГОСТ (порт 9443)";
    public bool IsNetwork => true;

    /// <summary>Настройки прокси разделяются с остальными сетевыми проверками.</summary>
    public ProxySettings? Proxy { get; set; }

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        const string Host = "corporate.psbank.ru";
        const int Port = 9443;

        try
        {
            using var tunnel = await ProxyConnector.OpenAsync(Host, Port, Proxy,
                TimeSpan.FromSeconds(7), ct).ConfigureAwait(false);
            using var sslStream = new SslStream(tunnel.Stream, leaveInnerStreamOpen: false);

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
                    if (cert != null)
                    {
                        serverCert?.Dispose();
                        serverCert = new X509Certificate2(cert);
                    }
                    return true;
                }
            };

            await sslStream.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);

            var cipher = sslStream.NegotiatedCipherSuite;
            var cipherInt = (int)cipher;
            var isGost = cipherInt is 0xFF85 or 0xFF86 or 0x0081 or 0x0082 or 0x0083 or 0x0084 or 0xC100 or 0xC101;
            var isTarget = cipherInt == 0xFF85;

            // Признак подмены сертификата прокси/DLP — несовпадение имени узла.
            var hostMismatch = policyErrors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch);
            var chainError = policyErrors.HasFlag(SslPolicyErrors.RemoteCertificateChainErrors);
            // Отсутствие сертификата — это не «пустая цепочка», а недоверенное
            // соединение: раньше этот флаг игнорировался и проверка могла
            // показать успех с пустыми Subject/Issuer.
            var certificateMissing =
                policyErrors.HasFlag(SslPolicyErrors.RemoteCertificateNotAvailable);
            bool hasCertificate = serverCert != null;

            var details = new Dictionary<string, string>
            {
                ["CipherSuiteHex"] = $"0x{cipherInt:X4}",
                ["CipherSuiteName"] = SuiteName(cipherInt),
                ["IsGost"] = isGost.ToString(),
                ["SuiteMatch"] = isTarget ? "целевой 0xFF85" : (isGost ? "альтернативный ГОСТ" : "не ГОСТ"),
                ["TargetSuite"] = "0xFF85 TLS_GOSTR341112_256_WITH_28147_CNT_IMIT",
                ["HostNameMismatch"] = hostMismatch.ToString(),
                ["ChainError"] = chainError.ToString(),
                ["CertificateMissing"] = certificateMissing.ToString()
            };

            if (tunnel.ViaProxy && Proxy != null)
                details["Прокси"] = Proxy.Host + ":" + Proxy.Port;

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
            if (certificateMissing || !hasCertificate)
            {
                status = CheckStatus.Fail;
                msg = "Сервер не предъявил сертификат TLS — соединение не может быть доверенным";
            }
            else if (hostMismatch || chainError)
            {
                status = CheckStatus.Fail;
                msg = hostMismatch
                    ? "Сертификат сервера не соответствует узлу — возможна подмена прокси/DLP"
                    : "Цепочка сертификата сервера не проверена — возможна подмена прокси/DLP";
            }
            else if (isTarget)
            {
                status = CheckStatus.Success;
                msg = $"Согласован целевой ГОСТ-шифронабор 0x{cipherInt:X4} " +
                      "(" + SuiteName(cipherInt) + ")";
            }
            else if (isGost)
            {
                // По требованиям совместимости любой ГОСТ-набор считается успехом,
                // но в отчёте явно фиксируется, что набор не целевой.
                status = CheckStatus.Success;
                msg = $"Согласован альтернативный ГОСТ-шифронабор 0x{cipherInt:X4} " +
                      "(" + SuiteName(cipherInt) + "); целевой 0xFF85 не согласован";
            }
            else
            {
                status = CheckStatus.Fail;
                msg = $"Соединение установлено, но ГОСТ-набор не согласован (получен 0x{cipherInt:X4})";
            }

            return new CheckResult(status, msg, TimeSpan.Zero, details);
        }
        catch (OperationCanceledException)
        {
            return new CheckResult(CheckStatus.Fail, "Проверка отменена",
                TimeSpan.Zero, new Dictionary<string, string>());
        }
        catch (Exception ex)
        {
            return new CheckResult(CheckStatus.Fail,
                $"TLS-рукопожатие не удалось: {ex.Message}",
                TimeSpan.Zero,
                new Dictionary<string, string> { ["Hint"] = "Проверьте установку КриптоПро CSP и доступность порта 9443" });
        }
    }

    /// <summary>Человекочитаемое имя ГОСТ-шифронабора по его коду.</summary>
    private static string SuiteName(int code) => code switch
    {
        0xFF85 => "TLS_GOSTR341112_256_WITH_28147_CNT_IMIT",
        0xFF86 => "TLS_GOSTR341112_256_WITH_GOSTR3411_2012_256",
        0x0081 => "TLS_GOSTR34102001_GOSTR3411_GOSTR3411_94_WITH_28147_CNT_IMIT",
        0x0082 => "TLS_GOSTR34102001_GOSTR3411_GOSTR3411_94_WITH_28147_CNT_IMIT (вар. 2)",
        0x0083 => "TLS_GOSTR341001_WITH_28147_CNT_IMIT",
        0x0084 => "TLS_GOSTR341001_WITH_GOSTR3411_94_GOSTR3411_94_CBC",
        0xC100 => "TLS_GOSTR341112_256_WITH_KUZNYECHIK_CTR_OMAC",
        0xC101 => "TLS_GOSTR341112_256_WITH_MAGMA_CTR_OMAC",
        _ => "неизвестный набор"
    };
}
