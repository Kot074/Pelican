# Project Governance Specification

## MODIFIED Requirements

### Requirement: Project safety rules remain authoritative

OpenSpec artifacts MUST NOT override applicable repository rules, service boundaries, deployment approvals, secret-handling requirements, or explicit user confirmation requirements. Repository ignore rules MUST exclude generated build/test outputs, local caches, temporary task diagnostics, and backup artifacts from the normal Git candidate set while preserving source files and documentation required to build the project or collaborate with agents.

#### Scenario: Generated build and test outputs are created

- **WHEN** local builds or tests create output, cache, coverage, or result files
- **THEN** those generated files are ignored by Git unless a specific checked-in fixture or project input is explicitly required

#### Scenario: Temporary task artifacts are created

- **WHEN** task execution creates logs, transient command output, local backups, or temporary diagnostics
- **THEN** those local artifacts are ignored without deleting them, while necessary source, build configuration, documentation, and agent instructions remain trackable

#### Scenario: Project source resembles a temporary file type

- **WHEN** a valid project source or required script uses a file type that may also be used for temporary artifacts
- **THEN** ignore patterns MUST target known temporary names/locations rather than broadly ignoring that source-file type

#### Scenario: Change requests a restricted operation

- **WHEN** a proposed task includes deployment, publication, destructive operations, or secret-sensitive work
- **THEN** the applicable project safety rule and its explicit approval requirements remain in force