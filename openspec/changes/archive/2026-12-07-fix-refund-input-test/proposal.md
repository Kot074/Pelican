## Why

Сценарий проверки лимита возврата использует устаревшие входные данные и не компилируется после переноса номера на сервер.

## What Changes

- Обновить входные данные и SQLite-фикстуру существующего теста под автоматическое назначение номера.

## Impact

- Affected code: Pelican.Proxy.Tests
- Existing capability: conference-management
