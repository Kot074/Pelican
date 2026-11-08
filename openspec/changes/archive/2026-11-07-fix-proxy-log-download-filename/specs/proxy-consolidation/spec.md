## ADDED Requirements

### Requirement: Proxy daily log filename matches the rolling sink

Pelican.Proxy MUST locate the daily log using the Serilog rolling filename `Logs/log-yyyyMMdd.txt` for the requested date. The public endpoint MUST continue accepting dates in `yyyy-MM-dd` format.

#### Scenario: Download an existing daily Proxy log

- **WHEN** an authorized client requests `/api/info/logs/{date}` for a date with a Serilog daily log
- **THEN** Proxy returns the bytes from `Logs/log-yyyyMMdd.txt` as a downloadable `text/plain` response
