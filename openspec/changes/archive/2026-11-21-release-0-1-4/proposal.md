## Why

Релиз 0.1.3 предшествует принятым изменениям логотипа и мобильного меню. Для их развёртывания нужен новый версионный образ.

## What Changes

- Повысить каноническую версию Pelican All-in-One до 0.1.4.
- После подтверждения опубликовать образ 0.1.4 и обновить тег `latest`.
- Закрепить опубликованный образ в манифесте Dockhost после сверки платформы, digest и метаданных версии.

## Capabilities

### Modified Capabilities

- `dockhost-single-container-runtime`: Сверка образа перед обновлением production-пина.

## Impact

- `pelican-container.version`, `dockerhub-images.md`, `dockhost/pelican.yaml`.
