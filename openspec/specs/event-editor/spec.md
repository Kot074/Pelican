# event-editor Specification

## Purpose
Определяет единый backend Pelican.EventEditor для управления мероприятиями, афишами и инструментами редактора.

## Requirements

### Requirement: EventEditor service endpoint

Pelican MUST provide event management, banner/archive/file management, and currently supported Tools operations through one `Pelican.EventEditor` service listening internally on port `7406` and exposed by the UI gateway under `/eventEditorApi/`.

#### Scenario: UI accesses EventEditor

- **WHEN** the UI calls an EventEditor operation through `/eventEditorApi/<route>`
- **THEN** nginx forwards the request to `pelican-event-editor:7406/api/<normalized-route>` and preserves the HTTP method, body, response, and authorization headers

### Requirement: Normalize migrated operation routes

Public operation routes after `/eventEditorApi/` MUST follow the normalized EventEditor route map derived from the current UI/API conventions. Clients MUST NOT depend on retaining legacy module-specific route shapes. The complete old-to-new route mapping MUST be documented before clients are migrated.

#### Scenario: Legacy operation paths are normalized

- **WHEN** an operation is migrated from Tools, Events, or Banners
- **THEN** its public EventEditor path follows the agreed normalized route map, and the UI and service consumers use that path rather than relying on the legacy module route shape

#### Scenario: Legacy prefixes are removed

- **WHEN** a client calls `/toolsApi/`, `/eventsApi/`, or `/bannersApi/` after migration
- **THEN** the gateway does not provide a compatibility alias for the old prefix

### Requirement: Preserve migrated operation contracts

EventEditor MUST preserve the existing operations, request/response DTOs, authorization requirements, and documented side effects of Events, Banners, and Tools unless a contract change is explicitly specified and accepted in this change.

#### Scenario: Events operations are migrated

- **WHEN** an authorized client invokes a migrated Events operation through the unified API
- **THEN** it receives the same documented behavior and response contract as the prior Events API

#### Scenario: Banner and archive operations are migrated

- **WHEN** an authorized client invokes banner, archive, or file operations through the unified API
- **THEN** the operation preserves the existing contract and performs its existing Proxy-backed effects

#### Scenario: Tools operations are migrated

- **WHEN** an authorized client invokes a migrated Tools operation, including RIB/RIS, scientific council, committee, or logs operations
- **THEN** EventEditor preserves the existing validation, authorization, file handling, and response behavior

### Requirement: Expose one service information endpoint

EventEditor MUST expose exactly one anonymous `GET /api/info` endpoint that identifies the unified `Pelican.EventEditor` service and its deployed version.

#### Scenario: Client requests EventEditor information

- **WHEN** an unauthenticated client requests `/eventEditorApi/info`
- **THEN** it receives one successful service-information response identifying `Pelican.EventEditor` and its deployed version

### Requirement: Restrict anonymous access to service information

Only exact `GET /api/info` MUST be anonymous. Every other API endpoint MUST require a valid Bearer JWT. Authorization exemptions MUST NOT be based on a broad `/api/info` path prefix.

#### Scenario: Other Info routes require authentication

- **WHEN** an unauthenticated client requests `/api/info/logs/{date}`
- **THEN** EventEditor rejects the request as unauthorized

#### Scenario: Archive operations require authentication

- **WHEN** an unauthenticated client requests any Archive operation
- **THEN** EventEditor rejects the request as unauthorized

#### Scenario: Legacy component Info endpoints are consolidated

- **WHEN** the merged application is inspected for service-information routes
- **THEN** there is one Info controller/endpoint set for EventEditor and no separate Tools, Events, or Banners Info endpoints

### Requirement: Provide one unified service log

EventEditor MUST expose exactly one `GET /api/info/logs/{date}` endpoint through `/eventEditorApi/info/logs/{date}`. It MUST return the EventEditor log file for the requested date, and that single log MUST include actions and events produced by all migrated Tools, Events, and Banners functionality. Separate legacy service log endpoints and per-service log files MUST NOT remain.

