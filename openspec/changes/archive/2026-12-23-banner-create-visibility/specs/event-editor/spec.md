## ADDED Requirements

### Requirement: Persist initial banner visibility

The banner create API SHALL persist the supplied initial visibility with the new banner and default to visible when the field is omitted.

#### Scenario: Create with publication disabled

- **WHEN** a create request supplies disabled visibility
- **THEN** the banner is stored hidden from the website and returned as hidden by the banner API

#### Scenario: Create without a visibility field

- **WHEN** a create request omits visibility
- **THEN** the banner is stored and returned as visible
