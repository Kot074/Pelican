## Implementation

- [x] Persist visibility and optional dates through the existing banner API and preserve state across edits and moves.
- [x] Apply due actions in a background worker with configurable checks.
- [x] Add the schedule dialog to cards.
- [x] Move the visibility switch into the banner edit dialog.
- [x] Configure the test and production intervals and document the API.
- [x] Cover the scheduler and hidden banner round trip with unit tests.
- [ ] Verify service startup on the test target after moving the switch.

The seven Proxy banner tests cover manual visibility, moving a hidden banner, clearing dates, overdue actions and preserving a future action.

Test startup verified for image 0.40.0 built from commit 47b7d5e14927c74e658d98adf5213f6a374e1f86. Container health is healthy and the UI responds with HTTP 200.
