using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;

namespace GostSpike
{
    internal static class Program
    {
        private const string Host = "corporate.psbank.ru";
        private const string ExpectedIp = "91.223.63.17";
        private const int Port = 9443;
        private const int TimeoutMs = 7000;

        private static async Task<int> Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            Console.WriteLine("=== Спайк TLS-ГОСТ: чек 12, узел " + Host + ":" + Port + " ===");
            Console.WriteLine("Таймаут сетевых операций: " + TimeoutMs + " мс (ТЗ: 5-7 с)");
            Console.WriteLine();

            // 1. DNS
            Console.WriteLine("[1/5] Разрешение DNS: " + Host);
            IPAddress[] addresses;
            try
            {
                addresses = Dns.GetHostAddresses(Host);
            }
            catch (Exception ex)
            {
                Console.WriteLine("      ОШИБКА DNS: " + ex.Message);
                return 3;
            }

            if (addresses.Length == 0)
            {
                Console.WriteLine("      DNS не вернул адресов.");
                return 3;
            }

            IPAddress ip = addresses[0];
            bool ipMatches = string.Equals(ip.ToString(), ExpectedIp, StringComparison.OrdinalIgnoreCase);
            Console.WriteLine("      Разрешено: " + ip.ToString() +
                (ipMatches
                    ? " (совпадает с ожидаемым " + ExpectedIp + ")"
                    : " (ОЖИДАЕМЫЙ " + ExpectedIp + " НЕ СОВПАЛ)"));
            Console.WriteLine();

            // 2. TCP
            Console.WriteLine("[2/5] TCP-подключение к " + ip.ToString() + ":" + Port.ToString() + " ...");
            var tcp = new TcpClient();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var connectTask = tcp.ConnectAsync(ip, Port);
                var done = await Task.WhenAny(connectTask, Task.Delay(TimeoutMs)).ConfigureAwait(false);
                if (done != connectTask)
                {
                    Console.WriteLine("      ТАЙМАУТ: порт " + Port.ToString() + " недоступен (более " + TimeoutMs.ToString() + " мс).");
                    return 3;
                }
                await connectTask.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Console.WriteLine("      ОТКАЗ TCP: " + ex.Message);
                return 3;
            }
            sw.Stop();
            Console.WriteLine("      Соединение установлено за " + sw.ElapsedMilliseconds.ToString() + " мс.");
            Console.WriteLine();

            // 3. TLS-рукопожатие
            Console.WriteLine("[3/5] TLS-рукопожатие (TLS 1.2, валидация сертификата отключена для диагностики)...");
            SslStream ssl = new SslStream(tcp.GetStream(), false,
                (_, _, _, _) => true);
            try
            {
                var options = new SslClientAuthenticationOptions
                {
                    TargetHost = Host,
                    EnabledSslProtocols = SslProtocols.Tls12,                    
                };
                var handshake = ssl.AuthenticateAsClientAsync(options);
                var hsDone = await Task.WhenAny(handshake, Task.Delay(TimeoutMs)).ConfigureAwait(false);
                if (hsDone != handshake)
                {
                    Console.WriteLine("      Рукопожатие не завершено за " + TimeoutMs.ToString() + " мс.");
                    return 1;
                }
                await handshake.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Console.WriteLine("      Рукопожатие не удалось: " + ex.Message);
                Console.WriteLine("      Подсказки: КриптоПро CSP в SChannel, корпоративный прокси/DLP,");
                Console.WriteLine("      требование сервером клиентского сертификата (mTLS).");
                ssl.Dispose();
                tcp.Dispose();
                return 1;
            }
            Console.WriteLine("      Рукопожатие завершено. Протокол: " + ssl.SslProtocol.ToString());
            Console.WriteLine();

            // 4. Шифронабор
            Console.WriteLine("[4/5] Согласованный шифронабор:");
            int suiteCode = (int)ssl.NegotiatedCipherSuite;
            string suiteHex = "0x" + suiteCode.ToString("X4");
            Console.WriteLine("      Код: " + suiteHex + " (" + ssl.NegotiatedCipherSuite.ToString() + ")");

            if (suiteCode == 0xFF85)
            {
                Console.WriteLine("      *** ЦЕЛЕВОЙ ГОСТ-НАБОР 0xFF85 СОГЛАСОВАН ***");
            }
            else if (suiteCode == 0xFF86)
            {
                Console.WriteLine("      Согласован ГОСТ-набор 0xFF86 (близкий к целевому).");
            }
            else if (suiteCode >= 0x0081 && suiteCode <= 0x0084)
            {
                Console.WriteLine("      Согласован устаревший ГОСТ-набор.");
            }
            else if (suiteCode == 0xC100 || suiteCode == 0xC101)
            {
                Console.WriteLine("      Согласован современный ГОСТ-набор (RFC 9189).");
            }
            else
            {
                Console.WriteLine("      ГОСТ-набор НЕ согласован (стандартный шифронабор).");
            }
            Console.WriteLine();

            // 5. Сертификат сервера
            Console.WriteLine("[5/5] Сертификат сервера:");
            try
            {
                var raw = ssl.RemoteCertificate;
                if (raw != null)
                {
                    using var cert = new X509Certificate2(raw);
                    Console.WriteLine("      Субъект:   " + cert.Subject);
                    Console.WriteLine("      Издатель:  " + cert.Issuer);
                    Console.WriteLine("      Действует: с " + cert.NotBefore.ToString("dd.MM.yyyy") + " по " + cert.NotAfter.ToString("dd.MM.yyyy"));
                    Console.WriteLine("      Отпечаток SHA-1: " + cert.Thumbprint);
                }
                else
                {
                    Console.WriteLine("      Сервер не передал сертификат.");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("      Не удалось разобрать сертификат: " + ex.Message);
            }
            Console.WriteLine();

            // Отклик узла
            Console.WriteLine("Отклик узла (HTTP GET /):");
            try
            {
                byte[] request = Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: " + Host + "\r\nConnection: close\r\n\r\n");
                ssl.Write(request, 0, request.Length);
                ssl.Flush();
                var buffer = new byte[8192];
                int read = ssl.Read(buffer, 0, buffer.Length);
                if (read > 0)
                {
                    string response = Encoding.UTF8.GetString(buffer, 0, Math.Min(read, 1024));
                    Console.WriteLine("------ начало ответа ------");
                    Console.WriteLine(response);
                    Console.WriteLine("------ конец фрагмента ----");
                }
                else
                {
                    Console.WriteLine("      Пустой ответ.");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("      Не удалось получить отклик: " + ex.Message);
            }

            ssl.Dispose();
            tcp.Dispose();

            Console.WriteLine();
            if (suiteCode == 0xFF85 || suiteCode == 0xFF86 || (suiteCode >= 0x0081 && suiteCode <= 0x0084) || suiteCode == 0xC100 || suiteCode == 0xC101)
            {
                Console.WriteLine("ИТОГ: УСПЕХ - ГОСТ-шифронабор согласован (код выхода 0).");
                return 0;
            }
            Console.WriteLine("ИТОГ: TCP и TLS работают, но целевой ГОСТ-набор не согласован (код выхода 2).");
            return 2;
        }
    }
}
