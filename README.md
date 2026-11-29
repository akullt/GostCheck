# GostCheck — Тест шифрованного канала TLS ГОСТ

Утилита экспресс-самодиагностики АРМ клиента ДБО «PSB Corporate» по ТЗ v1.3 (ПАО «Банк ПСБ»).
Реализованы две версии: **WinForms GUI** (`GostCheck.App`) и **консоль** (`GostCheck.Core`).
Общая логика 14 проверок вынесена в библиотеку `GostCheck.Diagnostics`.

> **Статус (29.11.2026):** предфинальные сборки коммита `0879dfd` переданы ПАО «Банк ПСБ»
> на тестирование и согласование. Готовые файлы — в `publish\relis\`, состав и хэши —
> в `Documents/Протокол_испытаний.md`, раздел 7.

## Состав решения

| Проект | Назначение |
|---|---|
| `src/GostCheck.Diagnostics` | `ICheck`, `CheckResult`, `CheckRunner`, 14 проверок, отчёт, прокси, очистка секретов |
| `src/GostCheck.App` | WinForms GUI: согласие, 3 вкладки, 14 диодов, печать отчёта |
| `src/GostCheck.Core` | Консольный прогон 14 проверок с выводом в stdout и отчётом |
| `tests/GostCheck.Tests` | xUnit-тесты ( smoke, `CheckRunner`, HTTP CONNECT, Basic-auth ) |
| `spikes/GostSpike` | Спайк TLS-ГОСТ (`0xFF85`) |
| `installer/GostCheck.Installer` | WiX MSI (framework-dependent, per-user) |
| `Documents/Протокол_испытаний.md` | Протокол испытаний консольной версии |

## Требования

- Windows 10/11, x86/x64.
- Self-contained `.exe` — .NET **не требуется**.
- Framework-dependent `.exe` и MSI — требуется **.NET 8 Desktop Runtime**.
- Для TLS-ГОСТ на эталонном АРМ — КриптоПро CSP 5.0.13000/13003.

## Сборка и тестирование

```powershell
dotnet restore GostCheck.sln
dotnet build GostCheck.sln -c Release
dotnet test GostCheck.sln -c Release
dotnet run --project src\GostCheck.App\GostCheck.App.csproj
dotnet run --project src\GostCheck.Core\GostCheck.Core.csproj
dotnet run --project spikes\GostSpike\GostSpike.csproj
```

GUI при запуске показывает модальное окно согласия: отказ → выход, согласие → главное окно.
Главное окно центрируется на активном мониторе, занимает ≈25% его рабочей области,
DPI-aware (PerMonitorV2), без прокруток, с постоянным футером из 4 ссылок.

## Публикация

Профили находятся в `Properties\PublishProfiles` проектов `GostCheck.App` и `GostCheck.Core`:

```powershell
# Self-contained single-file (UNIT .exe, без внешних DLL и папки runtimes)
dotnet publish src\GostCheck.App\GostCheck.App.csproj -p:PublishProfile=WinX64-SelfContained
dotnet publish src\GostCheck.App\GostCheck.App.csproj -p:PublishProfile=WinX86-SelfContained
dotnet publish src\GostCheck.Core\GostCheck.Core.csproj -p:PublishProfile=WinX64-SelfContained
dotnet publish src\GostCheck.Core\GostCheck.Core.csproj -p:PublishProfile=WinX86-SelfContained

