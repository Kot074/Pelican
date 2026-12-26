# Pelican.Proxy API

**Base URL:** `http://localhost:7401`
**Authentication:** JWT Bearer Token, except `GET /api/info`.

`Pelican.Proxy` combines the Joomla/MySQL API and the FTP file/directory API previously provided by separate services. Existing API routes and DTOs are retained in this combined service.

## Request logs

`GET /api/info/logs/{date}` downloads the daily request log for a date in `yyyy-MM-dd` format. Proxy writes `log-yyyyMMdd.txt` under `AppSettings:LogFilePath`. The all-in-one container uses `/var/log/pelican/proxy`. Request entries include `[TraceId=<id>]`, which can be used to find entries for the same request in the calling service's log.

## MySQL API

All existing MySQL routes are retained, including `/api/sections`, `/api/categories`, `/api/events`, `/api/banners` and `/api/content`, with their existing HTTP methods, DTOs and Bearer authentication.

## FTP API

All existing FTP routes are retained, including `/api/files`, `/api/files/exists`, `/api/files/download`, `/api/directories`, `/api/directories/exists` and `/api/directories/children`, with existing query parameters, DTOs and Bearer authentication. FTP service settings are configured in `FtpService`. For `POST /api/files`, pass `overwrite=false` to return `409` when the destination already exists. The default permits replacement.

## Настройка Email

Откройте «Администрирование» → «Настройка Email», укажите SMTP-сервер, адрес отправителя и пароль. Необязательное имя отправителя отображается в письмах. Pelican подключается по STARTTLS на порту 587 и использует адрес отправителя как логин. После сохранения укажите адрес получателя пробного письма. При успешной отправке Pelican сообщает, что SMTP-сервер принял письмо.

Эндпоинты требуют JWT пользователя с актуальной ролью `Admin`. Через nginx базовый путь — `/mysqlApi/pelican-data/email-settings`.

| Метод | Путь в Pelican.Proxy | Поведение |
| --- | --- | --- |
| GET | `/api/pelican-data/email-settings` | Возвращает `host`, `sender`, `senderDisplayName` и `hasPassword`. |
| PUT | `/api/pelican-data/email-settings` | Принимает `host`, `sender` и необязательные `senderDisplayName` и `password`. Пустое имя или `null` очищает имя отправителя. Пароль можно опустить при сохранении прежнего подключения. Возвращает сохранённые параметры в формате GET. |
| POST | `/api/pelican-data/email-settings/test` | Принимает JSON с полем `recipient`. Отправляет пробное письмо с сохранёнными настройками. Возвращает `204` после приёма письма SMTP-сервером или `422` с причиной ошибки. |

Пустое поле «Пароль» сохраняет прежний пароль для того же сервера и адреса отправителя, если сохранённые параметры соответствуют порту 587, STARTTLS и логину отправителя. Введите пароль заново при смене сервера или адреса и после замены `ServiceAuthentication:Key` в окружении.

## Info

`GET /api/info` is the only anonymous endpoint and reports the combined service identity for health monitoring. `GET /api/info/logs/{date}` returns the combined service's log file as `text/plain`, and `GET /api/info/logs-list/{date}` returns parsed log entries as JSON; both require a valid Bearer JWT.

## Deployment

The combined service listens on port `7401`. Existing public nginx prefixes `/mysqlApi/` and `/ftpApi/` are preserved and both route to this service. Internal consumers use the `ProxyService:BaseUrl` configuration key.

Для пробного письма и подтверждения приёма доклада передавайте заголовок `Idempotency-Key` с UUID попытки. Для подтверждения приёма можно дополнительно передать тот же UUID в поле `attemptId`; сервер использует это поле при отсутствии заголовка. При потере ответа повторите запрос с тем же ключом и телом. Сервер вернёт сохранённый результат либо HTTP 409, если отправка выполняется или её результат неизвестен. Поле `deliveryUnconfirmed` в ответе HTTP 409 означает, что подтверждения отправки пока нет. Новый ключ начинает новую попытку.
