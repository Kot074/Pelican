## Why

Для Git-тега production-релиза Pelican достаточно номера версии.

## What Changes

- Использовать формат Git-тега единого образа `v<SemVer>`.
- Перед production-деплоем создавать отсутствующий тег на финальном коммите master и проверять его цель.

## Capabilities

### Modified Capabilities

- `project-governance`: формат Git-тега production-релиза.

## Impact

Инструкции версионирования и деплоя на Dockhost.
