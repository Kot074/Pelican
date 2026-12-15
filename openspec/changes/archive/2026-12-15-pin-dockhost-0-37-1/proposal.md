## Why

Выпуск 0.37.1 исправляет генерацию PDF в production-контейнере Pelican.

## What Changes

- Зафиксировать подтверждённые теги и digest выпуска 0.37.1 в реестре образов.
- Закрепить версионный тег 0.37.1 в манифесте Dockhost.

## Capabilities

### Modified Capabilities

- `dockhost-single-container-runtime` — выбор подтверждённого образа для выпуска.

## Impact

Манифест Dockhost и реестр публикаций Docker Hub.
