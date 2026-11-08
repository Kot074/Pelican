## ADDED Requirements

### Requirement: Pelican has two deployment targets

Pelican MUST define exactly two active deployment targets: a single-container test deployment and a Dockhost production deployment. The test target MUST use local test-prefixed SemVer application images and isolated test resources. The production target MUST use the Dockhost project manifest. Active deployment instructions MUST NOT prescribe a separate stage target or the retired multi-container test target.

#### Scenario: A developer requests a test deployment

- **WHEN** a developer requests a test deployment
- **THEN** the single-container Compose configuration is built from current source and run with isolated test resources

#### Scenario: A developer requests production deployment

- **WHEN** a developer explicitly requests publishing Pelican to Dockhost
- **THEN** the Dockhost project manifest is applied following the production deployment procedure and its permissions

#### Scenario: Deployment guidance is consulted

- **WHEN** an agent reads active deployment guidance
- **THEN** it presents only the single-container test and Dockhost production targets
