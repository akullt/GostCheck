# Утилита GostCheck 2.0 beta

Документ описывает назначение, архитектуру и точное
соответствие каждой кнопки выполняемому коду.

Дата: 30.11.2026. Ветка: `feature/v2.0-beta`. Контрольная точка: `fa1341b` (код),
`6d144fb` (протокол). Версия сборки: `2.0.0-beta`.

PDF-версия: `Презентация_утилиты_GostCheck_2.0_beta.pdf` — 6 страниц A4 со скриншотами
внешнего вида и примера работы.


---

## 1. Назначение

GostCheck 2.0 beta — автономная портативная утилита для Windows 10/11 (x86/x64),
предназначенная для:

1. экспресс-диагностики рабочего места клиента ДБО «PSB Corporate» — 14 проверок;
2. автоматического устранения выявленных несоответствий — 8 действий настройки;
3. формирования текстового отчёта с журналом выполненных действий.

Целевой узел: `corporate.psbank.ru`, порты 443 и 9443; целевой протокол — TLS ГОСТ.
Утилита не передаёт результаты диагностики в сторонние серверы.

---

## 1.1. Внешний вид и пример работы

Снимки сделаны на контрольном АРМ в ветке `feature/v2.0-beta` (сборка 2.0.0-beta).

### Стартовое окно согласия

![Стартовое окно согласия на диагностику](Screenshots/01_consent.png)

Пользователь выбирает «Разрешить и продолжить»; отказ завершает работу без проверок.

### Вкладка «Тестирование» после успешного прогона

![Вкладка «Тестирование»: 14 зелёных диодов, успешно 14 из 14](Screenshots/02_testing_results.png)

Диоды 01–14 показывают статус каждой проверки; внизу — результат прогона и кнопки
«Тест», «Печать», «Закрыть».

### Вкладка «Настройка»

![Вкладка «Настройка»: восемь кнопок устранения несоответствий](Screenshots/03_settings_tab.png)

Восемь кнопок сгруппированы по разделам; внизу — «Отмена», «Открыть отчёт», «Закрыть».

### Вкладка «Настройки прокси»

![Вкладка «Настройки прокси»](Screenshots/04_proxy_tab.png)

Параметры прокси используются всеми сетевыми проверками и действиями загрузки.

### Вкладка «О программе»

![Вкладка «О программе»: назначение, контакты, лицензия](Screenshots/05_about_tab.png)

---

## 2. Состав и архитектура

| Проект | Роль |
|---|---|
| `src/GostCheck.Diagnostics` | 14 проверок, `CheckCatalog`, `CheckRunner`, отчёт `TxtReportWriter`, прокси `ProxyConnector`, очистка секретов |
| `src/GostCheck.Setup.Actions` | 8 действий настройки, каталог `SetupActionCatalog`, повышение прав `Elevation`, загрузка и проверка подписей |
| `src/GostCheck.App` | WinForms GUI: `Program`, `MainForm`, вкладки `TestingTab`, `SettingsTab`, `ProxyTab`, `AboutTab` |
| `src/GostCheck.Core` | Консольный прогон тех же 14 проверок |
| `tests/GostCheck.Tests` | 32 xUnit-теста |
| `installer/GostCheck.Installer` | WiX MSI (per-user, .NET 8 Desktop Runtime) |

Точки входа:

- GUI: `Program.Main()` → `ConsentForm` → `MainForm` (4 вкладки);
- консоль: `GostCheck.Core/Program.cs` → `CheckCatalog.CreateAll()` → `CheckRunner.RunAllAsync()`.

Каталоги — единый источник истины: `CheckCatalog.CreateAll()` создаёт все 14 проверок
и внедряет `ProxySettings` в каждую реализацию `IProxyAware`;
`SetupActionCatalog.Definitions` описывает 8 кнопок, `SetupActionCatalog.Create()`
возвращает конкретный `ISetupAction` по `Id`.

---

## 3. Вкладка «Тестирование»

### Кнопка «Тест»

Вызов: `TestingTab.RunAsync()` → `CheckRunner.RunAllAsync()`.

