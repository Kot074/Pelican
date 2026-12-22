## ADDED Requirements

### Requirement: Banner visibility controls
Each banner card SHALL provide a manual website visibility switch and a schedule dialog with independently optional show and hide dates.

#### Scenario: Schedule or clear dates
- **WHEN** an editor saves any combination of show and hide dates, including two empty fields
- **THEN** the banner uses that schedule and continues to appear in Pelican regardless of its website visibility

#### Scenario: Toggle visibility
- **WHEN** an editor changes the manual switch
- **THEN** the website visibility changes and pending dates are preserved
