# Tasks

## 1. Восстановить загрузку логов в UI

- [x] 1.1 Показывать controls даты/скачивания для онлайн Users, Pelican.Proxy и Pelican.EventEditor.
- [x] 1.2 Разрешить общий обработчик для этих сервисов, сохранив префиксы, Bearer JWT при наличии и имя файла из ответа с fallback.
- [x] 1.3 Проверить Angular production build и соответствие diff границам change; backend/configuration не менять.

## Проверка и test deployment (2026-10-31)

`openspec validate monitoring-service-log-downloads --strict` и `git diff --check` прошли. Локальный `npm run build` и production Angular build в Docker завершились успешно; Angular сообщил существующие bundle/CSS budget warnings. Test Compose `config --quiet` прошёл. `build --no-cache` успешно собрал все четыре приложения с локальными тегами `test-pelican-users:0.0.3`, `test-pelican-proxy:0.0.1`, `test-pelican-event-editor:0.1.0` и `test-pelican-ui:0.4.2`; Docker Hub публикации не было. `up --pull never -d --no-build --remove-orphans` выполнен для проекта `test-pelican`. `ps --all` подтвердил, что все приложения работают, Proxy/EventEditor/UI healthy, Users запущен без healthcheck; PostgreSQL healthy. UI `http://localhost:7470` вернул HTTP 200. Существующий volume `test-pelican_pelican-db-data` с несовпадающим Compose label оставлен без изменений. Изменения backend, Compose и nginx в этой задаче не вносились.