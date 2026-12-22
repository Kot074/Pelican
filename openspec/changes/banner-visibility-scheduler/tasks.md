## Implementation

- [x] Persist visibility and optional dates through the existing banner API and preserve state across edits and moves.
- [x] Apply due actions in a background worker with configurable checks.
- [x] Add the schedule dialog to cards.
- [x] Move the visibility switch into the banner edit dialog.
- [x] Configure the test and production intervals and document the API.
- [x] Cover the scheduler and hidden banner round trip with unit tests.
- [x] Refine the visibility switch, hidden cards and schedule dialog layout.
- [ ] Verify service startup on the test target after the layout changes.

The seven Proxy banner tests cover manual visibility, moving a hidden banner, clearing dates, overdue actions and preserving a future action.

Test startup verified for image 0.40.0 built from commit 47b7d5e14927c74e658d98adf5213f6a374e1f86. Container health is healthy and the UI responds with HTTP 200.

Both existing banner list unit tests passed after moving the switch. Test startup was verified for version 0.40.0 built from commit 284e1172f403b76cbc48140b51a7820b9e64a2de. The container is healthy and the UI responds with HTTP 200.