`CheckRunner` выполняет локальные проверки последовательно, сетевые — параллельно,
публикует прогресс через `IProgress<(int, CheckResult)>` и мигание диода через
`onCheckStarted`. Результат пишется по позиции проверки в упорядоченном списке
(устойчиво к непоследовательным номерам).

| № | Проверка | Код (файл / класс) | Что делает |
|---|---|---|---|
| 01 | Яндекс Браузер | `Checks/Check01_YandexBrowser.cs`, `Check01_YandexBrowser.Detect()` | Ищет браузер в реестре `Uninstall` (HKLM/HKCU, 32/64) и по пути `browser.exe`, читает `DisplayVersion`/`FileVersion` |
| 02 | ГОСТ в Яндекс Браузере | `Checks/Check02_GostBrowser.cs`, `ExecuteAsync()` | Читает `%LOCALAPPDATA%\Yandex\YandexBrowser\User Data\Local State`, поле `ssl.tlsgost.enabled` |
| 03 | КриптоПро CSP (наличие) | `Checks/Check03_CryptoPro.cs`, `GetCspVersion()` | Ищет «КриптоПро CSP» в реестре `Uninstall`, проверяет конфликт с ViPNet |
| 04 | КриптоПро CSP (версия) | `Checks/Check04_CryptoProVersion.cs` + `CryptoProVersion.IsSupported()` | Версия ≥ 5.0.13000 через единую функцию сравнения |
| 05 | Рутокен Плагин | `Checks/Check05_RutokenPlugin.cs`, `FindInstalled()` | Ищет в `Uninstall` имя «Рутокен Плагин», исключая «Адаптер» |
| 06 | Адаптер Рутокен: наличие | `Checks/Check06_RutokenExtension.cs` + `RutokenExtensionLocator.FindAll()` | Ищет `manifest.json` расширения в профилях браузера по признаку «Рутокен» |
| 07 | Ключ Рутокен ЭЦП 3.0 | `Checks/Check07_RutokenToken.cs`, `ExecuteAsync()` | WMI `Win32_PnPEntity`: `VID_0A89` или имя `Rutoken` |
| 08 | Корневые сертификаты | `Checks/Check08_RootCerts.cs` | Проверяет субъект корневых CA в HKLM/HKCU по ожидаемым фрагментам и сроку действия |
| 09 | СОС / CRL | `Checks/Check09_Crl.cs`, `AllUrls` | HTTP HEAD/GET двух групп CRL (ЦБ РФ и РТ/Ростелеком), хотя бы один доступен в каждой группе |
| 10 | Порт 443 | `Checks/Check10_Port443.cs` → `EndpointCheckBase.ExecuteAsync()` | TCP-подключение к `corporate.psbank.ru:443`, при прокси — HTTP CONNECT |
| 11 | Порт 9443 | `Checks/Check11_Port9443.cs` → `EndpointCheckBase` | TCP-подключение к `corporate.psbank.ru:9443` |
| 12 | TLS-ГОСТ (порт 9443) | `Checks/Check12_TlsGost.cs` | `SslStream` + `ProxyConnector`, фиксирует cipher suite; Fail при несовпадении имени узла или ошибке цепочки сертификата |
| 13 | Адаптер Рутокен: статус | `Checks/Check13_RutokenExtensionStatus.cs` + `RutokenExtensionLocator.GetState()` | Читает `state` и `disable_reasons` из `Secure Preferences`/`Preferences` |
| 14 | Адаптер Рутокен: версия | `Checks/Check14_RutokenExtensionVersion.cs` | Берёт максимальную версию из `manifest.json`, требуется ≥ 1.1.0.0 |

Общий помощник сетевых проверок — `ProxyConnector.OpenAsync(Host, Port, Proxy, timeout, ct)`:
прямой TCP или HTTP CONNECT с Basic-авторизацией; учётные данные прокси кодируются
через `SecretCleaner.EncodeCredentials()` и обнуляются после использования.

### Кнопка «Печать»

`TestingTab.PrintRequested` → `MainForm.PrintReport()` →
`TxtReportWriter.BuildReport(Checks, Results)` + `SettingsTab.JournalText` →
`SaveFileDialog` → `File.WriteAllText` → `OpenInNotepad(path)`.
Отказ от сохранения отменяет печать (файл не создаётся).

### Кнопка «Закрыть»

