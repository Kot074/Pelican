# OpenSpec workflow for Pelican

OpenSpec is the source of truth for every planned change to project files. Follow `rules/openspec-required.md`; create a change before editing, including for documentation, rules, skills, configuration, tests, and code.

## Starting work

1. Read the repository's `AGENTS.md`, applicable `rules/*.md` (including `rules/skill-composition.md`), and applicable `skills/*.md` before analyzing implementation.
2. Read relevant current specs under `openspec/specs/`, project documentation, and code.
3. Prepare a task branch from local `develop` or from current `master` for an explicitly requested hotfix under `rules/hotfix-workflow.md` and verify its base and worktree under `rules/skill-composition.md`, then create or update one OpenSpec change under `openspec/changes/<kebab-case-name>/` before editing project files. Use the `spec-driven` workflow with `proposal.md`, relevant `specs/<capability>/spec.md` deltas, `design.md` when there are meaningful design decisions, and `tasks.md`. A single change may cover related files in one initiative. Routine commits of work already tracked by an active change do not require a new change.
4. Discuss/confirm material ambiguities before implementation. Do not treat proposal as authorization for production deploy, external publication, destructive actions, or other actions requiring explicit permission under project rules.
5. In Codex, handle the task in the current chat without subagents. Apply the relevant skills in order, implement against the change artifacts, and mark tasks complete based on verified results. If deployment reveals a defect, apply the skill for the affected domain, verify the fix, and resume within the originally authorized target.
6. Run applicable builds/tests and report actual results. Do not claim success for checks not run.
7. For changes requiring test deployment, commit the sources on the task branch, deploy with its current version, and obtain manual acceptance of the deployed commit. After acceptance, agree and commit the new version on the task branch.
8. After required checks and any required acceptance, use `openspec archive <change-name>` and inspect the generated specs/archive diff. Commit the closure, merge the task branch into local `develop` or into local `master` for a hotfix, and verify the result under `rules/skill-composition.md`.
9. For an authorized production release, verify the sources against the accepted test commit and the version against the version agreed after acceptance. Merge `develop` into `master` only on a separate explicit request. Deploy from the current `master` and verify the version tag points to its final commit. If the requested release is absent from `master`, pause deployment until the developer requests promotion separately.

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
