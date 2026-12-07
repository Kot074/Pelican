## ADDED Requirements

### Requirement: Monitor all Pelican application components

Страница мониторинга MUST показывать карточки Users, Proxy, EventEditor, Consumers, Conferences и UI. Мониторинг MUST проверять Conferences запросом GET к `/conferencesApi/info` при открытии страницы и при обновлении статусов.

#### Scenario: Conferences responds to the availability check

- **WHEN** администратор открывает мониторинг или обновляет статусы и получает успешный JSON-ответ Conferences
- **THEN** карточка Conferences показывает статус «Онлайн»

#### Scenario: Conferences availability check fails

- **WHEN** проверка Conferences завершается HTTP-ошибкой, сетевой ошибкой или тайм-аутом
- **THEN** карточка Conferences остаётся в списке и показывает статус «Оффлайн»

### Requirement: Expose diagnostic routes for every Pelican backend

Users, Proxy, EventEditor, Consumers и Conferences MUST предоставлять GET `/api/info` и GET `/api/info/logs/{date}` через соответствующие префиксы шлюза. Conferences MUST вести ежедневный журнал в собственном каталоге и проверять активную сессию администратора перед выдачей файла.

#### Scenario: An administrator downloads a Conferences log

- **WHEN** администратор выбирает дату на онлайн-карточке Conferences и скачивает журнал
- **THEN** UI запрашивает `/conferencesApi/info/logs/{date}` с Bearer JWT и сохраняет файл при успешном ответе

#### Scenario: Conferences rejects an unauthorized log request

- **WHEN** запрос журнала поступает без действительной сессии администратора
- **THEN** Conferences возвращает ошибку авторизации

#### Scenario: The Conferences log is missing

- **WHEN** администратор запрашивает корректную дату, для которой файл отсутствует
- **THEN** Conferences возвращает HTTP 404

## MODIFIED Requirements

### Requirement: Download logs for supported online services

UI мониторинга MUST показывать выбор даты и действие скачивания логов онлайн-сервисов Users, Proxy, EventEditor, Consumers и Conferences. Для скачивания UI MUST использовать nginx-префикс выбранного сервиса и endpoint `/info/logs/{date}`, передавая Bearer JWT текущей сессии, если он имеется. UI MUST сохранять файл ответа.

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
