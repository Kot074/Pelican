## Why

The conference email TXT download can return HTTP 502 when Proxy fails to resolve participant email addresses using a GUID collection query.

## What Changes

- Resolve addresses from client cards with the existing MySQL-compatible participant query.

## Impact

- Pelican.Proxy conference email export.
