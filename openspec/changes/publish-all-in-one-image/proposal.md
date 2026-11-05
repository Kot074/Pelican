# Proposal

## Why

Локальный экспериментальный all-in-one образ не опубликован, поэтому Dockhost не может его скачать. Перед публикацией необходимо исключить appsettings JSON из build context, затем пересобрать и опубликовать только подтверждённые пользователем теги.

## What Changes

- Исключить `appsettings*.json` Users и Proxy из Docker build context all-in-one образа.
- Пересобрать локальный образ из текущих исходников, проверить состав и отсутствие конфигурационных JSON.
- Опубликовать один образ как `kot074/pelican-all-in-one:0.1.0` и `kot074/pelican-all-in-one:latest` через Docker CLI.
- После успешного push проверить оба конкретных тега и обновить реестр Docker Hub.

## Capabilities

### New Capabilities

Нет.

### Modified Capabilities

Нет: задача меняет процедуру сборки/публикации артефакта, но не контракт поведения сервиса.

## Impact

- `Dockerfile.test-single.dockerignore` и локальный Docker image.
- Docker Hub repository `kot074/pelican-all-in-one` и `dockerhub-images.md`.
- Публикация разрешена пользователем только для тегов `0.1.0` и `latest`.