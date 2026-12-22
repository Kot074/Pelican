# Pelican.EventEditor API

**Internal service:** `http://pelican-event-editor:7406`
**Gateway base:** `/eventEditorApi`
**Authentication:** Only exact `GET /api/info` is anonymous. Every other endpoint—including all Archive operations and `GET /api/info/logs/{date}`—requires a valid Bearer JWT.

## Route migration map

The gateway removes the legacy service prefix and forwards the remainder to EventEditor `/api/`. The following resource roots distinguish endpoints that previously collided when the controllers are hosted in one application. Except for the explicit roots below, method, request/response DTO, authorization, and side effects remain those of the source endpoint.

| Previous service and path | EventEditor path | Notes |
|---|---|---|
| Events `/api/events[/{categoryId}]` | `/api/events[/{categoryId}]` | Events CRUD; lowercase path used by UI |
| Events `/api/sections[/{id}]` | `/api/sections[/{id}]` | Sections CRUD; lowercase path used by UI |
| Events `/api/categories[/{categoryId}]` | `/api/categories[/{categoryId}]` | Events categories; shared operation route |
| Events `/api/FileNames[/{id}]` | `/api/file-names[/{id}]` | Normalized to lowercase kebab-case |
| Events `POST /api/files/upload` | `POST /api/events-files/upload` | Raw request body; `fileName` query parameter; disambiguates controller identity |
| Banners `/api/banners[/{id}]`, `POST /api/banners/migrate` | Same | Banner CRUD/migration |
| Banners `/api/archive/categories[/{categoryId}]` | `/api/archive/categories[/{categoryId}]` | Archive category operations |
| Banners `/api/archive/categories/{categoryId}/items` | Same | Archive item listing |
| Banners `/api/archive/items`, `/api/archive/content-items[/{contentId}]` | Same | Archive content operations |
| Banners `POST /api/files` | `POST /api/banner-files` | Multipart upload; disambiguates controller identity |
| Tools `/api/Rib/*` | Same | Existing controller route retained |
| Tools `/api/Ris/*` | Same | Existing controller route retained |
| Tools `/api/ScientificCouncil/*` | Same | Existing controller route retained |
| Tools `/api/OrganizingCommittee/*` | Same | Existing controller route retained |
| Each old `/api/info` | `GET /api/info` | One anonymous EventEditor identity/version endpoint |
| Each old `/api/info/logs/{date}` | `GET /api/info/logs/{date}` | One authenticated endpoint and shared daily log; date must be `yyyy-MM-dd` |

### Unified service information and logs

`GET /api/info` returns the JSON object `{ "name", "version", "description", "timestamp" }`. The `name` is `Pelican.EventEditor`, `version` is the deployed assembly informational version (falling back to assembly version), `description` identifies the unified event/banner/archive/tools service, and `timestamp` is the current UTC time. This exact GET is anonymous; other methods and paths require Bearer JWT.

`GET /api/info/logs/{date}` requires Bearer JWT. Supply the date as `yyyy-MM-dd`; a successful response downloads `log-yyyyMMdd.txt` as `text/plain`, or returns `404` when the daily file is absent. All EventEditor application and migrated module events use the same Serilog daily rolling file `Logs/log-yyyyMMdd.txt`; retention is 30 daily files. Size-based rolling is disabled so each date maps to one downloadable file.

Log entries created while handling a request include `[TraceId=<id>]`. Search for the same value in the daily logs of EventEditor and any other Pelican services called by that request. Pelican propagates W3C trace context through the `traceparent` header.

- Gateway examples: `/eventEditorApi/events`, `/eventEditorApi/categories`, `/eventEditorApi/file-names`, `/eventEditorApi/events-files/upload`, `/eventEditorApi/archive/categories`, `/eventEditorApi/banner-files`, `/eventEditorApi/Rib/rib`, and `/eventEditorApi/info`.

### Authorization delta

The merged host requires Bearer JWT for every operation except exact `GET /api/info`. This intentionally tightens the former Banners Archive endpoints, which had `[AllowAnonymous]`. A trailing slash (`GET /api/info/`) is not the anonymous endpoint. `OPTIONS`, other methods on `/api/info`, and `/api/info/logs/{date}` require JWT.

### EventEditor routes and response contracts

