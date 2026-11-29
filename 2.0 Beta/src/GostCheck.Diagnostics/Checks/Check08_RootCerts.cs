using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks
{
    public sealed class Check08_RootCerts : ICheck
    {
        public int Number => 8;
        public string DisplayName => "Корневые сертификаты (Минцифры / ПСБ)";
        public bool IsNetwork => false;

        // Резервный встроенный эталон из ТЗ: ищем по характерным фрагментам субъекта
        public static readonly string[] ExpectedFragments =
        {
            "Минцифры",
            "Минкомсвязь",
            "Корневой Сертификат УЦ Банка",
            "Банк ПСБ",
            "ПСБ"
        };

        public Task<CheckResult> ExecuteAsync(CancellationToken ct)
        {
            var found = new List<string>();
            var expired = new List<string>();
            string? error = null;

            foreach (var location in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
            {
                if (ct.IsCancellationRequested) break;

                try
                {
                    using var store = new X509Store(StoreName.Root, location);
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);

                    var certs = store.Certificates;
                    foreach (var cert in certs)
                    {
                        using (cert)
                        {
                            string subject = cert.Subject ?? string.Empty;

                            foreach (var fragment in ExpectedFragments)
                            {
                                if (subject.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    if (cert.NotAfter < DateTime.Now)
                                    {
                                        if (!expired.Contains(subject)) expired.Add(subject);
                                    }
                                    else
                                    {
                                        if (!found.Contains(subject)) found.Add(subject);
                                    }
                                    break;
                                }
                            }
                        }
                    }

                    // Dispose вызывается автоматически через using
                }
                catch (Exception ex)
                {
                    // Хранилище LocalMachine может требовать прав — не считаем это провалом
                    error = ex.Message;
                }

                // Продолжаем поиск: в другом хранилище может быть действующий корень.
                if (found.Count > 0) break;
            }

            var details = new Dictionary<string, string>();
            if (found.Count > 0) details["Найдено"] = string.Join("; ", found);
            if (expired.Count > 0) details["Истёкшие"] = string.Join("; ", expired);
            if (error != null) details["Примечание"] = error;

            CheckStatus status;
            string message;

            if (found.Count > 0)
            {
                status = CheckStatus.Success;
                message = "Найдено доверенных корневых сертификатов: " + found.Count.ToString();
                if (expired.Count > 0)
                {
                    message += " (из них истёкших: " + expired.Count.ToString() + ")";
                }
            }
            else if (expired.Count > 0)
            {
                status = CheckStatus.Fail;
                message = "Корневые сертификаты найдены, но истекли: " + expired.Count.ToString();
            }
            else
            {
                status = CheckStatus.Fail;
                message = "Корневые сертификаты Минцифры / ПСБ в доверенном хранилище не найдены";
            }

            return Task.FromResult(new CheckResult(status, message, TimeSpan.Zero, details));
        }
    }
}
