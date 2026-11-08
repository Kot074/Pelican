# Pelican — руководство для AI-агента

## Активные окружения

В проекте два target-а. Тестовый запускается в одном контейнере через `test.single-container.compose.yml`. Production разворачивается на Dockhost через `dockhost/pelican.yaml`.

## Тестовый single-container

Все Compose-команды выполняйте последовательно из корня репозитория. Используйте внешний файл `D:\Laboratory\pelican-secrets.env`, не выводите его содержимое и передавайте `--env-file` каждой команде.

```cmd
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.single-container.compose.yml config --quiet
docker compose --env-file D:\Laboratory\pelican-secrets.env --progress plain -p test-pelican -f test.single-container.compose.yml build --no-cache
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.single-container.compose.yml up --pull never -d --no-build --remove-orphans
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.single-container.compose.yml ps --all
```

Test image должен быть локальным `test-*:SemVer`, собранным из текущих исходников. Не загружайте и не публикуйте Pelican test images. Не используйте `down` и не удаляйте volumes. Успешный запуск требует, чтобы контейнер был healthy и UI отвечал HTTP 2xx на `http://localhost:7470`.

Для диагностики используйте только соответствующие команды с тем же Compose-файлом и env-файлом:

```cmd
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.single-container.compose.yml ps --all
docker compose --env-file D:\Laboratory\pelican-secrets.env -p test-pelican -f test.single-container.compose.yml logs --tail 100
```

## Production на Dockhost

Production target задаётся `dockhost/pelican.yaml`. Для подготовки и проверки следуйте `skills/dockhost-publish-skill.md` и используйте только официальный `dockhost` CLI и Docker CLI согласно правилам. Применяйте production-манифест только после явной команды пользователя на production deploy или публикацию на Dockhost. Не выводите секреты и не удаляйте production-ресурсы или данные.

## Правила разработки

- Оформляйте изменения через OpenSpec согласно `openspec/AGENTS.md`.
- API-документация находится в `docs/`, правила — в `rules/`, навыки — в `skills/`.
- Историю старых процессов сохраняйте в архиве. Не используйте stage и прежнюю multi-container test схему как активные target-ы.
