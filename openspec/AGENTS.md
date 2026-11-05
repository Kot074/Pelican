# OpenSpec workflow for Pelican

OpenSpec is the source of truth for every planned change to project files. Follow `rules/openspec-required.md`; create a change before editing, including for documentation, rules, skills, configuration, tests, and code.

## Starting work

1. Read the repository's `AGENTS.md`, applicable `rules/*.md` (including `rules/skill-composition.md` for cross-domain tasks), and applicable `skills/*.md` before analyzing implementation.
2. Read relevant current specs under `openspec/specs/`, project documentation, and code.
3. For every requested project-file change, create an OpenSpec change under `openspec/changes/<kebab-case-name>/` before editing files, using the `spec-driven` workflow: `proposal.md`, relevant `specs/<capability>/spec.md` deltas, `design.md` when there are meaningful design decisions, and `tasks.md`. A single change may cover related files in one initiative; routine commits of work already tracked by an active change do not require a new change.
4. Discuss/confirm material ambiguities before implementation. Do not treat proposal as authorization for production deploy, external publication, destructive actions, or other actions requiring explicit permission under project rules.
5. Implement against the change artifacts and mark tasks complete only when verified. For cross-domain tasks, compose skills by file ownership under `rules/skill-composition.md`; hand off defects to their owning skill without allowing one skill to edit another domain's files. A deployment workflow may resume after the owner completes and verifies the fix, within the originally authorized target.
6. Run applicable builds/tests and report actual results. Do not claim success for checks not run.
7. Archive only after implementation and required user validation are complete. Use `openspec archive <change-name>` and inspect the generated specs/archive diff.

## Scope and specs

- Capabilities may span services; use one change when a single behavior requires coordinated work across components. Document ownership and affected services in the proposal/tasks.
- `openspec/specs/` describes current accepted behavior. Proposal spec files are deltas, not replacements; keep requirements testable and use SHALL/MUST for normative requirements.
- Keep API/reference manuals and operational instructions in `docs/`; OpenSpec specs complement those documents and do not replace detailed API documentation.
- Keep project policy in `rules/` and execution procedures in `skills/`. A change proposal cannot override their safety restrictions.

## Historical records

- Previous task descriptions and their former summary are preserved under `openspec/changes/archive/legacy-tasks/` with their original relative paths.
- This archive is read-only history, not an active task system or a source of current requirements. Verify current behavior against `openspec/specs/` and implementation.

## Validation commands

- `openspec list --changes`
- `openspec list --specs`
- `openspec validate <change-name> --strict`
- `openspec validate --all --strict`

Use commands supported by the installed CLI (`openspec --help`). Do not use `archive --yes` to bypass review.