# service-monitoring Specification

## Purpose
Определяет поведение UI мониторинга при получении и отображении лог-файлов поддерживаемых сервисов.

## Requirements

### Requirement: Report log download failures in monitoring

При скачивании логов сервисов, поддерживаемых мониторингом, UI MUST сохранять файл при успешном ответе, а при HTTP- или сетевой ошибке MUST сообщать пользователю через существующий общий механизм событийных сообщений UI (`ToastService.error`). UI MUST NOT добавлять отдельный механизм уведомлений или изменять API и авторизацию backend-сервисов.

#### Scenario: Log file download succeeds

- **WHEN** пользователь запрашивает лог существующего файла и сервер возвращает успешный ответ
- **THEN** UI сохраняет полученный файл и не отображает ошибку загрузки

#### Scenario: Server rejects log download

- **WHEN** сервер возвращает неуспешный HTTP-статус, например `404`, потому что лог-файл отсутствует
- **THEN** UI показывает toast-уведомление об ошибке через общий механизм событийных сообщений, используя пригодный для отображения текст ответа сервера, если он доступен, либо понятное общее сообщение

#### Scenario: Network error prevents log download

- **WHEN** запрос загрузки завершается сетевой ошибкой или не получает HTTP-ответ
- **THEN** UI показывает toast-уведомление об ошибке через общий механизм событийных сообщений с понятным сообщением о невозможности скачать лог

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

### Requirement: Display the all-in-one container version in monitoring

На странице мониторинга UI MUST показывать сервисы, статусы и доступные действия с логами. Таблица MUST NOT содержать столбец с версиями отдельных компонентов. Заголовок страницы MUST показывать SemVer образа запущенного единого контейнера, когда контейнер предоставляет эти метаданные.

#### Scenario: The running container provides its version

- **WHEN** администратор открывает мониторинг, а `/pelican-container-version.json` возвращает SemVer образа
- **THEN** заголовок показывает `Мониторинг системы · v<SemVer>`, а таблица содержит столбцы «Сервис», «Статус» и «Логи»

#### Scenario: Version metadata is unavailable

- **WHEN** отдельный UI, старый контейнер или образ без заданной версии не предоставляет корректные метаданные
- **THEN** заголовок показывает `Мониторинг системы`, а статусы и доступные действия с логами продолжают работать

### Requirement: Expose version metadata from the all-in-one image

Единый контейнер, собранный с указанной версией, MUST отдавать эту версию как JSON-метаданные с текущего origin по пути `/pelican-container-version.json`. Ответ MUST содержать `Cache-Control: no-store`. Значение MUST соответствовать SemVer-тегу при сборке test-образа и образа для выпуска.

#### Scenario: A versioned test image is built

- **WHEN** тестовый Compose собирает образ с SemVer-тегом
- **THEN** JSON-метаданные внутри образа содержат ту же версию

#### Scenario: The release image is built with a version

- **WHEN** образ для выпуска собирают с SemVer-тегом и соответствующей версией в `PELICAN_CONTAINER_VERSION`
- **THEN** JSON-метаданные внутри образа содержат заданную версию
