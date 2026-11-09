## 1. Production single runtime

- [x] 1.1 `pelican_devops` обновляет `dockhost/pelican.yaml` до single runtime, сохраняя существующее имя контейнера, параметры ресурсов, привязки переменных проекта и действующий маршрут Dockhost.
- [x] 1.2 `pelican_devops` в `test-single/entrypoint.sh` сохраняет переданное окружение запуска, оставляя `Development` значением по умолчанию.
- [x] 1.3 `pelican_devops` в `Dockerfile.test-single.dockerignore` исключает локальные `bin` и `obj` из контекста сборки.
- [x] 1.4 `pelican_devops` фиксирует в `dockhost/pelican.yaml` подтверждённый SemVer-тег нового single-образа после его публикации. Задача зависит от согласованной публикации образа.
- [x] 1.5 `pelican_devops` вносит `0.1.2` и `latest` в `dockerhub-images.md` после подтверждения обоих опубликованных тегов.
