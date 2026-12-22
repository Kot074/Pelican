## ADDED Requirements

### Requirement: Banner visibility controls
Each banner card SHALL provide a schedule dialog with independently optional show and hide dates. The scheduler dialog SHALL be centered in the viewport. The banner edit dialog SHALL place the manual visibility switch labeled «Показать» next to its heading. Cards of hidden banners SHALL have a light gray background and identify their status. A banner’s schedule button SHALL have a green background while at least one show or hide date is pending.

#### Scenario: Enable or disable scheduled dates
- **WHEN** an editor opens the schedule dialog
- **THEN** it shows a checkbox before each date field, checked for saved dates and unchecked for unscheduled actions

#### Scenario: Save a schedule
- **WHEN** an editor saves the schedule with dates for the checked actions
- **THEN** the schedule includes only the checked actions, even if an unchecked date field still has a draft value, and the banner remains available in Pelican

#### Scenario: Enable an action without a date
- **WHEN** an editor submits a checked action without a date
- **THEN** the dialog asks for the missing date and retains the draft

#### Scenario: Save a visibility change
- **WHEN** an editor changes the manual switch and successfully saves the banner
- **THEN** the website visibility changes together with the other edits and pending dates are preserved

#### Scenario: Close without saving
- **WHEN** an editor changes the manual switch and closes the edit dialog without saving
- **THEN** the website visibility stays unchanged