`TestingTab.CloseRequested` → `MainForm.Close()`.

---

## 4. Вкладка «Настройка»

Все кнопки создаются из `SetupActionCatalog.Definitions`; обработчик нажатия в
`SettingsTab` получает действие через `SetupActionCatalog.Create(definition, journal,
proxy, credential)` и вызывает `ISetupAction.ExecuteAsync(progress, ct)`.
Базовый `SetupActionBase.ExecuteAsync()` пишет шаги в прогресс, ловит исключения/отмену
и добавляет результат в `ActionJournal` (без секретов).

| № | Кнопка (Id) | Выполняемый код | Действие | Связанная проверка |
|---|---|---|---|---|
| 1 | Установить Яндекс браузер (`install-browser`) | `InstallYandexBrowserAction.ExecuteCoreAsync()`, `InstallCoreAsync()` | Загрузка с `https://browser.yandex.ru/download/`, проверка Authenticode, тихая установка `/S`; при заданных учётных данных — `Elevation.RunAsync` | 01 |
| 2 | Настроить Яндекс браузер (`configure-browser`) | `ConfigureYandexBrowserAction.ExecuteCoreAsync()`, `ToggleRutokenExtensionAsync()` | ГОСТ пишется в `Local State` (`BrowserConfigHelper.EnableGost`); расширение включается через UI Automation на `browser://extensions` (ScrollIntoView + щелчок по переключателю), затем состояние проверяется на диске | 02, 06 |
| 3 | КриптоПро (`cryptopro`) | `InstallCryptoProAction.ExecuteCoreAsync()`, `DownloadAsync()`, `RunInstallerAsync()`, `BuildArguments()` | Скачивание подписанной сборки 5.0.13000 с зеркала (SHA256 `924F9E…`), проверка отпечатка издателя CRYPTO-PRO LLC, тихий запуск `-gm2 -silent -norestart -noyandex -lang rus -cadesargs … -args "/qn /norestart KCLEVEL=1 /L*v …"`, повторная проверка подписи в elevated-контексте; резерв — сборка 5.0.13840 с SHA256 `B2873B…` | 03, 04 |
| 4 | Установить драйверы Рутокен (`rutoken-drivers`) | `InstallRutokenDriversAction.ExecuteCoreAsync()`, `DownloadAsync()`, `RunInstallerAsync()` | `https://download.rutoken.ru/Rutoken/Drivers/Current/rtDrivers.exe`, проверка подписи Aktiv-Soft, установка `/quiet /norestart`, прокси через stdin | 07 |
| 5 | Рутокен Плагин (`rutoken-plugin`) | `VendorSetupActions.InstallRutokenPluginAction`, `RunInstallerCoreAsync()` | Публичный API ДБО `DboFileApi` (`/categorizedFiles`, `/<id>/fileContent`), выбор MSI, проверка подписи Aktiv-Soft, `msiexec /i … /qn /norestart` через `ArgumentList` | 05 |
| 6 | Расширение Адаптер Рутокен (`rutoken-extension`) | `InstallRutokenExtensionAction.ExecuteCoreAsync()`, `ClickInstallAsync()` | Открытие Chrome Web Store в Яндекс Браузере с `--force-renderer-accessibility`, UI Automation нажатия «Установить» и подтверждения, ожидание появления расширения 1.1.0.0 | 06, 13, 14 |
| 7 | Корневые сертификаты (`root-certs`) | `VendorSetupActions.InstallRootCertificatesAction`, `IsSelfSignedCa()` | Скачивание `.cer/.crt/.p7b` через API ДБО, импорт только самоподписанных CA с ожидаемым субъектом в `X509Store(Root, CurrentUser)`, откат при ошибке | 08 |
| 8 | СОС/CRL (`crl`) | `VendorSetupActions.InstallCrlAction`, `RunCertutilAsync()` | Скачивание всех URL из `Check09_Crl.AllUrls`, проверка признака CRL, импорт через `certutil -addstore -user CA` с `ArgumentList` | 09 |

Поддержка кнопок:

- «Отмена» — прерывает выполняемое действие через `CancellationTokenSource`;
- «Открыть отчёт» — `SettingsTab.PrintReportRequested` → `MainForm.PrintReport()`;
- «Закрыть» — `SettingsTab.CloseRequested` → `MainForm.Close()`.

