# EventEditor Specification

## MODIFIED Requirements

### Requirement: Preserve existing data boundaries

EventEditor MUST retain the Events PostgreSQL database and migrations and the existing MySQL/FTP access through Pelican.Proxy. This change MUST NOT migrate, merge, or delete application data or change storage schemas without a separately accepted requirement. The `FileNames` storage cutover is an explicitly accepted scope of this change: EventEditor MUST use the Proxy FileNames API and MUST NOT import PostgreSQL data; the PostgreSQL source remains untouched and the new Proxy table remains empty. Other EventEditor storage changes remain outside this requirement.

#### Scenario: EventEditor starts against existing stores

- **WHEN** EventEditor развернут в тесте с существующими настроенными базами и Proxy
- **THEN** операции прикладного хранения выполняются через `Pelican.Proxy`, а сервис не требует PostgreSQL или прямой строки подключения к MySQL

#### Scenario: FileNames use Proxy without importing PostgreSQL data

- **WHEN** EventEditor serves a FileNames request after this change
- **THEN** it calls the Proxy storage API, does not import the PostgreSQL rows, and leaves the PostgreSQL source untouched; the CSV remains a separate verified archive