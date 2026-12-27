# Публикация на HostiMan

Домен: `tlsgostpsb.ru` (и `www.tlsgostpsb.ru`).
Панель управления: https://my.hostiman.ru/cabinet/services/shared/282106
Тариф: Free.
FTP-хост: `[removed-host]`, порт `21`, логин `[removed]`, пассивный режим.
Пароль хранится вне репозитория.
Веб-почта: https://[removed-host]/roundcube/ (ящик `tls@tlsgostpsb.ru`).
phpMyAdmin: https://[removed-host]/phpmyadmin.

## Файлы

1. `web/index.html` → корень сайта `index.html`.
2. `web/feedback.php` → `feedback.php` (форма обратной связи, письма на `tls@tlsgostpsb.ru`).
3. `web/download/GostCheck.Agent.exe` → `download/GostCheck.Agent.exe`.
4. `web/download/GostCheck.Agent.sha256` → `download/GostCheck.Agent.sha256`.
5. `web/download/GostCheck.Agent.cer` → `download/GostCheck.Agent.cer`.
6. `web/download/GostCheck-2.0-beta-portable.exe` → `download/GostCheck-2.0-beta-portable.exe`.
7. `web/download/GostCheck-2.0-beta-setup.msi` → `download/GostCheck-2.0-beta-setup.msi`.
8. `web/assets/` → `assets/` (`favicon.ico`, `logo-tls-gost.png`).
9. `.htaccess` → корень сайта (редирект HTTP → HTTPS; см. ниже).

## Особенности хостинга

- Перед Apache стоит nginx, поэтому условие `%{HTTPS} !=on` в `.htaccess`
  не использовать: Apache видит `HTTPS = null` и получается цикл редиректов.
  Редирект строить по заголовку `X-Forwarded-Proto` (как в `deploy/spaceweb/.htaccess`).
- `GostCheck.Agent.exe` — около 47 МБ: проверить лимит на размер одного файла
  и дисковое пространство Free-тарифа перед загрузкой.
- Доверенный SSL-сертификат Let's Encrypt установлен вручную (см. раздел
  «SSL-сертификат» ниже). Самоподписанный сертификат браузеры отвергают,
  а агент не примет Origin страницы.
- Для формы обратной связи нужен PHP 8.x (`match`, `finfo`, `mb_substr`). Функция
  `mail()` на хостинге отключена (`disable_functions`), поэтому `feedback.php`
  отправляет письмо через SMTPS `mail.tlsgostpsb.ru:465` (логин/пароль ящика
  `tls@tlsgostpsb.ru` заданы в самом скрипте; можно переопределить переменными
  окружения процесса `GOSTCHECK_SMTP_USER` / `GOSTCHECK_SMTP_PASS`).
  На хостинге сертификат SMTP-сервера самоподписанный — в скрипте отключена
  проверка сертификата (`CURLOPT_SSL_VERIFYPEER=false`), иначе отправка не проходит.
- Let's Encrypt через панель на тарифе Free недоступен (панель: «Для Вашей услуги
  недоступна функция Let's Encrypt сертификатов»). Поэтому сертификат выпускается
  вручную через acme.sh (DNS-01, manual mode) на этом ПК:

  ```bash
  cd ~/acme/acme.sh
  bash acme.sh --home ~/acme-home --renew -d tlsgostpsb.ru -d www.tlsgostpsb.ru \
    --yes-I-know-dns-manual-mode-enough-go-ahead-please
  ```

  Команда выдаёт TXT-записи `_acme-challenge` — их добавить в ISPmanager
  («Управление DNS»), дождаться распространения, повторить команду.
  Файлы: `~/acme-home/tlsgostpsb.ru_ecc/` (`tlsgostpsb.ru.cer` — сертификат,
  `tlsgostpsb.ru.key` — ключ, `fullchain.cer` — вся цепочка).
  В панели: «SSL-сертификаты» → «Добавить сертификат» → «Существующий»:
  сертификат домена в первое поле, ключ во второе, в «Цепочка SSL-сертификатов» —
  ВСЕ сертификаты из `fullchain.cer` целиком (домен + Y-E1 + Root YE + Root X1;
  если оставить только Y-E1, Яндекс.Браузер показывает «Не защищено» — цепочка
  не достраивается). Затем привязать сертификат к сайту.
  Срок действия — 90 дней (до 26.03.2027); продлевать той же командой до 26.02.2027
  и загружать новый сертификат в панель («Продлить» у `tlsgostpsb.ru_custom_1`).
- Настроить SPF/DKIM/DMARC для `tlsgostpsb.ru`. SPF уже есть:
  `v=spf1 ip4:81.90.180.170 ip4:81.90.182.129 a mx ~all`.

## Проверка

- `https://tlsgostpsb.ru/` и `https://www.tlsgostpsb.ru/` — `200`, доверенный
  сертификат Let's Encrypt (проверка: `curl -sI https://tlsgostpsb.ru`);
- `http://tlsgostpsb.ru/` — `301` на HTTPS;
- SHA-256 скачанного exe совпадает с `GostCheck.Agent.sha256`;
- обе ссылки вкладки «Настройка» отдают файлы 2.0 Beta с ожидаемыми размерами;
- страница определяет локальный агент и выполняет 14 проверок (Origin
  `https://tlsgostpsb.ru` разрешён в `AgentOptions.DefaultOrigins`);
- форма обратной связи отправляет письмо на `tls@tlsgostpsb.ru`.
