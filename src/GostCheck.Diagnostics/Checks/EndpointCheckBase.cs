using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks
{
    public abstract class EndpointCheckBase : ICheck
    {
        public abstract int Number { get; }
        public abstract string DisplayName { get; }
        public virtual bool IsNetwork => true;

        public virtual string Host => "corporate.psbank.ru";
        public virtual int Port => 443;
        public virtual int TimeoutMs => 6000;

        public virtual async Task<CheckResult> ExecuteAsync(CancellationToken ct)
        {
            var details = new Dictionary<string, string>();
            details["Host"] = Host;
            details["Port"] = Port.ToString();

            var tcp = new TcpClient();
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var connect = tcp.ConnectAsync(Host, Port);
                var done = await Task.WhenAny(connect, Task.Delay(TimeoutMs, ct)).ConfigureAwait(false);
                if (done != connect)
                {
                    sw.Stop();
                    // Отмену нужно отличать от истечения таймаута: Task.Delay(…, ct)
                    // завершается и в том, и в другом случае.
                    var message = ct.IsCancellationRequested
                        ? "Проверка отменена"
                        : "Таймаут подключения (" + TimeoutMs.ToString() + " мс)";
                    return new CheckResult(CheckStatus.Fail, message, sw.Elapsed, details);
                }

                await connect.ConfigureAwait(false);
                sw.Stop();
                details["Время подключения, мс"] = sw.ElapsedMilliseconds.ToString();
                return new CheckResult(
                    CheckStatus.Success,
                    "Порт " + Port.ToString() + " доступен",
                    sw.Elapsed, details);
            }
            catch (Exception ex)
            {
                sw.Stop();
                details["Ошибка"] = ex.Message;
                return new CheckResult(
                    CheckStatus.Fail,
                    "Подключение не удалось: " + ex.Message,
                    sw.Elapsed, details);
            }
            finally
            {
                tcp.Dispose();
            }
        }
    }
}
