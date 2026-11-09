# Подтверждённые образы Pelican в Docker Hub

Последняя проверка: 2026-11-08.

Теги ниже подтверждены успешной командой `docker manifest inspect` через Docker CLI. Это фиксирует наличие указанных тегов на момент проверки; документ не является полным перечнем всех тегов репозиториев.

| Сервис | Docker Hub image | Подтверждённая версия |
|---|---|---|
| Users | `kot074/pelican-users` | `0.0.3` |
| VectorMySQLProxy | `kot074/pelican-vector-mysql-proxy` | `0.2.4` |
| VectorFTPProxy | `kot074/pelican-vector-ftp-proxy` | `0.0.1` |
| UI | `kot074/pelican-ui` | `0.4.1` |
| Pelican All-in-One (production на Dockhost) | `kot074/pelican-all-in-one` | `0.1.2` |

Для перечисленных сервисов также проверялся тег `latest`; это историческая проверка на 2026-10-19. Образ EventEditor будет добавлен в реестр только после подтверждённой публикации в Docker Hub; локальная/test сборка не является подтверждением Docker Hub.

Теги `0.1.0` и `latest` образа `kot074/pelican-all-in-one` опубликованы и проверены через Docker CLI 2026-11-03. Оба указывают на linux/amd64 image digest `sha256:974d157d77e0529458fe1aaba61124d90d0663ecfef7758c1c752d903adbc603`. Это экспериментальный объединённый runtime, а не SemVer-версия отдельного сервиса.

После исправления default Nginx site опубликованы теги `0.1.1` и `latest` образа `kot074/pelican-all-in-one`, проверенные через Docker CLI 2026-11-03. Оба указывают на linux/amd64 image digest `sha256:916cae8c955ce473d194c84d139dde6cd5346fd9ae6f3546221d99799ea13712`.

Теги `kot074/pelican-all-in-one:0.1.2` и `kot074/pelican-all-in-one:latest` опубликованы и проверены через Docker CLI 2026-11-08. Оба указывают на OCI index `sha256:9e59017d0cb8d6df63870879ed521a02288cff49e7e2113d4cfcd63f448004d7`. Манифест `linux/amd64` имеет digest `sha256:97a0fc7ee628bab5fa5860aeb1ccb4a485da5f80ef54a0846d5697291c8d48bc`.

## Использование

- Перед планированием публикации сверяй текущую версию сервиса с этим файлом.
- Если версия не повышена относительно базовой версии Git и соответствующий образ с такой версией уже указан здесь, не публикуй его повторно.
- При повышении версии или отсутствии записи применяй критерии и процедуру из `skills/dockerhub-publish-skill.md`.
- После подтверждённого успешного push обнови версию и дату проверки в этом файле.
- Не считай отсутствие записи доказательством отсутствия репозитория в Docker Hub: проверь registry по процедуре навыка, если это влияет на решение о публикации.

## Сборка единого образа для выпуска

После согласования плана публикации передай согласованную SemVer-версию в `PELICAN_CONTAINER_VERSION` и используй то же значение в теге образа. Dockerfile запишет версию в метаданные для страницы мониторинга.

```powershell
$releaseVersion = '<согласованная версия>'
docker build --platform linux/amd64 --file Dockerfile.test-single --build-arg "PELICAN_CONTAINER_VERSION=$releaseVersion" --tag "kot074/pelican-all-in-one:$releaseVersion" .
```
