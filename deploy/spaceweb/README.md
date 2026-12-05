# Публикация на SpaceWeb

Корень сайта: `public_html`.
FTP-хост: `[removed-host]`, порт `21`, явный TLS, пассивный режим, UTF-8.
Пароль хранится вне репозитория.

## Файлы

1. `web/index.html` → `public_html/index.html`.
2. `web/download/GostCheck.Agent.exe` → `public_html/download/GostCheck.Agent.exe`.
3. `web/download/GostCheck.Agent.sha256` → `public_html/download/GostCheck.Agent.sha256`.
4. `deploy/spaceweb/.htaccess` → `public_html/.htaccess`.

## Проверка

- `https://october-art.ru/` и `https://www.october-art.ru/` — `200`;
- `http://october-art.ru/` — `301` на HTTPS;
- SHA-256 скачанного exe совпадает с `GostCheck.Agent.sha256`;
- страница определяет локальный агент и выполняет 14 проверок.

Не использовать в `.htaccess` условие `%{HTTPS} !=on`: Apache за nginx
видит `HTTPS = null` даже для HTTPS-запроса, получается цикл редиректов.
