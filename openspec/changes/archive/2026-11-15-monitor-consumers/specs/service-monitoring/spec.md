## ADDED Requirements

### Requirement: Monitor Consumers availability

Мониторинг MUST показывать карточку `Consumers` и определять её статус запросом к `/consumersApi/info` при открытии мониторинга и при обновлении статусов.

#### Scenario: Refresh Consumers availability

- **WHEN** администратор открывает мониторинг или обновляет статусы
- **THEN** успешный ответ Consumers отображается как доступный сервис, а ошибка запроса отображается как недоступный сервис

## MODIFIED Requirements

### Requirement: Download logs for supported online services

UI мониторинга MUST показывать выбор даты и действие скачивания логов для онлайн-сервисов `Users`, `Pelican.Proxy`, `Pelican.EventEditor` и `Pelican.Consumers`. Для скачивания UI MUST использовать соответствующий существующий nginx-префикс и endpoint `/info/logs/{date}`, передавая Bearer JWT текущей сессии, если он имеется. UI MUST сохранять файл ответа и MUST NOT изменять API, авторизацию или конфигурацию backend-сервисов.

#### Scenario: Download Users log

- **WHEN** `Users` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI запрашивает `/usersApi/info/logs/{date}` и сохраняет полученный файл без изменения Users API

#### Scenario: Download Proxy log

- **WHEN** `Pelican.Proxy` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI запрашивает `/mysqlApi/info/logs/{date}` с Bearer JWT текущей сессии и сохраняет полученный файл

#### Scenario: Download EventEditor log

- **WHEN** `Pelican.EventEditor` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI продолжает запрашивать `/eventEditorApi/info/logs/{date}` с Bearer JWT и сохраняет полученный файл

#### Scenario: Download Consumers log

- **WHEN** `Pelican.Consumers` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI запрашивает `/consumersApi/info/logs/{date}` с Bearer JWT текущей сессии и сохраняет полученный файл

#### Scenario: Unsupported or offline service

- **WHEN** сервис отсутствует в allowlist поддержки логов или не находится онлайн
- **THEN** UI не показывает действие скачивания для этого сервиса
