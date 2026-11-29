# GostCheck для Astra Linux 1.7

Ветка разработки: `feature/astra-linux-adaptation`.  
Консольный PoC для **Astra Linux 1.7 (x86_64)**: self-contained, без GUI и MSI.

## Документы

Пакет документов по ветке находится в [`Documents`](Documents/):
описание утилиты, инструкция пользователя, руководство по сборке и протокол испытаний.

## Состав

```
Astra Linux 1.7\
├── README.md                         # этот документ
├── Documents\                        # пакет документов по ветке
├── src\
│   ├── GostCheck.Astra.Diagnostics\  # кросс-платформенное ядро и 14 проверок
│   └── GostCheck.Astra.Console\      # консоль (AssemblyName=gostcheck)
├── tools\
│   └── DebPackager\                  # сборщик .deb
└── publish\astra\                    # итоговые артефакты (git-игнорируются)
```

## Проверки

Все 14 проверок ТЗ реализованы с Linux-аналогами:

- версии пакетов — `dpkg-query` (`yandex-browser-stable`, `cryptopro-csp`, `rutoken-plugin`);
- настройки ГОСТ и расширения — `~/.config/yandex-browser` (`Local State`, `Preferences`, `manifest.json`);
- ключ Рутокен — `lsusb` и `/sys/bus/usb/devices` (`VID_0A89`);
- корневые сертификаты — `X509Store(Root)` через OpenSSL-хранилище .NET;
- СОС/CRL, порты 443/9443 и TLS-ГОСТ — `HttpClient`, `TcpClient`, `SslStream`;
- прокси включается программно через `ProxySettings`, по умолчанию не используется.

## Сборка

Команды выполняются из корня репозитория:

```powershell
dotnet publish "Astra Linux 1.7\src\GostCheck.Astra.Console\GostCheck.Astra.Console.csproj" -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o "Astra Linux 1.7\publish\astra"

dotnet run --project "Astra Linux 1.7\tools\DebPackager\DebPackager.csproj" -c Release --no-build -- "Astra Linux 1.7\publish\astra" "Astra Linux 1.7\publish\astra\gostcheck_1.0.0_amd64.deb" 1.0.0
```

Артефакты:

| Файл | Назначение |
|---|---|
| `publish\astra\gostcheck` | self-contained single-file для linux-x64 |
| `publish\astra\gostcheck_1.0.0_amd64.deb` | пакет для dpkg (usr/bin/gostcheck) |

## Установка и запуск

```bash
sudo dpkg -i gostcheck_1.0.0_amd64.deb
gostcheck
```

Отчёт сохраняется в `/tmp/GostCheck_Report_yyyyMMdd_HHmmss.txt`.

## Статус

PoC собран, `.deb` сформирован и проверен по структуре (ar + control.tar.gz + data.tar.gz,
`usr/bin/gostcheck` с режимом 0755). На реальном АРМ Astra Linux 1.7 требуется стендовая
проверка: наличие КриптоПро CSP Linux, ГОСТ-провайдера OpenSSL и ключа Рутокен ЭЦП 3.0.
Windows-версии из ветки `feature/single-file-publish` остаются предфинальными и переданы
заказчику без изменений.