All routes below are protected by Bearer JWT except the exact info GET noted above. Events, sections, and file-name CRUD preserve the source DTOs and proxy response status/body. Event file upload accepts the raw request body with a required `fileName` query parameter, returns `400` for missing name/empty body, and returns `200` with `{ filePath, fileName }` on success. The returned name includes a three-character suffix before the extension. The path stays in the date directory. If no candidate is available within the retry limit, the API returns `409`. Banner CRUD retains its source status codes (`200`, `201`, `204`, `404`, and mapped Proxy errors as applicable). Updating the side preserves the banner UUID. The start date of a linked banner is also the conference date. Archive operations retain their source DTOs and response bodies/statuses; archive authorization is intentionally tightened as described above. Tools routes retain their original request formats and service behavior.

The former module API documents have been removed as part of service retirement. This file is the canonical current API reference for EventEditor.

### Route verification notes

- Events CRUD roots are `/api/events`, `/api/sections`, and `/api/categories`. Events retain their original parameter names/actions, and categories remain under `/api/categories`.
- Event file upload and Banners multipart upload use distinct routes `/api/events-files/upload` and `/api/banner-files` because both source controllers were named `FilesController`.
- Banners Archive and Events categories both use `/api/categories` at the upstream Proxy layer, but archive routes are grouped under `/api/archive` at EventEditor.
- Source Banners Archive creation previously used `CreatedAtAction` against a GET action that did not exist for the created resource. EventEditor returns `201 Created` with a concrete category/items Location instead, keeping the response status and DTO while making Location resolvable.
- Route smoke tests use a stub Users endpoint and valid-shaped bearer token. They verify MVC route selection without making external Proxy/FTP/MySQL mutations; the receiving service is not contacted unless a route handler reaches it, and calls that do reach Proxy are isolated to the test host.

## Contract inventory and compatibility notes

- Events, sections, and categories continue to use the existing Proxy/Joomla API. `FileNames` CRUD uses the Pelican storage API at `/api/pelican-data/file-names`; EventEditor forwards the caller's Bearer token and preserves the public `/api/file-names` DTO/status contract. Event file upload writes through the configured FTP integration.
- Banner, archive, and file operations use Proxy-backed MySQL/FTP effects and all require Bearer JWT in EventEditor.
- Tools RIB, RIS, Scientific Council, and Organizing Committee operations retain upload validation, Proxy effects, Users JWT validation, and authorization.
- Exact `GET /api/info` is the only anonymous EventEditor endpoint. All other methods and paths, including `/api/info/logs/{date}`, require Bearer JWT. `GET /api/info/logs/{date}` returns the single daily EventEditor log file containing all module log events.
- `FileNames` PostgreSQL rows were archived in `backups/eventeditor-filenames.csv` and are not imported automatically. Do not use FileNames writes until the Proxy-owned `pelican_event_editor_file_names` table has been created in an approved isolated schema; existing PostgreSQL data remains untouched.
- Legacy `/toolsApi/`, `/eventsApi/`, and `/bannersApi/` gateway prefixes are removed; no aliases are provided.

This route map and the EventEditor operation descriptions are the current API contract. Legacy projects, their old gateway aliases, and module-specific API documents are retired.

### Banner visibility and schedule

Banner reads include `isVisible` and `schedule`. Hidden banners are returned by the same list and lookup routes.
Use `"isVisible": false` in `POST /api/banners` (`/eventEditorApi/banners` through the gateway) to create a banner hidden from the website. Omitting `isVisible` creates a visible banner.

Use `PUT /api/banners/{id}` (`/eventEditorApi/banners/{id}` through the gateway) with either or both of these fields:

- `"isVisible": false` hides the banner immediately. Use `true` to show it. This field preserves the pending schedule.
- `"schedule": { "showOn": "2027-05-01", "hideOn": null }` replaces both scheduled dates. Use two null dates to clear the schedule. Omitting `schedule` preserves it.

Dates use `yyyy-MM-dd` and take effect at 00:00 Moscow time. The Proxy worker checks on startup, at midnight and at the interval configured in `BannerVisibility__CheckIntervalMinutes` (two minutes in test, 60 in production). It consumes due dates after applying them. When both dates are due, the later action wins. If the dates are the same, the banner is hidden.
