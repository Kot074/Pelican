# Project Governance Specification

## MODIFIED Requirements

### Requirement: Project safety rules remain authoritative

OpenSpec artifacts MUST NOT override applicable repository rules, service boundaries, deployment approvals, secret-handling requirements, or explicit user confirmation requirements. Code-review or formatting findings that do not prevent a required component build MUST NOT, by themselves, block a requested commit. When a developer requests a commit, all project files not excluded by applicable `.gitignore` rules MUST be included; specific files may be left out only when the developer explicitly requests those exclusions. A failed required build and applicable safety restrictions remain blocking.

Repository ignore rules MUST exclude generated build/test outputs, local caches, temporary task diagnostics, and backup artifacts from the normal Git candidate set while preserving source files and documentation required to build the project or collaborate with agents.

#### Scenario: Generated build and test outputs are created

- **WHEN** local builds or tests create output, cache, coverage, or result files
- **THEN** those generated files are ignored by Git unless a specific checked-in fixture or project input is explicitly required

#### Scenario: Temporary task artifacts are created

- **WHEN** task execution creates logs, transient command output, local backups, or temporary diagnostics
- **THEN** those local artifacts are ignored without deleting them, while necessary source, build configuration, documentation, and agent instructions remain trackable

#### Scenario: Project source resembles a temporary file type

- **WHEN** a valid project source or required script uses a file type that may also be used for temporary artifacts
- **THEN** ignore patterns MUST target known temporary names/locations rather than broadly ignoring that source-file type

#### Scenario: Non-blocking code finding during commit preparation

- **WHEN** commit preparation identifies a code or formatting finding that does not prevent the required build from succeeding
- **THEN** the finding is reported as appropriate but does not by itself prevent the requested commit

#### Scenario: Commit includes all non-ignored project files

- **WHEN** a developer requests a commit and no specific file exclusions are stated
- **THEN** all changed and new project files not ignored by applicable `.gitignore` rules are included in the commit

#### Scenario: Developer explicitly excludes specific files

- **WHEN** a developer requests that named files be left outside the commit
- **THEN** those named files are excluded and all other non-ignored project files are included

#### Scenario: Required build fails

- **WHEN** a required component build fails
- **THEN** commit preparation stops and reports the build failure

#### Scenario: Safety restriction is encountered

- **WHEN** commit preparation encounters a secret, credential, unsafe or unclear file, or missing required approval
- **THEN** the applicable safety restriction remains in force and commit preparation stops for resolution

#### Scenario: Change requests a restricted operation

- **WHEN** a proposed task includes deployment, publication, destructive operations, or secret-sensitive work
- **THEN** the applicable project safety rule and its explicit approval requirements remain in force

#### Scenario: Archive retains accepted project governance scenarios

- **WHEN** the commit policy change is archived into the current project-governance specification
- **THEN** existing requirements for generated outputs, temporary task artifacts, and source files resembling temporary types remain alongside the new commit-policy requirements