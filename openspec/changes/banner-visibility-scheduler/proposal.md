## Why

Editors need to manage website visibility for individual banners without deleting their cards.

## What Changes

- Center the scheduler dialog, distinguish hidden banners in the list and place the manual visibility switch beside the edit dialog title.
- Control each schedule date with a checkbox before its date field and simplify the dialog copy.
- Save manual visibility changes together with other banner edits.
- Persist optional show and hide dates and apply due actions through Pelican.Proxy.
- Configure checks every two minutes in test and hourly in production.

## Impact

Pelican.UI, Pelican.EventEditor, Pelican.Proxy and single-container deployment configuration.
