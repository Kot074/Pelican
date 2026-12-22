## ADDED Requirements

### Requirement: Scheduled website banner visibility
Pelican SHALL persist per-banner visibility and independently optional show and hide dates, execute actions due at Moscow midnight, and leave hidden banners available through the banner API.

#### Scenario: Resume after downtime
- **WHEN** the worker finds overdue actions at startup or on a subsequent check
- **THEN** it applies and consumes them atomically, in date order with hide taking precedence on equal dates

#### Scenario: Configured background checks
- **WHEN** the service runs on the test or production target
- **THEN** it checks at startup, at midnight and at the configured intervals of two minutes and one hour respectively
