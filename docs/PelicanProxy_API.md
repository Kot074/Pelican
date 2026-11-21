# Pelican.Proxy API

**Base URL:** `http://localhost:7401`
**Authentication:** JWT Bearer Token, except `GET /api/info`.

`Pelican.Proxy` combines the Joomla/MySQL API and the FTP file/directory API previously provided by separate services. Existing API routes and DTOs are retained in this combined service.

## MySQL API

All existing MySQL routes are retained, including `/api/sections`, `/api/categories`, `/api/events`, `/api/banners` and `/api/content`, with their existing HTTP methods, DTOs and Bearer authentication.

## FTP API

All existing FTP routes are retained, including `/api/files`, `/api/files/exists`, `/api/files/download`, `/api/directories`, `/api/directories/exists` and `/api/directories/children`, with existing query parameters, DTOs and Bearer authentication. FTP service settings are configured in `FtpService`.

## Настройка Email

Откройте «Администрирование» → «Настройка Email», укажите SMTP-сервер, порт, режим шифрования и адрес отправителя. Для SMTP-реле без аутентификации оставьте поля логина и пароля пустыми. После сохранения укажите адрес получателя пробного письма. При успешной отправке Pelican сообщает, что SMTP-сервер принял письмо.

Эндпоинты требуют JWT пользователя с актуальной ролью `Admin`. Через nginx базовый путь — `/mysqlApi/pelican-data/email-settings`.

| Метод | Путь в Pelican.Proxy | Поведение |
| --- | --- | --- |
| GET | `/api/pelican-data/email-settings` | Возвращает `host`, `port`, `implicitTls`, `sender`, `username` и `hasPassword`. |
| PUT | `/api/pelican-data/email-settings` | Сохраняет `host`, `port`, `implicitTls`, `sender`, `username` и необязательный `password`. Возвращает сохранённые параметры в формате GET. |
| POST | `/api/pelican-data/email-settings/test` | Принимает JSON с полем `recipient`. Отправляет пробное письмо с сохранёнными настройками. Возвращает `204` после приёма письма SMTP-сервером или `422` с причиной ошибки. |

`implicitTls: false` требует STARTTLS, `implicitTls: true` включает TLS с начала соединения. Пустой пароль сохраняет прежний, пока SMTP-сервер, порт, режим TLS и логин совпадают. Чтобы отключить аутентификацию, очистите поля логина и пароля. После замены `ServiceAuthentication:Key` в окружении введите и сохраните SMTP-пароль заново.

## Info

`GET /api/info` is the only anonymous endpoint and reports the combined service identity for health monitoring. `GET /api/info/logs/{date}` returns the combined service's log file as `text/plain`, and `GET /api/info/logs-list/{date}` returns parsed log entries as JSON; both require a valid Bearer JWT.

## Deployment

The combined service listens on port `7401`. Existing public nginx prefixes `/mysqlApi/` and `/ftpApi/` are preserved and both route to this service. Internal consumers use the `ProxyService:BaseUrl` configuration key.
