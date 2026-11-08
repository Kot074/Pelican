# container-runtime-images Specification

## Purpose
TBD - created by archiving change experiment-dotnet-runtime-image. Update Purpose after archive.

## Requirements

### Requirement: Runtime image alternatives are evaluated in isolation

An alternative service runtime image MUST be evaluated using a dedicated experimental build configuration and local test tag without changing the normal service Dockerfile, deployment references, or running containers.

#### Scenario: Candidate runtime image is compared

- **WHEN** an alternative runtime image is built for evaluation
- **THEN** the baseline and candidate image references, IDs, architecture, and sizes are recorded using the same measurement method, and existing environments remain unchanged

### Requirement: Runtime compatibility is verified before adoption

A runtime image candidate MUST pass service startup, healthcheck, HTTPS/TLS, globalization/ICU, and native dependency checks before it is considered for adoption.

#### Scenario: Runtime candidate passes smoke tests

- **WHEN** the experimental service starts
- **THEN** its public health endpoint returns HTTP success, its container healthcheck becomes healthy, and the documented runtime compatibility checks pass
