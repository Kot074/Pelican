## Why

A mouse click immediately after a dynamic field can leave the native caret at a position Quill interprets as the start of the field.

## What Changes

- Preserve the position after a dynamic field when typing or pressing Enter in the template editor.

## Capabilities

### Modified Capabilities

- `conference-management` — Keep the caret after dynamic fields in templates.

## Impact

- Pelican.UI template editor and its unit tests.
