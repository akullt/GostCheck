namespace GostCheck.Astra.Diagnostics;

/// <summary>
/// Реализуют проверки, умеющие работать через пользовательский прокси.
/// </summary>
public interface IProxyAware
{
    /// <summary>null или неактивные настройки = работа напрямую.</summary>
    ProxySettings? Proxy { get; set; }
}
