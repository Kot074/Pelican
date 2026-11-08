# Proposal

## Why

В Pelican остались отдельные инструкции и конфигурации для нескольких тестовых режимов и stage. Целевая схема пользователя включает тестовый single-container и production на Dockhost.

## What Changes

- Назначить single-container Compose единственным локальным тестовым target и использовать отдельные локальные test images и данные.
- Считать Dockhost единственным production target.
- Вывести stage и прежний многоконтейнерный тестовый target из активных инструкций и конфигураций.
- Согласовать правила, навыки и эксплуатационную документацию с двумя target-ами.

## Capabilities

### Modified Capabilities

- `project-governance` — модель deploy target-ов Pelican.
- `single-container-test-runtime` — штатный тестовый target.

## Impact

Docker Compose, Dockerfile.test-single, Dockhost manifest, инструкции агентов и deploy skills, GIGACODE.md, OpenSpec specs и связанные docs.
