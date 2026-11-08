# Service Monitoring

## ADDED Requirements

### Requirement: Download logs for supported online services

UI мониторинга MUST показывать выбор даты и действие скачивания логов для онлайн-сервисов `Users`, `Pelican.Proxy` и `Pelican.EventEditor`. Для скачивания UI MUST использовать соответствующий существующий nginx-префикс и endpoint `/info/logs/{date}`, передавая Bearer JWT текущей сессии, если он имеется. UI MUST сохранять файл ответа и MUST NOT изменять API, авторизацию или конфигурацию backend-сервисов.

#### Scenario: Download Users log

- **WHEN** `Users` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI запрашивает `/usersApi/info/logs/{date}` и сохраняет полученный файл без изменения Users API

#### Scenario: Download Proxy log

- **WHEN** `Pelican.Proxy` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI запрашивает `/mysqlApi/info/logs/{date}` с Bearer JWT текущей сессии и сохраняет полученный файл

#### Scenario: Download EventEditor log

- **WHEN** `Pelican.EventEditor` доступен онлайн и администратор выбирает дату и скачивание
- **THEN** UI продолжает запрашивать `/eventEditorApi/info/logs/{date}` с Bearer JWT и сохраняет полученный файл

#### Scenario: Unsupported or offline service

- **WHEN** сервис отсутствует в allowlist поддержки логов или не находится онлайн
- **THEN** UI не показывает действие скачивания для этого сервиса