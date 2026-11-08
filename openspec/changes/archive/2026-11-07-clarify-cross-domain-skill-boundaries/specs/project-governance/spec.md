## ADDED Requirements

### Requirement: Cross-domain tasks compose skills by file ownership

When one user request spans application implementation and deployment, applicable skills MUST be composed by responsibility: backend/frontend skills own application source, tests, and migrations; DevOps owns infrastructure and deployment configuration; deployment skills own the ordered execution and verification of their target environment. Each skill MUST edit only files within its ownership boundary.

#### Scenario: Test deployment reveals an application-code defect

- **WHEN** the test-deploy workflow identifies that a container failure is caused by backend or frontend source, tests, or migrations
- **THEN** it records safe diagnostics and stops the current deployment sequence, then hands the defect to the owning implementation skill for correction and verification under an OpenSpec change

#### Scenario: Test deployment reveals an infrastructure defect

- **WHEN** the test-deploy workflow identifies that a failure is caused by Compose, Dockerfile, or deployment configuration
- **THEN** the DevOps skill owns the permitted infrastructure fix and the test-deploy workflow reruns its ordered validation

#### Scenario: Request spans application and infrastructure files

- **WHEN** one requested outcome requires coordinated application and infrastructure changes
- **THEN** one appropriately scoped OpenSpec change MAY cover both areas, while each file is edited only under its owning skill and applicable approval rules

### Requirement: Deployment handoff preserves the authorized target

After the owning implementation or infrastructure skill completes and verifies a fix discovered during deployment, the deployment workflow MAY resume from its first required step, but it MUST use only the target environment originally authorized by the user.

#### Scenario: Test deployment resumes after a verified fix

- **WHEN** a test-deployment blocker is fixed and the owning skill's checks pass
- **THEN** the test-deploy workflow MAY restart its ordered procedure for the same test environment

### Requirement: Deployment authorization does not expand across environments or protected actions

Authorization for a test deployment MUST NOT be treated as authorization for stage, production, Dockhost publication, image publication, destructive actions, or separately restricted data/schema changes.

#### Scenario: Test deployment request is not a production authorization

- **WHEN** a user authorizes a test deployment or repair of the test environment
- **THEN** that authorization applies only to the test target and does not authorize stage, production, Dockhost, image publication, destructive actions, or separately restricted data operations