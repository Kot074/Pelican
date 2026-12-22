## Why

Editors need to prepare banners before showing them on the website.

## What Changes

- Reuse the website visibility switch in the new banner dialog.
- Accept and persist initial visibility in the existing create request. Omission defaults to visible.

## Capabilities

### Modified Capabilities

- `banners-ui`: visibility control in the create dialog.
- `event-editor`: initial visibility through EventEditor and Proxy.

## Impact

Affects the Angular banner editor and the EventEditor and Proxy banner creation contracts.
