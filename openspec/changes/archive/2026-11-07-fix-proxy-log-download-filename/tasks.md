# Tasks

## 1. Align Proxy log lookup with Serilog

- [x] 1.1 Use the Serilog rolling filename (`log-yyyyMMdd.txt`) for file download lookup.
- [x] 1.2 Add regression coverage proving an existing hyphenated daily log is found and returned.
- [x] 1.3 Proxy tests passed (27/27), Proxy backend build succeeded, strict OpenSpec validation passed, and `git diff --check` passed. Build/test restore reported existing NU1603 and NU1902/NU1903 package warnings.
- [x] 1.4 Rebuilt the local single-container image with `--no-cache` and redeployed it. The container is healthy; UI, Users, Proxy, and EventEditor endpoints returned HTTP 200. The deployed daily file `log-20261107.txt` exists, and its protected download endpoint returned the expected HTTP 401 without a JWT (rather than 404). No stage/production deployment, image publication, or data changes were performed.

## Implementation summary

Proxy log downloads now look up `log-yyyyMMdd.txt`, matching the actual Serilog daily rolling filename. The existing `yyyy-MM-dd` request date and `/mysqlApi/Info/logs/{date}` route remain unchanged. Regression test verifies the hyphenated filename is found and returned.