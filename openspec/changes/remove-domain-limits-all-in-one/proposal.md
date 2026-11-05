# Proposal

## Why

Dockhost-манифест альтернативного all-in-one развёртывания объявляет домен и HTTP route, из-за чего применение конфигурации создаёт network domain. Пользователь просит не создавать домены этой конфигурацией и снизить CPU fraction единого контейнера до 10%.

## What Changes

- Удалить из альтернативного манифеста секции `network.domains` и `network.routes`.
- Изменить `cpuFraction` с 100 на 10; сохранить `cpu: 1` и `memory: 768MiB`.
- Не применять изменённый манифест и не удалять уже существующие домены/routes.

## Capabilities

### New Capabilities

Нет.

### Modified Capabilities

Нет: корректируется желаемая конфигурация ресурсов и сетевых ресурсов, без реализации нового поведения приложения.

## Impact

- `dockhost/pelican-single-container.yaml`.
- Ресурсы проекта `pelican` на Dockhost не изменяются в рамках этой задачи.