# Pelican.Proxy API

**Base URL:** `http://localhost:7401`
**Authentication:** JWT Bearer Token, except `GET /api/info`.

`Pelican.Proxy` combines the Joomla/MySQL API and the FTP file/directory API previously provided by separate services. Existing API routes and DTOs are retained in this combined service.

## MySQL API

All existing MySQL routes are retained, including `/api/sections`, `/api/categories`, `/api/events`, `/api/banners` and `/api/content`, with their existing HTTP methods, DTOs and Bearer authentication.

## FTP API

All existing FTP routes are retained, including `/api/files`, `/api/files/exists`, `/api/files/download`, `/api/directories`, `/api/directories/exists` and `/api/directories/children`, with existing query parameters, DTOs and Bearer authentication. FTP service settings are configured in `FtpService`. For `POST /api/files`, pass `overwrite=false` to return `409` when the destination already exists. The default permits replacement.

## Info

`GET /api/info` is the only anonymous endpoint and reports the combined service identity for health monitoring. `GET /api/info/logs/{date}` returns the combined service's log file as `text/plain`, and `GET /api/info/logs-list/{date}` returns parsed log entries as JSON; both require a valid Bearer JWT.

## Deployment

The combined service listens on port `7401`. Existing public nginx prefixes `/mysqlApi/` and `/ftpApi/` are preserved and both route to this service. Internal consumers use the `ProxyService:BaseUrl` configuration key.