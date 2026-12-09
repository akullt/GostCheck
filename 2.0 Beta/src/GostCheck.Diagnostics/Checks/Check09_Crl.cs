using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks;

public sealed class Check09_Crl : ICheck, IProxyAware
{
    public int Number => 9;
    public string DisplayName => "СОС / CRL";
    public bool IsNetwork => true;

    /// <summary>Настройки прокси разделяются с остальными сетевыми проверками.</summary>
    public ProxySettings? Proxy { get; set; }

    // Точные адреса СОС из инструкции по настройке ДБО (раздел 4)
    private static readonly (string Name, string[] Urls)[] Groups =
    {
        ("1-я группа (ЦБ РФ)", new[]
        {
            "http://crl1.ca.cbr.ru/aucbr-D944F67B23B815C9803690ECFE34B2C5F09652A2.crl",
            "http://crl2.ca.cbr.ru/aucbr-D944F67B23B815C9803690ECFE34B2C5F09652A2.crl"
        }),
        ("2-я группа (РТ/Ростелеком)", new[]
        {
            "http://reestr-pki.ru/cdp/guc2022.crl",
            "http://company.rt.ru/cdp/guc2022.crl",
            "http://rostelecom.ru/cdp/guc2022.crl"
        })
    };

    /// <summary>Все адреса СОС — используются действием настройки CRL.</summary>
    public static IReadOnlyList<string> AllUrls => Groups.SelectMany(g => g.Urls).ToList();

    // По умолчанию утилита работает без прокси — системные настройки не используются.
    private static readonly HttpClient DirectHttp = new(new HttpClientHandler { UseProxy = false })
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    public async Task<CheckResult> ExecuteAsync(CancellationToken ct)
    {
        var details = new Dictionary<string, string>();
        var allOk = true;

        HttpClient? proxyHttp = null;
        if (Proxy != null && Proxy.IsConfigured)
        {
            var webProxy = new WebProxy(Proxy.Host, Proxy.Port);
            if (!string.IsNullOrEmpty(Proxy.User))
                webProxy.Credentials = new NetworkCredential(Proxy.User, Proxy.Password);
            proxyHttp = new HttpClient(new HttpClientHandler { Proxy = webProxy, UseProxy = true })
            {
                Timeout = TimeSpan.FromSeconds(6)
            };
            details["Прокси"] = Proxy.Host + ":" + Proxy.Port;
        }
        var http = proxyHttp ?? DirectHttp;

        foreach (var (groupName, urls) in Groups)
        {
            var anyOk = false;
            var results = new List<string>();

            foreach (var url in urls)
            {
                var ok = await HttpOkAsync(http, url, ct).ConfigureAwait(false);
                var label = url.Length > 50 ? "..." + url[^40..] : url;
                results.Add(label + "=" + (ok ? "OK" : "FAIL"));
                if (ok) anyOk = true;
            }

            details[groupName] = string.Join("; ", results);
            if (!anyOk) allOk = false;
        }

        proxyHttp?.Dispose();

        return new CheckResult(
            allOk ? CheckStatus.Success : CheckStatus.Fail,
            allOk ? "Доступен минимум один СОС из каждой группы"
                  : "Не доступен ни один СОС из одной из групп",
            TimeSpan.Zero, details);
    }

    private static async Task<bool> HttpOkAsync(HttpClient http, string url, CancellationToken ct)
    {
        try
        {
            using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
