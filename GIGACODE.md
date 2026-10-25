# Pelican — Руководство для AI-агента

## Структура проекта

```
Pelican/
├── PROJECT.md          # Основная документация проекта
├── STYLES.md           # Стили UI
├── rules/              # Правила разработки
│   ├── files-rules.md  # Правила доступа к файлам
│   └── frontend-rules.md # Правила фронтенда
├── skills/             # Навыки AI
│   ├── backend-skill.md
│   ├── frontend-skill.md
│   ├── stage-deploy-skill.md
│   └── test-deploy-skill.md
├── docs/               # Документация (API, спецификации)
│   ├── Banners_API.md
│   ├── Events_API.md
│   ├── Users_API.md
│   ├── VectorFTPProxy_API.md
│   └── VectorMySQLProxy_API.md
├── openspec/           # Принятые спеки, активные изменения и архив
│   ├── specs/
│   └── changes/
├── docker-compose.yml  # Production окружение
└── test.docker.compose.yml  # Test окружение
```

## Запуск окружений

```cmd
# Production (http://localhost:7474); only run with explicit production approval
docker compose -p pelican -f docker-compose.yml config --quiet
docker compose -p pelican -f docker-compose.yml build --progress plain
docker compose -p pelican -f docker-compose.yml up -d --no-build --remove-orphans
docker compose -p pelican -f docker-compose.yml ps --all

# Test: выполнить команды строго по порядку; следующий шаг — только после успешного предыдущего
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.docker.compose.yml config --quiet
cd /d D:\Laboratory\HomeProjects\Pelican
docker compose --env-file D:\Laboratory\pelican-secrets.env --progress plain -p test-pelican -f test.docker.compose.yml build --no-cache
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.docker.compose.yml up --pull never -d --no-build --remove-orphans
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.docker.compose.yml ps --all

# Stage: use local-only stage image tags; never pull or push Pelican app images
docker compose --env-file D:\Laboratory\pelican-secrets.env -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml config --quiet
docker compose --env-file D:\Laboratory\pelican-secrets.env --progress plain -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml build --no-cache
docker compose --env-file D:\Laboratory\pelican-secrets.env -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml up --pull never -d --no-build --remove-orphans
docker compose --env-file D:\Laboratory\pelican-secrets.env -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml ps --all
```

На Windows запускайте Compose из корня репозитория с заглавной буквой диска в пути (`D:\...`). Buildx `v0.37.2` строго сопоставляет файловые пути при проверке `fs.read`; если буква диска в текущем каталоге и в абсолютном пути Dockerfile имеет разный регистр, сборка Bake падает с `additional privileges requested`. Для другого диска используйте его заглавную букву в `cd /d`.

Все окружения запускаются напрямую через Docker Compose. Для каждого окружения команды следует выполнять последовательно, переходя дальше только после успешного завершения предыдущей. Test и stage используют внешний файл переменных `D:\Laboratory\pelican-secrets.env`, который передаётся каждой команде через `--env-file`; значения файла нельзя выводить в логи или ответы. Test обновляет только проект `test-pelican`, stage — только `stage-pelican`, production — только `pelican`; команда `down` не используется и volumes не удаляются. Test, stage и production используют раздельные project names, networks и volumes. Test app images имеют префикс `test-`; test и stage используют SemVer-теги (без специальных тегов `local`/`stage-local`), stage app images не имеют namespace `kot074/`, production сохраняет опубликованные `kot074/...` ссылки. Test и stage образы не публикуются в Docker Hub.

Для диагностики используйте соответствующие команды `ps --all` и `logs --tail 100` ниже.

При ручной диагностике используйте соответствующую пару команд:

```cmd
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.docker.compose.yml ps --all
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.docker.compose.yml logs --tail 100
docker compose -p pelican -f docker-compose.yml ps --all
docker compose -p pelican -f docker-compose.yml logs --tail 100
```

Успешный деплой означает, что конфигурация валидна, контейнеры не находятся в состояниях `exited`, `dead` или `restarting`, а URL UI отвечает HTTP-успешным статусом (`http://localhost:7470` для test, `http://localhost:7474` для prod). Для повторного запуска повторите команды Compose выбранного окружения по порядку; не удаляйте volumes вручную.

## Правила разработки

- OpenSpec — процесс для всех новых изменений: читай `openspec/AGENTS.md`, создавай change в `openspec/changes/` и поддерживай принятые спецификации в `openspec/specs/`.
- Архив прежних задач находится в `openspec/changes/archive/legacy-tasks/`; новые изменения ведутся только через OpenSpec.
- Документация: `docs/`
- Правила: `rules/`
- Навыки: `skills/`
- Спецификации и изменения: `openspec/specs/`, `openspec/changes/`

## Обязательные правила

### 1. Обновление документации

**Перед любым деплоем** необходимо проверить и обновить документацию в `docs/` если были изменены:
- API-эндпоинты (новые, удалённые, изменённые)
- DTO (новые поля, удалённые поля, изменённые типы)
- Поведение сервисов (изменённая логика)

Проверяемые файлы:
- `docs/Banners_API.md` — API Banners-сервиса
- `docs/Events_API.md` — API Events-сервиса
- `docs/Users_API.md` — API Users-сервиса
- `docs/VectorMySQLProxy_API.md` — API MySQLProxy-сервиса
- `docs/VectorFTPProxy_API.md` — API FTPProxy-сервиса

Если изменения не затрагивают API — документацию обновлять не нужно.

## Стек

- Angular 22 (TypeScript)
- .NET 10 (C#)
- PostgreSQL
- Docker / Docker Compose
- EF Core