#### Scenario: Client requests the unified service log

- **WHEN** a client requests `/eventEditorApi/info/logs/{date}` for a date with a log file
- **THEN** the single EventEditor Info endpoint returns one downloadable log file containing entries from the unified service for that date

#### Scenario: Actions from migrated modules are logged together

- **WHEN** operations from the migrated Events, Banners, and Tools modules occur in EventEditor
- **THEN** their log entries are written to the same EventEditor log stream/file according to the unified logging configuration

#### Scenario: Separate legacy log endpoints are removed

- **WHEN** the merged application is inspected for log retrieval routes
- **THEN** exactly one Info log endpoint exists and no module-specific legacy Info/log endpoints are exposed

### Requirement: Consumers use the unified service

All active UI and service-to-service consumers of the former Tools, Events, and Banners endpoints MUST use EventEditor through `/eventEditorApi/` or its internal service endpoint. Active runtime and deployment configuration MUST NOT depend on the retired services.

#### Scenario: UI and monitoring call former APIs

- **WHEN** UI features or monitoring need event, banner, archive, file, or Tools data
- **THEN** they call the corresponding EventEditor route and identify the service as EventEditor in monitoring

#### Scenario: Internal consumer calls a migrated API

- **WHEN** a backend service needs an operation formerly hosted by Tools, Events, or Banners
- **THEN** it calls EventEditor and forwards required authentication/context instead of addressing a retired service

### Requirement: Preserve existing data boundaries

EventEditor MUST retain the Events PostgreSQL database and migrations and the existing MySQL/FTP access through Pelican.Proxy. This change MUST NOT migrate, merge, or delete application data or change storage schemas without a separately accepted requirement. The `FileNames` storage cutover is an explicitly accepted scope of this change: EventEditor MUST use the Proxy FileNames API and MUST NOT import PostgreSQL data; the PostgreSQL source remains untouched and the new Proxy table remains empty. Other EventEditor storage changes remain outside this requirement.

#### Scenario: EventEditor starts against existing stores

- **WHEN** EventEditor развернут в тесте с существующими настроенными базами и Proxy
- **THEN** операции прикладного хранения выполняются через `Pelican.Proxy`, а сервис не требует PostgreSQL или прямой строки подключения к MySQL

#### Scenario: FileNames use Proxy without importing PostgreSQL data

- **WHEN** EventEditor serves a FileNames request after this change
- **THEN** it calls the Proxy storage API, does not import the PostgreSQL rows, and leaves the PostgreSQL source untouched; the CSV remains a separate verified archive

### Requirement: Retire the former service artifacts

After all migrated operations and consumers are verified, the active repository and deployment configuration MUST no longer contain the Tools, Events, and Banners service projects, service-specific API documents, image references, or runtime service definitions. Git history remains the record of their previous files; no legacy HTTP aliases remain.

#### Scenario: Retirement follows migration verification

- **WHEN** EventEditor contracts, consumers, builds, and test deployment have passed their acceptance checks
- **THEN** obsolete service artifacts are removed from the current tree and active configurations, with removal represented as ordinary Git changes

### Requirement: Structured EventEditor request diagnostics

EventEditor MUST write structured request diagnostics to its existing unified log stream. Request completion events MUST include the HTTP method, safe route template, resulting status code, elapsed time, and trace or correlation identifier where available. Validation and authorization rejections SHOULD be distinguishable from unexpected failures. This requirement MUST NOT change the existing log endpoint or its authentication policy.

#### Scenario: Successful API request is diagnosed

- **WHEN** an API request completes successfully
- **THEN** the unified log contains a structured completion event with method, route, status code, elapsed time, and trace/correlation identifier where available

#### Scenario: API request fails unexpectedly

- **WHEN** an API action or middleware fails with an unexpected exception or returns a server-error status
- **THEN** the unified log contains an error event with the operation context, resulting status, trace/correlation identifier, and a safe exception category/type where available; exception messages and stack traces MUST NOT be included

