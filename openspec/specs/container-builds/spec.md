# container-builds Specification

## Purpose
TBD - created by archiving change optimize-container-builds. Update Purpose after archive.

## Requirements

### Requirement: .NET container builds compile each service once

Dockerfiles for all six Pelican .NET services MUST publish Release output without performing a redundant standalone build immediately before publish.

#### Scenario: .NET service image is built

- **WHEN** a Pelican .NET service image is built
- **THEN** Docker runs restore and a single Release publish compilation to produce the runtime artifacts

### Requirement: Container optimization is measured without changing deployment targets

Container build optimizations MUST be validated against recorded image-size and build-time baselines, and MUST NOT change deployment targets or restart running environments unless separately requested and approved.

#### Scenario: Image build optimization is validated

- **WHEN** an optimized image is built for comparison
- **THEN** its exact tag, image size and build duration are recorded, and currently running environments remain unchanged
