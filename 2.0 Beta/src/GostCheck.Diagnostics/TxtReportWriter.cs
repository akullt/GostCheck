using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GostCheck.Diagnostics
{
    public sealed class TxtReportWriter
    {
        private static readonly string[] FooterLinks =
        {
            "1) Вход в ДБО PSB Corporate: https://corporate.psbank.ru/login/sign-in",
            "2) Правила PSB Corporate: https://corporate.psbank.ru/login/documentation?categoryId=3&subcategoryId=3",
            "3) Инструкции по настройке: https://corporate.psbank.ru/login/documentation?categoryId=2&subcategoryId=27",
            "4) Рутокен (проверка и адаптер): https://ra.rutoken.ru/devices"
        };

                public static string BuildReport(IReadOnlyList<ICheck> checks, IReadOnlyList<CheckResult> results)
        {
            var sb = new StringBuilder();

            sb.AppendLine("========================================");
            sb.AppendLine(" Тест и настройка шифрованного канала TLS ГОСТ (версия 2.0 beta)");
            sb.AppendLine(" Отчёт самодиагностики АРМ (PSB Corporate)");
            sb.AppendLine("========================================");
            sb.AppendLine("Дата проверки: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"));
            sb.AppendLine("Компьютер: " + Environment.MachineName);
            sb.AppendLine("Пользователь: " + Environment.UserName);
            sb.AppendLine();

            for (int i = 0; i < checks.Count; i++)
            {
                var check = checks[i];
                CheckResult? result = i < results.Count ? results[i] : null;

                sb.AppendLine(string.Format("{0:D2}. {1} - {2}",
                    check.Number, check.DisplayName, StatusText(result)));

                if (result != null && !string.IsNullOrEmpty(result.Message))
                {
                    sb.AppendLine("    Сообщение: " + result.Message);
                }

                // Диагностические детали выводятся только в отчёт (в UI — лишь статус).
                if (result != null && result.Details.Count > 0)
                {
                    foreach (var kv in result.Details)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Value)) continue;
                        // Секреты не должны попадать в отчёт даже если проверка
                        // ошибочно положила их в Details.
                        if (IsSensitiveKey(kv.Key)) continue;
                        sb.AppendLine("    " + kv.Key + ": " + kv.Value);
                    }
                }
                sb.AppendLine();
            }

            sb.AppendLine("----------------------------------------");
            sb.AppendLine("ИТОГ");

            int success = 0, fail = 0, skipped = 0;
            foreach (var r in results)
            {
                switch (r.Status)
                {
                    case CheckStatus.Success: success++; break;
                    case CheckStatus.Fail: fail++; break;
                    default: skipped++; break;
                }
            }
            sb.AppendLine("Пройдено: " + success + ", не пройдено: " + fail + ", пропущено: " + skipped);

            if (fail == 0 && skipped == 0)
            {
                sb.AppendLine("ВЕРДИКТ: АРМ ГОТОВА К РАБОТЕ");
            }
            else
            {
                sb.AppendLine("ВЕРДИКТ: АРМ НЕ ГОТОВА К РАБОТЕ. Что сделать:");
                for (int i = 0; i < checks.Count; i++)
                {
                    var r = i < results.Count ? results[i] : null;
                    if (r == null || r.Status != CheckStatus.Fail) continue;
                    sb.AppendLine("- " + checks[i].DisplayName + ": " + r.Message);
                }
            }
            sb.AppendLine("----------------------------------------");

            sb.AppendLine("Рекомендуем ознакомиться с документацией и правилами:");
            foreach (var link in FooterLinks)
            {
                sb.AppendLine(link);
            }
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("Разработчик: Кулачинский Алексей Витальевич");
            sb.AppendLine("Заказчик: ПАО \"Банк ПСБ\"");
            sb.AppendLine("Лицензия: Freeware (бесплатное использование, изменения только по согласованию с разработчиком)");

            return sb.ToString();
        }


        // Совместимость со старыми вызовами
        public static string Write(IReadOnlyList<ICheck> checks, IReadOnlyList<CheckResult> results)
        {
            return BuildReport(checks, results);
        }

        public static string Write(IReadOnlyList<CheckResult> results, IReadOnlyList<ICheck> checks)
        {
            return BuildReport(checks, results);
        }

        public static string SaveToTemp(string content)
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string path = Path.Combine(dir, "GostCheck_Report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllText(path, content, Encoding.UTF8);
            return path;
        }

        private static bool IsSensitiveKey(string key)
        {
            foreach (var marker in new[]
            {
                "password", "pass", "пароль", "secret", "token", "credential",
                "user", "login", "логин",
            })
            {
                if (key.Contains(marker, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string StatusText(CheckResult? r)
        {
            if (r == null)
            {
                return "СЕРЫЙ (не проверялся)";
            }
            switch (r.Status)
            {
                case CheckStatus.Success: return "ЗЕЛЁНЫЙ (успех)";
                case CheckStatus.Fail: return "КРАСНЫЙ (неуспех)";
                case CheckStatus.Running: return "ЖЁЛТЫЙ (выполняется)";
                case CheckStatus.Skipped: return "СЕРЫЙ (пропущено)";
                default: return "НЕИЗВЕСТНО";
            }
        }
    }
}
