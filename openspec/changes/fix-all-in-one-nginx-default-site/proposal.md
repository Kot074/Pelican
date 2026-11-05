# Proposal

## Why

На Dockhost опубликованный all-in-one контейнер отвечает стандартной страницей `Welcome to nginx!` вместо Pelican UI: установленный Debian Nginx site остаётся включён и обрабатывает запросы к домену. Нужно направить запросы на встроенный UI gateway.

## What Changes

- Отключить стандартный Nginx site в runtime image, оставив Pelican gateway единственным HTTP site на порту 80.
- Проверить локально UI и существующие API-префиксы в исправленном контейнере.
- После согласования уникальных тегов опубликовать исправленный image и обновить Dockhost на него.

## Capabilities

### New Capabilities

- `dockhost-single-container-runtime`: закрепить, что единый runtime отдаёт Pelican UI на корневом маршруте.

### Modified Capabilities

Нет: capability пока находится в активном изменении и ещё не существует в основных спецификациях.

## Impact

- `Dockerfile.test-single` и связанная Nginx-конфигурация.
- Docker Hub image `kot074/pelican-all-in-one` и альтернативный Dockhost manifest.
- Текущий Dockhost container и публичный route обновляются только после сборки, локальной проверки и согласования точных тегов.