#### Scenario: Request is rejected by validation or authorization

- **WHEN** a request is rejected by model validation or authentication/authorization
- **THEN** the log records a distinguishable warning/security-relevant outcome without logging the bearer token, credentials, or arbitrary request body

#### Scenario: Existing log download is used

- **WHEN** an authorized client downloads a daily EventEditor log
- **THEN** the existing endpoint, filename, authentication policy, daily rolling behavior, and retention policy remain unchanged

### Requirement: Diagnose dependency and multi-step operation failures

EventEditor MUST log failed downstream calls and failures in critical or multi-step operations with safe operation context. Exception details MUST be included where applicable, without changing the API response contract or business-effect sequence.

#### Scenario: Downstream dependency fails

- **WHEN** EventEditor receives a failed response from Users, Proxy, or an FTP-backed operation, or a downstream call throws/times out
- **THEN** the log identifies the dependency, operation, safe status/error category, and trace/correlation identifier where available; sensitive headers, arbitrary dependency error bodies, exception messages, and body content are omitted

#### Scenario: Multi-step operation partially completes

- **WHEN** a critical operation has completed one or more steps and a later step fails or a rollback is attempted
- **THEN** the log identifies the operation and failed/completed stage, and records rollback outcome without logging sensitive payloads

### Requirement: Exclude sensitive data from EventEditor logs

EventEditor logs MUST NOT contain credentials, bearer tokens, secret values, arbitrary request or response bodies, or uploaded file contents. Only explicitly safe identifiers and bounded metadata MAY be recorded.

#### Scenario: Sensitive data is present in an operation

- **WHEN** an operation includes authorization headers, secrets, personal or business payloads, or file content
- **THEN** those values and raw payloads are not written to application logs; only explicitly safe identifiers and bounded metadata are recorded

### Requirement: Store each event file upload independently

EventEditor MUST хранить файлы мероприятий в существующем каталоге даты. Он MUST добавлять к нормализованной основе имени суффикс из трёх строчных латинских букв или цифр перед расширением и возвращать фактические `filePath` и `fileName`. FTP Proxy MUST отклонять занятый путь при запросе загрузки без перезаписи.

#### Scenario: Event uploads share a normalized filename

- **WHEN** два файла загружаются в один день и их имена совпадают после нормализации
- **THEN** API возвращает разные пути в одном каталоге, а каждый файл содержит данные своей загрузки

#### Scenario: A suffix is already in use

- **WHEN** выбранный путь занят
- **THEN** EventEditor проверяет следующий суффикс и возвращает HTTP 409, если все предусмотренные попытки исчерпаны

#### Scenario: An event links to an existing file

- **WHEN** мероприятие уже ссылается на ранее загруженный файл
- **THEN** новая загрузка файла с тем же именем сохраняет существующую ссылку и содержимое по ней

### Requirement: Scheduled website banner visibility
Pelican SHALL persist per-banner visibility and independently optional show and hide dates, execute actions due at Moscow midnight, and leave hidden banners available through the banner API.

#### Scenario: Resume after downtime
- **WHEN** the worker finds overdue actions at startup or on a subsequent check
- **THEN** it applies and consumes them atomically, in date order with hide taking precedence on equal dates

#### Scenario: Configured background checks
- **WHEN** the service runs on the test or production target
- **THEN** it checks at startup, at midnight and at the configured intervals of two minutes and one hour respectively

### Requirement: Persist initial banner visibility

The banner create API SHALL persist the supplied initial visibility with the new banner and default to visible when the field is omitted.

#### Scenario: Create with publication disabled

- **WHEN** a create request supplies disabled visibility
- **THEN** the banner is stored hidden from the website and returned as hidden by the banner API

#### Scenario: Create without a visibility field

- **WHEN** a create request omits visibility
- **THEN** the banner is stored and returned as visible
