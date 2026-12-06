# Публикация на SpaceWeb

Корень сайта: `public_html`.
FTP-хост: `[removed-host]`, порт `21`, явный TLS, пассивный режим, UTF-8.
Пароль хранится вне репозитория.

## Файлы

1. `web/index.html` → `public_html/index.html`.
2. `web/feedback.php` → `public_html/feedback.php` (форма обратной связи, письма на `tls@october-art.ru`).
3. `web/download/GostCheck.Agent.exe` → `public_html/download/GostCheck.Agent.exe`.
4. `web/download/GostCheck.Agent.sha256` → `public_html/download/GostCheck.Agent.sha256`.
5. `web/download/GostCheck-2.0-beta-portable.exe` → `public_html/download/GostCheck-2.0-beta-portable.exe` (портативная версия 2.0 Beta).
6. `web/download/GostCheck-2.0-beta-setup.msi` → `public_html/download/GostCheck-2.0-beta-setup.msi` (MSI 2.0 Beta).
7. `deploy/spaceweb/.htaccess` → `public_html/.htaccess`.

## Проверка

- `https://october-art.ru/` и `https://www.october-art.ru/` — `200`;
- `http://october-art.ru/` — `301` на HTTPS;
- SHA-256 скачанного exe совпадает с `GostCheck.Agent.sha256`;
- обе ссылки вкладки «Настройка» отдают файлы 2.0 Beta с ожидаемыми размерами;
- страница определяет локальный агент и выполняет 14 проверок.

Не использовать в `.htaccess` условие `%{HTTPS} !=on`: Apache за nginx
видит `HTTPS = null` даже для HTTPS-запроса, получается цикл редиректов.
