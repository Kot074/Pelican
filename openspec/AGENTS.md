# OpenSpec workflow for Pelican

OpenSpec is the source of truth for every planned change to project files. Follow `rules/openspec-required.md`; create a change before editing, including for documentation, rules, skills, configuration, tests, and code.

## Starting work

1. Read the repository's `AGENTS.md`, applicable `rules/*.md` (including `rules/skill-composition.md`), and applicable `skills/*.md` before analyzing implementation.
2. Read relevant current specs under `openspec/specs/`, project documentation, and code.
3. Prepare the task branch and worktree under `rules/skill-composition.md`, then create or update one OpenSpec change under `openspec/changes/<kebab-case-name>/` before editing project files. Use the `spec-driven` workflow with `proposal.md`, relevant `specs/<capability>/spec.md` deltas, `design.md` when there are meaningful design decisions, and `tasks.md`. A single change may cover related files in one initiative. Routine commits of work already tracked by an active change do not require a new change.
4. Discuss/confirm material ambiguities before implementation. Do not treat proposal as authorization for production deploy, external publication, destructive actions, or other actions requiring explicit permission under project rules.
5. In Codex, handle the task in the current chat without subagents. Apply the relevant skills in order, implement against the change artifacts, and mark tasks complete based on verified results. If deployment reveals a defect, apply the skill for the affected domain, verify the fix, and resume within the originally authorized target.
6. Run applicable builds/tests and report actual results. Do not claim success for checks not run.
7. In the standard Codex workflow, deploy the current task worktree to the test target under `rules/skill-composition.md`. After verifying startup, share the test URL with the developer for manual acceptance. Keep the change active until the developer explicitly confirms successful manual verification of the current result.
8. Archive the change after implementation, required checks, and required user validation are complete. The standard Codex workflow requires both verified test deployment and manual acceptance. Use `openspec archive <change-name>` and inspect the generated specs/archive diff.
9. In Codex, after acceptance and archiving, commit the task worktree changes, merge the branch into local `master`, and verify the result under `rules/skill-composition.md`, subject to user limits, access, and required checks.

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
