## ADDED Requirements

### Requirement: Initial banner visibility control

The banner create dialog SHALL place the website visibility switch next to the heading and disable it by default. Saving SHALL send the selected visibility with the new banner.

#### Scenario: Create a hidden banner

- **WHEN** an editor saves a new banner with the default switch position
- **THEN** the create request includes disabled website visibility

#### Scenario: Publish on creation

- **WHEN** an editor turns on the switch and saves a new banner
- **THEN** the create request includes enabled website visibility
