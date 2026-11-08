## ADDED Requirements

### Requirement: Single-container runtime is the standard test target

The single-container Compose runtime MUST be the standard Pelican test deployment, use isolated test resources and local `test-*:SemVer` images built from current source, and expose the UI at the documented test URL.

#### Scenario: Test deployment builds the current source

- **WHEN** the test deployment is run
- **THEN** Compose builds the all-in-one application image locally with a test-prefixed SemVer tag and starts it without pulling or rebuilding during `up`
