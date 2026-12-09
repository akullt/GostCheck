# Загрузка программ

## GostCheck 2.0 Beta — тест и настройка TLS ГОСТ

Для вкладки «Настройка» здесь публикуются две версии отдельной программы:

- `GostCheck-2.0-beta-portable.exe` — портативная self-contained версия,
  без установки и без .NET;
- `GostCheck-2.0-beta-setup.msi` — MSI для установки в профиль пользователя,
  требует .NET 8 Desktop Runtime.

Исходные артефакты: `2.0 Beta\publish\relis\GUI_Portable_WinX64\GostCheck.App.exe`
и `2.0 Beta\publish\relis\Installer_MSI\GostCheck.Setup.msi`. Обе версии —
2.0.0-beta, без Authenticode-подписи, поэтому SmartScreen может показать
предупреждение о неизвестном издателе.

## Локальный агент GostCheck 1.1

В этом каталоге публикуется переносимый агент:

- `GostCheck.Agent.exe` — один самораспаковывающийся файл, без установки;
- `GostCheck.Agent.sha256` — контрольная сумма SHA-256;
- `GostCheck.Agent.cer` — публичный самоподписанный сертификат подписи.

Архив `GostCheck.Agent.zip` больше не публикуется: он дублировал `.exe` на
десятки мегабайт ради одного сертификата. `.cer` и `.sha256` доступны отдельно.

Агент подписывается самоподписанным сертификатом `CN=GostCheck Agent`. Подпись
подтверждает целостность файла, но не заменяет доверенную подпись издателя:
Windows может показать предупреждение SmartScreen. Проверить подпись можно в
свойствах файла → «Цифровые подписи». Перед запуском обязательно сверьте
SHA-256 с файлом `GostCheck.Agent.sha256`:

```powershell
Get-FileHash .\GostCheck.Agent.exe -Algorithm SHA256
# или
certutil -hashfile GostCheck.Agent.exe SHA256
```

Установка самоподписанного сертификата в «Доверенные корневые центры» не
рекомендуется: это приучает доверять любому файлу, подписанному этим ключом.
Для промышленной поставки нужен OV/EV-сертификат подписи кода на организацию;
до его получения распространяйте агент вместе с контрольной суммой и
предупреждением о SmartScreen.

Бинарные файлы не хранятся в Git. Сборка, подпись и публикация:

```powershell
.\scripts\publish-web-agent.ps1
```

Скрипт собирает `src\GostCheck.Agent`, подписывает exe, копирует `index.html`,
логотип и агент в локальный сайт Open Server Panel
`C:\OSPanel\home\october-art.local` и формирует SHA-256.

Отдельная повторная подпись уже собранного файла:

```powershell
.\scripts\Sign-Agent.ps1 -Exe web\download\GostCheck.Agent.exe
```
