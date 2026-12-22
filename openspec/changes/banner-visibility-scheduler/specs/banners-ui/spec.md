## ADDED Requirements

### Requirement: Banner visibility controls
Each banner card SHALL provide a schedule dialog with independently optional show and hide dates. The scheduler dialog SHALL be centered in the viewport. The banner edit dialog SHALL place the manual visibility switch labeled «Показать» next to its heading. Cards of hidden banners SHALL have a distinct background and identify their status.

#### Scenario: Schedule or clear dates
- **WHEN** an editor saves any combination of show and hide dates, including two empty fields
- **THEN** the banner uses that schedule and continues to appear in Pelican regardless of its website visibility

#### Scenario: Toggle visibility
- **WHEN** an editor changes the manual switch in the edit dialog
- **THEN** the website visibility changes and pending dates are preserved
