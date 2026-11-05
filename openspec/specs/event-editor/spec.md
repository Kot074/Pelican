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
