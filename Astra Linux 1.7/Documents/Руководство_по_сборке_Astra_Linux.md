# Руководство по сборке GostCheck для Astra Linux 1.7

## 1. Структура

```
Astra Linux 1.7\
├── src\GostCheck.Astra.Diagnostics\   # net8.0, ядро и 14 проверок
├── src\GostCheck.Astra.Console\       # net8.0, консоль (AssemblyName=gostcheck)
├── tools\DebPackager\                 # генератор .deb без внешних утилит
└── publish\astra\                     # результаты публикации (git-игнорируются)
```

Проекты зарегистрированы в корневом `GostCheck.sln` (пути с префиксом `Astra Linux 1.7\`).
Целевая платформа: Astra Linux 1.7, `linux-x64`, `amd64` для пакета.

## 2. Требования к окружению сборки

- .NET SDK 8.0 (проверено на 8.0.428).
- Windows, Linux или macOS — сборка кросс-платформенная.
- Для `.deb` не нужны `dpkg-deb`, `ar`, `tar` — пакет собирается кодом на `System.Formats.Tar`
  и `GZipStream`.

## 3. Команды

Из корня репозитория:

```powershell
# 1. Сборка и тесты решения
dotnet build GostCheck.sln -c Release
dotnet test GostCheck.sln -c Release

# 2. Self-contained single-file для Linux
dotnet publish "Astra Linux 1.7\src\GostCheck.Astra.Console\GostCheck.Astra.Console.csproj" `
  -c Release -r linux-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o "Astra Linux 1.7\publish\astra"

# 3. Сборка .deb
dotnet build "Astra Linux 1.7\tools\DebPackager\DebPackager.csproj" -c Release
dotnet run --project "Astra Linux 1.7\tools\DebPackager\DebPackager.csproj" -c Release --no-build -- `
  "Astra Linux 1.7\publish\astra" `
  "Astra Linux 1.7\publish\astra\gostcheck_1.0.0_amd64.deb" 1.0.0
```

## 4. Что внутри .deb

Пакет — обычный `ar`-архив с тремя членами:

| Член | Содержимое |
|---|---|
| `debian-binary` | `2.0` |
| `control.tar.gz` | `control` с полями `Package`, `Version`, `Architecture: amd64`, `Maintainer`, `Description` |
| `data.tar.gz` | `usr/bin/gostcheck` (режим 0755), `usr/share/doc/gostcheck/README.txt` |

Проверить структуру можно так:

```bash
ar t gostcheck_1.0.0_amd64.deb
dpkg-deb -I gostcheck_1.0.0_amd64.deb
dpkg-deb -c gostcheck_1.0.0_amd64.deb
```

## 5. Контрольные точки

- Исходники ветки: `feature/astra-linux-adaptation`, коммит `50e872d` и последующие.
- Итоговые файлы: `Astra Linux 1.7\publish\astra\gostcheck` и
  `Astra Linux 1.7\publish\astra\gostcheck_1.0.0_amd64.deb`.
- Пакет documents: `Astra Linux 1.7\Documents\`.

## 6. Известные особенности

- `PublishSingleFile` для Linux оставляет рядом `.pdb`; при необходимости добавьте
  `<DebugType>embedded</DebugType>` в `GostCheck.Astra.Console.csproj`.
- При смене версии передавайте новый аргумент `DebPackager` — он попадёт в `Version:` control-файла.
- Консоль не имеет флагов командной строки; параметры прокси задаются в коде через
  `ProxySettings`.
