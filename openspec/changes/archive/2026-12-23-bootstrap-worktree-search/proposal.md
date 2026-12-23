## Why

Dependencies, the model and the index live outside Git and are missing in newly created worktrees.

## What Changes

- Prepare vector search in existing worktrees using local assets when available.
- Provide a repository-local Git hook that prepares vector search when Git checks out a new worktree.

## Capabilities

### Modified Capabilities

- `local-repo-search`: Bootstrap each worktree with its own usable index.

## Impact

Local Git tooling and OpenSpec.
