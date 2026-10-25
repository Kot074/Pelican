# Project Governance Specification

## Purpose

This specification records the accepted workflow for proposing and managing changes in the Pelican repository.

## Requirements

### Requirement: OpenSpec is the source of truth for new changes

New feature, behavior, API, UI, and infrastructure changes MUST be represented by an OpenSpec change under `openspec/changes/` before implementation.

#### Scenario: New change is proposed

- **WHEN** a developer requests new or changed system behavior
- **THEN** the work is captured as a change with a proposal and applicable specification deltas, design, and implementation tasks before implementation begins

### Requirement: Accepted specifications describe current behavior

Accepted and current requirements MUST be maintained under `openspec/specs/`. A change proposal MUST express modifications as deltas and MUST NOT silently replace unrelated accepted requirements.

#### Scenario: Change is archived

- **WHEN** an implemented change is ready to be archived
- **THEN** its accepted requirements are incorporated into the relevant main specifications and the change is retained in the archive

### Requirement: Legacy task history is archived

Historical task descriptions and their former summary MUST be retained under `openspec/changes/archive/legacy-tasks/` as read-only records, not as active requirements or a task-management workflow.

#### Scenario: Existing task is encountered

- **WHEN** work references a legacy task
- **THEN** the historical record may be consulted, but current behavior is verified against the current code and accepted specifications

### Requirement: Project safety rules remain authoritative

OpenSpec artifacts MUST NOT override applicable repository rules, service boundaries, deployment approvals, secret-handling requirements, or explicit user confirmation requirements.

#### Scenario: Change requests a restricted operation

- **WHEN** a proposed task includes deployment, publication, destructive operations, or secret-sensitive work
- **THEN** the applicable project safety rule and its explicit approval requirements remain in force

### Requirement: Reference documentation remains maintained

Detailed API references and operational instructions MUST remain in `docs/`; OpenSpec specifications complement and do not replace those documents.

#### Scenario: API behavior changes

- **WHEN** an implemented change alters documented API behavior
- **THEN** the relevant API reference in `docs/` is reviewed and updated as required by project instructions

### Requirement: OpenSpec is the only active change workflow

All new feature, behavior, API, UI, and infrastructure changes MUST be represented and tracked through OpenSpec changes and accepted specifications. Active project instructions MUST NOT prescribe legacy task files, task numbering, or a separate task summary.

#### Scenario: A new change is requested

- **WHEN** a developer requests new or changed system behavior
- **THEN** the work is captured and tracked through OpenSpec without creating a legacy task record
