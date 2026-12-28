# План переноса сайта GostCheck с october-art.ru (SpaceWeb) на tlsgostpsb.ru (HostiMan)

Дата фиксации плана: 25.12.2026. Статус: **этапы 1–4 выполнены**, остаются действия
в панели HostiMan (см. раздел «Требует действий в панели»).

## Зафиксированные решения

1. **Новая почта:** `tls@tlsgostpsb.ru` (вместо `tls@october-art.ru`).
2. **Старый домен `october-art.ru`:** удалить все данные сайта и поставить временную
   заглушку «Идут технические работы по открытию Ювелирной мастерской». Данные о
   мастерской — из соседнего проекта October-ART, персональные данные не раскрывать.
3. **Все ссылки** заменены на новый домен `https://tlsgostpsb.ru/`.

## Исходные данные нового хостинга (из письма HostiMan)

- Панель: my.hostiman.ru (доступ — вне репозитория)
- Тариф: Free, период оплаты: бесплатно
- Домен: `tlsgostpsb.ru`, DNS: `ns1.hostiman.ru` … `ns4.hostiman.ru`
- FTP: хост, порт и логин — вне репозитория, пассивный режим
- Корень сайта: `/www/tlsgostpsb.ru`
- Веб-почта: Roundcube на хостинге (ящик `tls@tlsgostpsb.ru`)
- phpMyAdmin: на хостинге (доступ — в панели)

## Этап 1. Подготовка нового хостинга — выполнено частично

- [x] Корень сайта определён: `/www/tlsgostpsb.ru`.
- [x] PHP: 8.5.14, `finfo` и `mb_substr` доступны.
- [x] **SSL: доверенный сертификат Let's Encrypt** (ECDSA, выпущен 26.12.2026
      вручную через acme.sh DNS-01, срок до 26.03.2027). Панельный Let's Encrypt
      на тарифе Free недоступен; сертификат загружен в панель («Существующий»,
      имя `tlsgostpsb.ru_custom_1`) и привязан к сайту. procedure продления —
      в `deploy/hostiman/README.md`.
- [x] **`mail()` отключена** на хостинге (`disable_functions` содержит `mail`),
      `sendmail` недоступен. Решено: `feedback.php` переведён на SMTPS
      `mail.tlsgostpsb.ru:465` через curl (см. этап 4).
- [x] Почтовый ящик `tls@tlsgostpsb.ru` создан; SPF настроен
      (`v=spf1 ip4:81.90.180.170 ip4:81.90.182.129 a mx ~all`).
- [x] Лимит Free-тарифа: файлы 45 МБ и 69 МБ загружены без ошибок.

## Этап 2. Подготовка кода и конфигов — выполнено

- [x] `src/GostCheck.Agent/AgentOptions.cs` — Origin `https://tlsgostpsb.ru` и
      `https://www.tlsgostpsb.ru` (вместо `october-art.ru`).
- [x] `web/feedback.php` — `FEEDBACK_TO = tls@tlsgostpsb.ru`, новые Origin.
- [x] `src/GostCheck.App/Forms/AboutTab.cs`, `MainForm.cs` — контакты и ссылка на новый домен.
- [x] Тесты `AgentOptionsTests`, `AgentApiTests`, `WebPageTests` обновлены.
- [x] `scripts/publish-web-agent.ps1` — `SiteRoot = C:\OSPanel\home\tlsgostpsb.local`.
- [x] `deploy/hostiman/README.md` создан; `deploy/spaceweb/README.md` переписан под заглушку.
- [x] `README.md`, `web/download/README.md`, документы `Documents/` обновлены.
- [x] Агент пересобран и подписан: SHA-256
      `51b755e6f32c7486def3cf70c0772491eeab6e91fce6867be8d2e7f13a51ec11`.
- [x] `dotnet test GostCheck.sln -c Release` — 50/50 тестов прошли.

## Этап 3. Загрузка файлов на HostiMan — выполнено

Загружено в `/www/tlsgostpsb.ru`:

- [x] `index.html`, `feedback.php`, `.htaccess`
- [x] `assets/favicon.ico`, `assets/logo-tls-gost.png`
- [x] `download/GostCheck.Agent.exe`, `.sha256`, `.cer`
- [x] `download/GostCheck-2.0-beta-portable.exe`, `GostCheck-2.0-beta-setup.msi`

## Этап 4. Проверка после публикации — выполнено

- [x] `https://tlsgostpsb.ru/` — `200`, заголовок «Тест шифрованного канала TLS ГОСТ — GostCheck 1.1».
- [x] `http://tlsgostpsb.ru/` — `301` на HTTPS (`.htaccess` работает).
- [x] `download/*` — файлы отдаются, SHA-256 совпадает.
- [x] `assets/*` — `200`.
- [x] `feedback.php` с чужим Origin — `403` («Отправка с этого сайта запрещена»).
- [x] Полноценная отправка формы — работает: `feedback.php` отправляет письмо
      через SMTPS `mail.tlsgostpsb.ru:465` (curl, авторизация ящиком);
      тестовая отправка вернула `{"ok":true}`.
- [x] Проверка 14 проверок через агента — SSL доверенный (Let's Encrypt) с 26.12.2026.

## Этап 5. Старый домен october-art.ru (SpaceWeb) — выполнено

- [x] Удалены `feedback.php`, `assets/`, `download/` (включая exe, msi, cer, sha256, zip).
- [x] Установлена заглушка `index.html` «Идут технические работы» —
      «Октобер-АРТ», без персональных данных (только название, описание
      и услуги).
- [x] Оставлен `.htaccess` с редиректом `http://` → `https://`.
- [ ] Решить судьбу почты `tls@october-art.ru`.
- [ ] Решить судьбу домена: заглушка → `301` на `tlsgostpsb.ru` или отключение SpaceWeb.

## Требует действий в панели HostiMan

1. **SSL: решено.** Let's Encrypt недоступен на тарифе Free, поэтому сертификат
   выпущен вручную (acme.sh, DNS-01: TXT-записи `_acme-challenge` добавлены через
   «Управление DNS») и загружен в панель типом «Существующий» с полной цепочкой
   (домен + Y-E1 + Root YE + Root X1 — без корневого звена Яндекс.Браузер показывает
   «Не защищено»). Проверено: `openssl s_client` — Verify return code: 0 (ok),
   `curl https://tlsgostpsb.ru` — 200 без ошибок. TXT-записи `_acme-challenge`
   можно удалить.
2. **Ящик `tls@tlsgostpsb.ru` создан** (пароль — вне репозитория, задаётся
   переменными окружения на хостинге).
3. **Отправка почты решена:** `mail()` на хостинге отключена, поэтому
   `feedback.php` переведён на SMTPS `mail.tlsgostpsb.ru:465` через curl
   (логин/пароль ящика — переменные окружения `GOSTCHECK_SMTP_USER/PASS`,
   в репозитории не хранятся). Отправка проверена: форма возвращает
   `{"ok":true}`, письмо уходит на `tls@tlsgostpsb.ru`.
4. **SPF** уже настроен: `v=spf1 ip4:81.90.180.170 ip4:81.90.182.129 a mx ~all`.
   Осталось при желании добавить DKIM/DMARC в панели.

## Ключевые риски

- ~~**Самоподписанный SSL**~~ — снят: доверенный Let's Encrypt с 26.12.2026
  (продлить до 26.02.2027, см. `deploy/hostiman/README.md`).
- **Агент пересобран** с новым Origin — старые ссылки на `october-art.ru` больше не разрешены.
- **DNS уже переключён** на HostiMan, старый домен живёт отдельно.
