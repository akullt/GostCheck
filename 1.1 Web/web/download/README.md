# Загрузка локального агента

В этом каталоге публикуется переносимый агент:

- `GostCheck.Agent.exe` — один самораспаковывающийся файл, без установки;
- `GostCheck.Agent.sha256` — контрольная сумма SHA-256.

Бинарные файлы не хранятся в Git. Сборка и публикация:

```powershell
.\scripts\publish-web-agent.ps1
```

Скрипт собирает `src\GostCheck.Agent`, копирует `index.html` и агент в локальный
сайт Open Server Panel `C:\OSPanel\home\october-art.local` и формирует SHA-256.
