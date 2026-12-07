# KODA.md — контекст проекта «Тест и настройка шифрованного канала TLS ГОСТ» (2.0 beta)

## Резюме

`C:\Intel\GostCheckFresh` — git-репозиторий (`feature/v2.0-beta`, origin
`https://github.com/akullt/GostCheck.git`) утилиты **GostCheck** для Windows 10/11.
Реализованы GUI (`GostCheck.App`) и консоль (`GostCheck.Core`), общая логика вынесена
в `GostCheck.Diagnostics`. Есть xUnit-тесты, WiX MSI, профили публикации и протокол испытаний.

Заказчик — ПАО «Банк ПСБ», разработчик и правообладатель — Кулачинский Алексей Витальевич,
лицензия — Freeware. Источник истины — ТЗ редакции 1.3 (`Documents/TZ_TLS_GOST_PSB_v1.3.txt`),
визуальный эталон — `Documents/tls_gost_test_prototype_v1.3_14items.html`.
Документы в `Documents/` не изменять без явного запроса.

## Структура

```
GostCheck.sln
├── src/
│   ├── GostCheck.Diagnostics/     # ICheck, CheckResult, CheckRunner, CheckCatalog,
│   │   │                          # Checks/* (14), TxtReportWriter, ProxySettings,
│   │   │                          # ProxyConnector, IProxyAware, SecretCleaner,
│   │   │                          # CryptoProVersion
│   ├── GostCheck.Setup.Actions/   # 8 действий настройки, Elevation, SecureTemp,
│   │   │                          # загрузка и проверка подписей
│   ├── GostCheck.Core/            # консоль: Program.cs + профили публикации
│   └── GostCheck.App/             # WinForms: Program, Forms/*, Controls/*
│       ├── Forms/                 # ChromeForm, ConsentForm, MainForm,
│       │                          # TestingTab, ProxyTab, AboutTab
│       ├── Controls/              # UiButton, CheckLed
│       ├── Theme.cs               # палитра #1A2B6D/#F26522/#F5F7FA, Segoe UI
│       ├── app.manifest           # asInvoker, PerMonitorV2 через csproj
│       └── Properties/PublishProfiles/
├── tests/GostCheck.Tests/         # 7 классов, 32 теста
├── spikes/GostSpike/              # спайк TLS-ГОСТ 0xFF85
├── installer/GostCheck.Installer/ # GostCheck.Installer.wixproj, Product.wxs
├── scripts/Sign-Release.ps1       # Authenticode SHA-256 + timestamp
├── Documents/Протокол_функционального_тестирования_2.0_beta.md
├── README.md, KODA.md, .gitignore
└── publish/                       # игнорируется git; артефакты публикации
```

## Ключевые файлы

| Файл | Что делает |
|---|---|
| `GostCheck.Diagnostics/CheckCatalog.cs` | Единый список 14 чеков; внедряет `ProxySettings` в `IProxyAware` |
| `CheckRunner.cs` | Параллельно сетевые, последовательно локальные; `IProgress` + `onCheckStarted` |
| `ProxyConnector.cs` | Прямой TCP или HTTP CONNECT с Basic-auth и таймаутами |
| `SecretCleaner.cs` | Обнуление копий секретов через `CryptographicOperations.ZeroMemory` |
| `GostCheck.App/Forms/MainForm.cs` | Окно ≈25% рабочей области активного монитора, 4 вкладки, футер, печать отчёта |
| `ChromeForm.cs` | Без рамки; drag, resize через `WM_NCHITTEST`, кнопки свернуть/развернуть, DPI-хук |
| `TestingTab.cs` / `CheckLed.cs` | 14 диодов в 2 столбца; жёлтое мигание только во время теста |
| `ProxyTab.cs` | Чекбокс/адрес/порт/логин/пароль, только в памяти |
| `AboutTab.cs` | Назначение, разработчик, Freeware, связь с разработчиком (почта и активная ссылка на сайт), конфиденциальность |
| `Product.wxs` | MSI: `%LOCALAPPDATA%\Programs\GostCheck`, ярлыки, проверка .NET 8 |

## Сборка, тесты и публикация

```powershell
dotnet build GostCheck.sln -c Release
dotnet test GostCheck.sln -c Release
dotnet run --project src\GostCheck.App\GostCheck.App.csproj
dotnet publish src\GostCheck.App\GostCheck.App.csproj -p:PublishProfile=WinX64-SelfContained
dotnet publish src\GostCheck.App\GostCheck.App.csproj -p:PublishProfile=WinX64-FrameworkDependent
dotnet build installer\GostCheck.Installer\GostCheck.Installer.wixproj -c Release
```

WiX установлен как локальный инструмент версии **5.0.2** ( WiX 7 требует принятия OSMF EULA —
не принимать от имени пользователя). MSI per-user; установка/удаление проверены `msiexec /qn`.

## Статус 14 проверок

См. таблицу в `README.md` и `Documents/Протокол_испытаний.md`. На эталонном АРМ 13/14:
единственный Fail — физически отсутствующий ключ Рутокен 3.0. Чек 12 согласовал `0xC100`
(альтернативный ГОСТ); реализован вариант B.

## Правила разработки

- Источник истины — ТЗ ред. 1.3; при конфликте приоритет у ТЗ, прототип задаёт только визуал.
- Новые проверки — `CheckNN_<Имя>` в `Diagnostics/Checks`, уникальный `Number` 1–14,
  русский `DisplayName`, заполненные `Details`; добавить в `CheckCatalog` и в `SmokeTests`.
- Сетевые проверки помечать `IsNetwork = true`; таймаут 5–7 с; таймаут = красный диод.
- Не менять без согласования: порт 9443 для TLS-ГОСТ, 443/9443, версии КриптоПро,
  узел `corporate.psbank.ru` (`91.223.63.17`), адреса СОС.
- Сообщения и комментарии — на русском; `Nullable` включён, file-scoped namespace в новых файлах.
- Секреты (пароль прокси) — только в памяти, очищаются при закрытии. Пароль
  администратора программа не запрашивает: повышение прав выполняет UAC.
- Запись на диск — только по явному действию пользователя («Печать»).
- Тесты: xUnit; внешние зависимости по возможности подменяются моками.
- Файлы публикации (`publish/`, `bin/`, `obj/`) в git не добавлять.

## Известный технический долг

- Чек 12 не проверяет HTTP-отклик узла; чеки 5 и 8 упрощены по методам.
- Чек 9 при недоступной сети может работать дольше 7 с.
- Подпись Authenticode не выполнена: нет действующего сертификата Code Signing.
- Проверка self-contained на «чистой» Windows без .NET пока не выполнялась: на текущем АРМ
  запуск проверен с `DOTNET_ROOT=C:\nonexistent-dotnet-root`, `DOTNET_MULTILEVEL_LOOKUP=0`.
- Framework-dependent требует .NET 8 Desktop Runtime; на текущем АРМ он есть (8.0.34).