# Framework-dependent single-file (нужен .NET 8 Desktop Runtime)
dotnet publish src\GostCheck.App\GostCheck.App.csproj -p:PublishProfile=WinX64-FrameworkDependent
dotnet publish src\GostCheck.Core\GostCheck.Core.csproj -p:PublishProfile=WinX64-FrameworkDependent
```

Артефакты попадают в `publish\`. Перед релизной публикацией удаляйте `bin`/`obj`
(иначе `SourceRevisionId` в `.exe` может остаться от предыдущего коммита — см. DEF-7 в протоколе).

## Установка MSI

```powershell
dotnet build installer\GostCheck.Installer\GostCheck.Installer.wixproj -c Release
msiexec /i installer\GostCheck.Installer\bin\Release\ru-ru\GostCheck.Setup.msi /qn
msiexec /x installer\GostCheck.Installer\bin\Release\ru-ru\GostCheck.Setup.msi /qn
```

MSI устанавливается **для текущего пользователя** в `%LOCALAPPDATA%\Programs\GostCheck`,
создаёт ярлыки в меню «Пуск» и на Рабочем столе с логотипом ПСБ и проверяет наличие .NET 8 (Host 8.x).
Мастер установки локализован на русский язык; вместо стандартного `Lorem ipsum` показывает
лицензионное соглашение Freeware (вариант А из ТЗ) с разработчиком и заказчиком.
Проверка установки/удаления выполнена на Windows 11 (exit 0, файлы и ярлыки удаляются).

## Подпись Authenticode

В репозитории есть скрипт `scripts\Sign-Release.ps1` (SHA-256 + timestamp).
Сертификат Code Signing на машине разработки отсутствует — подпись выполняется при наличии сертификата:

```powershell
.\scripts\Sign-Release.ps1 -Thumbprint "XXXX..." -TimestampUrl "http://timestamp.digicert.com"
```

## Проверки (14)

| № | Проверка | Класс |
|---|---|---|
| 1 | Яндекс Браузер (версия) | `Check01_YandexBrowser` |
| 2 | ГОСТ в Яндекс Браузере | `Check02_GostBrowser` |
| 3 | КриптоПро CSP (наличие, без ViPNet) | `Check03_CryptoPro` |
| 4 | КриптоПро CSP (версия 5.0.13000/13003) | `Check04_CryptoProVersion` |
| 5 | Рутокен Плагин | `Check05_RutokenPlugin` |
| 6.1 | Адаптер Рутокен: наличие | `Check06_RutokenExtension` |
| 6.2 | Адаптер Рутокен: статус | `Check13_RutokenExtensionStatus` |
| 6.3 | Адаптер Рутокен: версия ≥1.1.0.0 | `Check14_RutokenExtensionVersion` |
| 7 | Ключ Рутокен ЭЦП 3.0 (USB) | `Check07_RutokenToken` |
| 8 | Корневые сертификаты | `Check08_RootCerts` |
| 9 | СОС / CRL | `Check09_Crl` |
| 10 | Порт 443 | `Check10_Port443` |
| 11 | Порт 9443 | `Check11_Port9443` |
| 12 | TLS-ГОСТ на порту 9443 | `Check12_TlsGost` |

Вкладка «Тестирование» отображает диоды в порядке прототипа:
`1,2,3,4,5,6.1,6.2,6.3,7,8,9,10,11,12`.
Жёлтое мигание включено только во время выполнения проверки.

## Прокси и безопасность

- По умолчанию утилита работает **без прокси** (системные прокси не используются).
- Вкладка «Настройки прокси»: чекбокс, адрес, порт, логин, пароль. При включении
  сетевые проверки 9/10/11/12 идут через HTTP CONNECT; данные живут только в памяти.
- При закрытии `CryptographicOperations.ZeroMemory` обнуляет копии секретов и Basic-auth.
- Отчёт `.txt` создаётся только по кнопке «Печать»: `PSB_TLS_GOST_Report_ДДММГГГГ_ЧЧММСС.txt`,
  диалог сохранения начинается в «Документах» (fallback — `%TEMP%`), файл открывается в `notepad.exe`.

## Документы и известные ограничения

- Для заказчика: `Documents/Описание_утилиты_GostCheck_для_заказчика.md` и инструкции
  `Documents/Инструкция_GUI_portable.md`, `Documents/Инструкция_GUI_MSI.md`, `Documents/Инструкция_Console.md`.
- Источник требований: `Documents/TZ_TLS_GOST_PSB_v1.3.txt`, прототип — `Documents/tls_gost_test_prototype_v1.3_14items.html`.
- Результаты испытаний: `Documents/Протокол_испытаний.md` (13/14 на эталонном АРМ, единственный Fail — отсутствующий ключ Рутокен).
- Чек 12: вариант B — целевой `0xFF85` или альтернативный ГОСТ (зелёный с пометкой), не-ГОСТ — красный.
- Чеки 5 и 8 упрощены (нет Native Messaging Host и сверки отпечатков сертификатов).
- Чек 9 при полной недоступности сети может превышать 7 с (последовательные запросы к 5 URL).
- Подпись и проверка на «чистой» Windows 10/11 без .NET выполняются при наличии сертификата/стенда.

---

## Astra Linux (ветка `feature/astra-linux-adaptation`)

Консольный PoC для Astra Linux 1.7 (x86_64): self-contained, без GUI и MSI.
Все 14 проверок реализованы с Linux-аналогами: `dpkg-query`, файлы браузера в
`~/.config/yandex-browser`, `/sys/bus/usb/devices`, хранилище сертификатов OpenSSL,
`HttpClient`/`TcpClient`/`SslStream`. По умолчанию прокси не используется.

```powershell
dotnet publish src\GostCheck.Astra.Console\GostCheck.Astra.Console.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish\astra
dotnet run --project tools\DebPackager\DebPackager.csproj -c Release -- publish\astra publish\astra\gostcheck_1.0.0_amd64.deb 1.0.0
```

Установка и запуск на Astra Linux:

```bash
sudo dpkg -i gostcheck_1.0.0_amd64.deb
gostcheck
```

Отчёт сохраняется в `/tmp/GostCheck_Report_yyyyMMdd_HHmmss.txt`.
Статус: PoC собран, `.deb` сформирован; на реальном АРМ Astra требуется стендовая
проверка (КриптоПро CSP Linux, ГОСТ-провайдер OpenSSL, ключ Рутокен).
