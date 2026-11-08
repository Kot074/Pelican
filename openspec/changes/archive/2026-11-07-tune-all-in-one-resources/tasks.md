# Tasks

## 1. Ресурсы Dockhost

- [x] 1.1 Установить `cpuFraction: 100` при неизменном `cpu: 1`; проверить точный diff манифеста.
- [x] 1.2 Установить лимит памяти `768MiB`; проверить отсутствие изменений вне блока `resources`.
- [x] 1.3 Проверить OpenSpec через `openspec validate tune-all-in-one-resources --strict`; первоначально конфигурацию не применяли.
- [x] 1.4 По отдельной команде пользователя применить манифест через Dockhost CLI; контейнер `pelican-all-in-one` имеет лимит памяти 768 MiB и статус ready, проектный CPU limit 1, маршруты ready, UI отвечает HTTP 200.