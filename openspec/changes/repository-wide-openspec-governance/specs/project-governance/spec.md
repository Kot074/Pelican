## ADDED Requirements

### Requirement: Every project file change is tracked through OpenSpec

Any planned change that creates, edits, renames, or deletes a file within the project MUST be described by an OpenSpec change created before the first file modification. This applies to application code, tests, configuration, documentation, rules, skills, and OpenSpec artifacts. One change MAY cover multiple files that belong to the same initiative. Routine commits that record work already covered by an existing change do not require a new change.

#### Scenario: A project file change is requested

- **WHEN** a developer requests a change that will modify one or more project files
- **THEN** an OpenSpec change describing its scope is created before any project file is modified

#### Scenario: Multiple related files are changed

- **WHEN** one initiative requires edits to several project files
- **THEN** one OpenSpec change MAY describe and track the complete related file set

#### Scenario: Existing work is committed

- **WHEN** a routine commit records changes already described by an active OpenSpec change
- **THEN** a new OpenSpec change is not required solely for creating that commit