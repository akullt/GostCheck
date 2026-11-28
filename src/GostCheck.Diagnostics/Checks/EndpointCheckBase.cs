using System.Net.Sockets;

namespace GostCheck.Diagnostics.Checks;

/// <summary>
/// Базовая проверка TCP-порта. При включённых пользовательских настройках
/// прокси соединение устанавливается через HTTP CONNECT, иначе напрямую.
/// </summary>
public abstract class EndpointCheckBase : ICheck, IProxyAware
{
    public abstract int Number { get; }
    public abstract string DisplayName { get; }
    public virtual bool IsNetwork => true;

    public virtual string Host => "corporate.psbank.ru";
    public virtual int Port => 443;
    public virtual int TimeoutMs => 6000;

    /// <summary>Настройки прокси разделяются со всеми сетевыми проверками.</summary>
    public ProxySettings? Proxy { get; set; }

    public virtual async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>
        {
            ["Host"] = Host,
            ["Port"] = Port.ToString(),
        };

        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            using var tunnel = await ProxyConnector.OpenAsync(Host, Port, Proxy,
                TimeSpan.FromMilliseconds(TimeoutMs), ct).ConfigureAwait(false);
            sw.Stop();

            if (tunnel.ViaProxy && Proxy != null)
                details["Прокси"] = Proxy.Host + ":" + Proxy.Port;
            details["Время подключения, мс"] = sw.ElapsedMilliseconds.ToString();

            return new CheckResult(
                CheckStatus.Success,
                "Порт " + Port + " доступен",
                sw.Elapsed, details);
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            return new CheckResult(CheckStatus.Fail, "Проверка отменена", sw.Elapsed, details);
        }
        catch (Exception ex)
        {
            sw.Stop();
            details["Ошибка"] = ex.Message;
            return new CheckResult(CheckStatus.Fail,
                "Подключение не удалось: " + ex.Message, sw.Elapsed, details);
        }
    }
}
