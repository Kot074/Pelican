## Why

Editors need to manage website visibility for individual banners without deleting their cards.

## What Changes

- Add a schedule action to banner cards and a manual visibility switch to the banner edit dialog.
- Persist optional show and hide dates and apply due actions through Pelican.Proxy.
- Configure checks every two minutes in test and hourly in production.

## Impact

Pelican.UI, Pelican.EventEditor, Pelican.Proxy and single-container deployment configuration.
