# Proposal

## Why

Pelican.Proxy log download currently searches for `log_yyyyMMdd.txt`, while its Serilog daily rolling sink creates `log-yyyyMMdd.txt`. Consequently, the UI request uses the correct date and route but receives 404 for an existing log.

## What Changes

- Make Proxy log retrieval use the filename emitted by the configured Serilog rolling sink: `log-yyyyMMdd.txt`.
- Keep the public date route and `yyyy-MM-dd` request format unchanged.
- Add a regression test covering retrieval of a Serilog-named daily log.

## Capabilities

### Modified Capabilities

- `proxy-consolidation` — define and enforce the daily log filename contract.

## Impact

- Pelican.Proxy log service and tests.
- Proxy consolidation OpenSpec specification.
- No UI route, date format, authentication, or deployment configuration changes.