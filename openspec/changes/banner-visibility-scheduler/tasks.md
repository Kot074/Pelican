## Implementation

- [x] Persist visibility and optional dates through the existing banner API and preserve state across edits and moves.
- [x] Apply due actions in a background worker with configurable checks.
- [x] Add the schedule dialog and visibility switch to cards.
- [x] Configure the test and production intervals and document the API.
- [x] Cover the scheduler and hidden banner round trip with unit tests.
- [ ] Verify service startup on the test target.

The seven Proxy banner tests cover manual visibility, moving a hidden banner, clearing dates, overdue actions and preserving a future action.
