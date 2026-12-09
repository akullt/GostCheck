using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;

namespace GostCheck.Diagnostics.Checks
{
    public sealed class Check08_RootCerts : ICheck
    {
        public int Number => 8;
        public string DisplayName => "Корневые сертификаты (Минцифры / УЦ ДБО)";
        public bool IsNetwork => false;

        /// <summary>Корни Минцифры (ранее Минкомсвязь).</summary>
        public static readonly string[] MincifryFragments =
        {
            "Минцифры",
            "Минкомсвязь",
        };

        /// <summary>
        /// Корень УЦ ДБО. Точные фрагменты названия нужны для сверки
        /// с эталонным сертификатом; широкие совпадения не допускаются.
        /// </summary>
        public static readonly string[] BankRootFragments =
        {
            "Корневой Сертификат УЦ Банка",
            "Банк ПСБ",
        };

        /// <summary>Объединение для фильтра загружаемых сертификатов.</summary>
        public static readonly string[] ExpectedFragments =
            MincifryFragments.Concat(BankRootFragments).ToArray();

        public Task<CheckResult> ExecuteAsync(CancellationToken ct)
        {
            var mincifry = new List<string>();
            var bankRoots = new List<string>();
            var expired = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string? error = null;

            foreach (var location in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
            {
                if (ct.IsCancellationRequested) break;

                try
                {
                    using var store = new X509Store(StoreName.Root, location);
                    store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);

                    foreach (var cert in store.Certificates)
                    {
                        using (cert)
                        {
                            string subject = cert.Subject ?? string.Empty;
                            string thumbprint = cert.Thumbprint ?? string.Empty;
                            if (string.IsNullOrEmpty(thumbprint) || !seen.Add(thumbprint))
                                continue;

                            bool isMincifry = Matches(subject, MincifryFragments);
                            bool isBankRoot = Matches(subject, BankRootFragments);
                            if (!isMincifry && !isBankRoot) continue;

                            // В корневом хранилище иногда оказываются листовые
                            // сертификаты. Доверенным корнем считаем только
                            // самоподписанный сертификат с BasicConstraints CA=TRUE.
                            if (!IsTrustAnchor(cert)) continue;

                            if (cert.NotAfter < DateTime.Now)
                            {
                                if (!expired.Contains(subject)) expired.Add(subject);
                                continue;
                            }

                            if (isMincifry && !mincifry.Contains(subject)) mincifry.Add(subject);
                            if (isBankRoot && !bankRoots.Contains(subject)) bankRoots.Add(subject);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Хранилище LocalMachine может требовать прав — не считаем это провалом.
                    error = ex.Message;
                }
            }

            var details = new Dictionary<string, string>();
            if (mincifry.Count > 0) details["Найдено (Минцифры)"] = string.Join("; ", mincifry);
            if (bankRoots.Count > 0) details["Найдено (УЦ ДБО)"] = string.Join("; ", bankRoots);
            if (expired.Count > 0) details["Истёкшие"] = string.Join("; ", expired);
            if (error != null) details["Примечание"] = error;

            CheckStatus status;
            string message;

            if (mincifry.Count > 0 && bankRoots.Count > 0)
            {
                status = CheckStatus.Success;
                message = "Найдены корневые сертификаты Минцифры и УЦ ДБО";
            }
            else if (mincifry.Count > 0)
            {
                status = CheckStatus.Fail;
                message = "Найден корневой сертификат Минцифры, но не найден корневой сертификат УЦ ДБО";
            }
            else if (bankRoots.Count > 0)
            {
                status = CheckStatus.Fail;
                message = "Найден корневой сертификат УЦ ДБО, но не найден корневой сертификат Минцифры";
            }
            else if (expired.Count > 0)
            {
                status = CheckStatus.Fail;
                message = "Корневые сертификаты найдены, но истекли: " + expired.Count.ToString();
            }
            else
            {
                status = CheckStatus.Fail;
                message = "Корневые сертификаты Минцифры / УЦ ДБО в доверенном хранилище не найдены";
            }

            return Task.FromResult(new CheckResult(status, message, TimeSpan.Zero, details));
        }

        public static bool Matches(string subject, IEnumerable<string> fragments)
        {
            foreach (string fragment in fragments)
            {
                if (subject.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsTrustAnchor(X509Certificate2 cert)
        {
            // Доверенный корень должен быть самоподписанным И иметь
            // BasicConstraints CA=TRUE. Самоподписанного листового
            // сертификата в Root недостаточно.
            if (!string.Equals(cert.Subject, cert.Issuer, StringComparison.OrdinalIgnoreCase))
                return false;

            foreach (var extension in cert.Extensions)
            {
                if (extension is X509BasicConstraintsExtension constraints)
                    return constraints.CertificateAuthority;
            }
            return false;
        }
    }
}