### Повышение прав

`Elevation.RunAsync(AdminCredential, …)` — `LogonUser` + `WindowsIdentity.RunImpersonatedAsync`
без UAC, если в «Настройке» введены учётные данные администратора. Иначе действия с
`Verb = "runas"` показывают UAC; отказ отображается понятным сообщением.

### Безопасность загрузок

- `SecureTemp.CreateActionDirectory()` — уникальный каталог с ограниченным ACL;
- `DownloadHelper.VerifyAuthenticodeAsync()` — проверка статуса подписи и отпечатка издателя;
- повторная проверка подписи непосредственно перед запуском elevated-установщика;
- `DownloadHelper.CreateHttpClient(Proxy)` и curl `--config -` — прокси и секреты;
- пароль прокси не попадает в командную строку, журнал или отчёт.

---

## 5. Вкладка «Настройки прокси»

`ProxyTab` заполняет `ProxySettings` (включён, адрес, порт, логин, пароль) — только в
памяти процесса. `CheckCatalog.CreateAll(proxy)` внедряет один экземпляр во все сетевые
проверки (`IProxyAware`), `SetupActionCatalog.Create(..., proxy, ...)` — во все действия
загрузки. `ProxySettings.Clear()` и `SecretCleaner` обнуляют копии секретов.

---

## 6. Вкладка «О программе»

`AboutTab` показывает назначение, разработчика, заказчика, контакты поддержки
(8 800 222 00 05 и +7 (495) 777 40 59), лицензию Freeware и уведомление о
конфиденциальности со значком замочка.

---

## 7. Отчёт и журнал

`TxtReportWriter.BuildReport()` содержит результаты 14 проверок, вердикт, рекомендации
по красным проверкам, служебную информацию и «ЖУРНАЛ НАСТРОЙКИ» из `ActionJournal`.
`IsSensitiveKey()` отфильтровывает конфиденциальные поля `Details`. Файл `.txt`
создаётся только по явному действию пользователя «Печать».

---

## 8. Результаты финального тестирования (30.11.2026)

| Вид теста | Результат |
|---|---|
| `dotnet build -c Release` | 0 ошибок, 0 предупреждений кода |
| `dotnet test -c Release` | 32/32 |
| Консольный прогон 14 проверок | 14 Success, 0 Fail |
| GUI: вкладки, consent, вывод результата, кнопки «Отмена/Открыть отчёт/Закрыть» | Корректно, исключений нет |
| Harness вывода результата (длинный/короткий текст, повторы) | `RESULT_HARNESS_OK` |
| Установка расширения через UI Automation | Чеки 6/13/14 Success |
| Тихая установка КриптоПро/драйверов | Загрузка, подпись и запуск подтверждены; UAC — по решению ОС |
| Сканирование дистрибутивов на удалённый телефон | 0 совпадений |

Подробные протоколы: `Протокол_функционального_тестирования_2.0_beta.md` (разделы 1–32),
`Отчёт_о_ревью_и_тестировании_2.0_beta.md`.

---

## 9. Поставляемые артефакты

| Файл | Назначение |
|---|---|
| `publish/relis/Console_WinX64/GostCheck.Core.exe` | Консоль, self-contained x64 |
| `publish/relis/Console_WinX86/GostCheck.Core.exe` | Консоль, self-contained x86 |
| `publish/relis/GUI_Portable_WinX64/GostCheck.App.exe` | GUI, self-contained x64 |
| `publish/relis/GUI_FrameworkDependent_WinX64/GostCheck.App.exe` | GUI, требует .NET 8 Desktop Runtime |
| `publish/relis/Installer_MSI/GostCheck.Setup.msi` | Установщик MSI (per-user) |

Актуальные размеры и SHA256 — в разделе 32 протокола функционального тестирования.
Для каждого варианта подготовлена отдельная инструкция:
`Инструкция_Console_WinX64.md`, `Инструкция_Console_WinX86.md`,
`Инструкция_GUI_Portable_WinX64.md`, `Инструкция_GUI_FrameworkDependent_WinX64.md`,
`Инструкция_Installer_MSI.md`.
