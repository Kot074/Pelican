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

### Requirement: Display the all-in-one container version in monitoring

Мониторинг MUST показывать каждый сервис на карточке с названием без префикса `Pelican.`, статусом и доступными действиями с логами. Карточки MUST иметь одинаковый размер в каждой раскладке. В обычной раскладке ширина карточки MUST быть 380 CSS-пикселей. В мобильной раскладке карточки MUST заполнять доступную ширину. Заголовок MUST показывать SemVer единого контейнера при наличии метаданных. Карточки MUST NOT показывать версии отдельных компонентов.

#### Scenario: The running container provides its version

- **WHEN** администратор открывает мониторинг, а `/pelican-container-version.json` возвращает SemVer образа
- **THEN** заголовок показывает `Мониторинг системы · v<SemVer>`, а название сервиса, статус и доступные действия с логами отображаются на его карточке

#### Scenario: Version metadata is unavailable

- **WHEN** отдельный UI, старый контейнер или образ без заданной версии не предоставляет корректные метаданные
- **THEN** заголовок показывает `Мониторинг системы`, а статусы и доступные действия с логами продолжают работать

#### Scenario: Cards wrap when space runs out

- **WHEN** в обычной раскладке ширины страницы хватает на несколько карточек, но весь список в одну строку не помещается
- **THEN** карточки заполняют строку и переносятся на следующую, сохраняя одинаковые ширину и высоту

#### Scenario: Open monitoring on a mobile screen

- **WHEN** администратор открывает страницу на телефоне или меняет его ориентацию
- **THEN** карточки занимают всю доступную ширину в портретном режиме, а в ландшафтном заполняют её двумя равными колонками

### Requirement: Expose version metadata from the all-in-one image

Единый контейнер MUST отдавать версию образа как JSON с текущего origin по пути `/pelican-container-version.json` с `Cache-Control: no-store`. Тестовая и релизная сборки MUST брать версию из `pelican-container.version` и использовать её для Docker-тега, аргумента сборки и OCI-метки `org.opencontainers.image.version`. Версия в JSON MUST совпадать со значением метки и тега.

#### Scenario: A versioned test image is built

- **WHEN** тестовый Compose собирает образ из актуальных исходников
- **THEN** SemVer тестового тега, OCI-метка и JSON совпадают с версией из `pelican-container.version`

#### Scenario: The release image is built with a version

- **WHEN** релизная конфигурация собирает единый образ
- **THEN** SemVer релизного тега, OCI-метка и JSON совпадают с версией из `pelican-container.version`

#### Scenario: The version source is missing or invalid

- **WHEN** канонический файл отсутствует или содержит значение, непригодное в качестве SemVer-тега Docker
- **THEN** подготовка тестовой или релизной сборки завершается ошибкой без подстановки запасной версии

### Requirement: Monitor Consumers availability

Мониторинг MUST показывать карточку `Consumers` и определять её статус запросом к `/consumersApi/info` при открытии мониторинга и при обновлении статусов.

#### Scenario: Refresh Consumers availability

- **WHEN** администратор открывает мониторинг или обновляет статусы
- **THEN** успешный ответ Consumers отображается как доступный сервис, а ошибка запроса отображается как недоступный сервис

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

### Requirement: Correlate backend logs across HTTP requests

Users, Proxy, EventEditor, Consumers и Conferences MUST выводить W3C Trace ID как `TraceId=<id>` в записях, созданных в контексте обработки HTTP-запроса. Внутренние HTTP-вызовы MUST передавать контекст трассировки через `traceparent`.

#### Scenario: An independent request enters Pelican

- **WHEN** сервис получает запрос без действительного контекста трассировки
- **THEN** записи обработки содержат новый Trace ID

#### Scenario: A request calls another service

- **WHEN** сервис во время обработки запроса вызывает другой сервис по HTTP
- **THEN** записи обоих сервисов содержат один и тот же Trace ID, включая записи об ошибках и отклонённых запросах
