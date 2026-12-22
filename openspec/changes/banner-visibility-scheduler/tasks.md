## Implementation

- [x] Size schedule label columns to their content to bring the date fields closer.
- [x] Verify service startup on the test target after adjusting date spacing.
- [x] Use light gray for hidden cards and green for buttons with a pending schedule.
- [x] Verify service startup on the test target after updating card colors.

- [x] Persist visibility and optional dates through the existing banner API and preserve state across edits and moves.
- [x] Apply due actions in a background worker with configurable checks.
- [x] Add the schedule dialog to cards.
- [x] Move the visibility switch into the banner edit dialog.
- [x] Configure the test and production intervals and document the API.
- [x] Cover the scheduler and hidden banner round trip with unit tests.
- [x] Refine the visibility switch, hidden cards and schedule dialog layout.
- [x] Apply visibility changes only on banner save.
- [x] Replace date-clear buttons with independent enable checkboxes.
- [x] Verify service startup on the test target after the schedule dialog update.

The seven Proxy banner tests cover manual visibility, moving a hidden banner, clearing dates, overdue actions and preserving a future action.

Test startup verified for image 0.40.0 built from commit 47b7d5e14927c74e658d98adf5213f6a374e1f86. Container health is healthy and the UI responds with HTTP 200.

Both existing banner list unit tests passed after moving the switch. Test startup was verified for version 0.40.0 built from commit 284e1172f403b76cbc48140b51a7820b9e64a2de. The container is healthy and the UI responds with HTTP 200.

Both banner list unit tests passed after the layout changes. Test startup was verified for version 0.40.0 built from commit 87c40a08ea2d04eefab7513fe1497233d7ec7f10. The container is healthy and the UI responds with HTTP 200.

Four banner UI unit tests passed, including saving draft visibility and discarding it when closing the editor.

Test startup verified for version 0.40.0 built from commit f4a09aba97e4f31de98bf60891413367b85c6a68. The container is healthy and the UI responds with HTTP 200.

Five banner UI unit tests passed, including validation of checked dates and exclusion of unchecked dates from the saved schedule.

Test startup verified for version 0.40.0 built from commit dfcafb7ee1a4e1816e4a407e4abc44f1b7af2c19. The container is healthy and the UI responds with HTTP 200.

All five banner UI unit tests passed after the spacing adjustment.

Test startup verified for version 0.40.0 built from commit 0604e8ffc3ea1860a601d08e7ad62e45c943b781. The container is healthy and the UI responds with HTTP 200.

Five banner UI unit tests passed, including rendering the schedule indicator only for a banner with a saved date.

Test startup verified for version 0.40.0 built from commit 7e547e2808f26fe4ce92ed3875cfc3c488b532c7. The container is healthy and the UI responds with HTTP 200.
