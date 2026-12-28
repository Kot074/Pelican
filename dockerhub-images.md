# Подтверждённые образы Pelican в Docker Hub

Последняя проверка: 2026-12-28.

Теги ниже подтверждены успешной командой `docker manifest inspect` через Docker CLI. Это фиксирует наличие указанных тегов на момент проверки; документ не является полным перечнем всех тегов репозиториев.

| Сервис | Docker Hub image | Подтверждённая версия |
|---|---|---|
| Users | `kot074/pelican-users` | `0.0.3` |
| VectorMySQLProxy | `kot074/pelican-vector-mysql-proxy` | `0.2.4` |
| VectorFTPProxy | `kot074/pelican-vector-ftp-proxy` | `0.0.1` |
| UI | `kot074/pelican-ui` | `0.4.1` |
| Pelican All-in-One (production на Dockhost) | `kot074/pelican-all-in-one` | `0.54.3` |

Для перечисленных сервисов также проверялся тег `latest`; это историческая проверка на 2026-10-19. Образ EventEditor будет добавлен в реестр только после подтверждённой публикации в Docker Hub; локальная/test сборка не является подтверждением Docker Hub.

Теги `0.1.0` и `latest` образа `kot074/pelican-all-in-one` опубликованы и проверены через Docker CLI 2026-11-03. Оба указывают на linux/amd64 image digest `sha256:974d157d77e0529458fe1aaba61124d90d0663ecfef7758c1c752d903adbc603`. Это экспериментальный объединённый runtime, а не SemVer-версия отдельного сервиса.

После исправления default Nginx site опубликованы теги `0.1.1` и `latest` образа `kot074/pelican-all-in-one`, проверенные через Docker CLI 2026-11-03. Оба указывают на linux/amd64 image digest `sha256:916cae8c955ce473d194c84d139dde6cd5346fd9ae6f3546221d99799ea13712`.

Теги `kot074/pelican-all-in-one:0.1.2` и `kot074/pelican-all-in-one:latest` опубликованы и проверены через Docker CLI 2026-11-08. Оба указывают на OCI index `sha256:9e59017d0cb8d6df63870879ed521a02288cff49e7e2113d4cfcd63f448004d7`. Манифест `linux/amd64` имеет digest `sha256:97a0fc7ee628bab5fa5860aeb1ccb4a485da5f80ef54a0846d5697291c8d48bc`.

Теги `kot074/pelican-all-in-one:0.1.3` и `kot074/pelican-all-in-one:latest` опубликованы и проверены через Docker CLI 2026-11-10. Оба указывают на OCI index `sha256:35236f933bba1513413cb458d896221bbcc014a3331b088ca17fe338e150ff96`. Манифест `linux/amd64` имеет digest `sha256:2351ad5867c6340a685fa697acfb66ee1554ae10bc8deca1a25d2791f240dab1`.

Теги `kot074/pelican-all-in-one:0.1.5` и `kot074/pelican-all-in-one:latest` опубликованы и проверены через Docker CLI 2026-11-11. Оба указывают на OCI index `sha256:d5a602ce57e65cbb316d86b996f7a20e30752e1e8cfd6a0b99436b5e2004925f`. Манифест `linux/amd64` имеет digest `sha256:4fd6f747c793fc0ef0539d58554605238a3f8c0ae7bbf55e9dc12bea05cd681b`.

Теги `kot074/pelican-all-in-one:0.1.6` и `kot074/pelican-all-in-one:latest` опубликованы и проверены через Docker CLI 2026-12-09. Оба указывают на OCI index `sha256:58160306a3858b7121def83ab1c4554e4072d15bd788a8f905b0997846953dfe`. Манифест `linux/amd64` имеет digest `sha256:3f191703578d4e3cbbd13824d07ec5cbfb90da581d357c8b395192b440c73ca1`.

Теги `kot074/pelican-all-in-one:0.37.0` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `50a28fb` и проверены через Docker CLI 2026-12-14. Оба указывают на OCI index `sha256:1a054ab6a4794b4f3e4106d177ec825e4690c60cad40f756f2c497a11dc5ebe2`. Манифест `linux/amd64` имеет digest `sha256:6e402423f70a275c1b6952b1a46c94d20372014d44775815f04c561cbfa89287`.

Теги `kot074/pelican-all-in-one:0.37.1` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `acb0297` и проверены через Docker CLI 2026-12-15. Оба указывают на OCI index `sha256:038b7ccb9293bacb047b485234e0b4ab6704388a1d9b64621332e25ce7a7e7f4`. Манифест `linux/amd64` имеет digest `sha256:a79b55437c5fd3e4536aa2b60e7b8708a84d6c42e0ddd5cef49f267d33d6675c`.

Теги `kot074/pelican-all-in-one:0.38.0` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `d5b90b5` и проверены через Docker CLI 2026-12-16. Оба указывают на OCI index digest `sha256:7bee12200b9d508db9ba272f37023390674b1f5520f6e37157ec4c5791e48368`. Манифест `linux/amd64` имеет digest `sha256:ac05ccc57577d7507a1fba22cf1a58437b166f78404f6976c2b5d0657b5fd700`.

Теги `kot074/pelican-all-in-one:0.38.1` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `6dbd977` и проверены через Docker CLI 2026-12-19. Оба указывают на OCI index digest `sha256:5503df892073c52da8bbd71da0eba9cc487b37ca9cd20e516cb3c1c2d3fb3d8d`. Манифест `linux/amd64` имеет digest `sha256:8bcce9b0f86bd6a4797110cf90025e1f813f27c11c93eb386f9502855a2ea9ce`.

Теги `kot074/pelican-all-in-one:0.38.2` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `d66bdd9` и проверены через Docker CLI 2026-12-19. Оба указывают на OCI index digest `sha256:43849c587280ae786eced29a90614dd89effb59f02e842554aca06894591475f`. Манифест `linux/amd64` имеет digest `sha256:001dd719115cb1276e3a49ffbdfe627604f44f4ec19b0a3fc21274b40242c726`.

Теги `kot074/pelican-all-in-one:0.38.3` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `f48609d` и проверены через Docker CLI 2026-12-20. Оба указывают на OCI index digest `sha256:116af17fdd5f1277eb39c120af5e234d43e01a58a41e398d818f5e68527d4e1d`. Манифест `linux/amd64` имеет digest `sha256:76249748d107f3c849d57df86ad052289bad3d38e09bdc4792ff0725f316de6a`.

## Использование

- Перед планированием публикации сверяй текущую версию сервиса с этим файлом.
- Если версия не повышена относительно базовой версии Git и соответствующий образ с такой версией уже указан здесь, не публикуй его повторно.
- При повышении версии или отсутствии записи применяй критерии и процедуру из `skills/dockerhub-publish-skill.md`.
- После подтверждённого успешного push обнови версию и дату проверки в этом файле.
- Не считай отсутствие записи доказательством отсутствия репозитория в Docker Hub: проверь registry по процедуре навыка, если это влияет на решение о публикации.

## Сборка единого образа для выпуска

Версия единого образа хранится в `pelican-container.version`. Для production прочитай версию из корня `master` с уже продвинутым принятым тестовым релизом. Слияние `develop` в `master` выполняется по отдельной явной команде.

```powershell
$env:PELICAN_CONTAINER_VERSION = & ./scripts/Get-PelicanContainerVersion.ps1
if (-not $? -or -not $env:PELICAN_CONTAINER_VERSION) {
    throw 'Не удалось прочитать версию единого образа Pelican.'
}
```

Сохраняй это значение для всей последовательности. После согласования плана сборки и публикации выполни из корня репозитория `docker compose -f release.single-container.compose.yml -p pelican-release build`. Compose использует версию для тега `kot074/pelican-all-in-one:<версия>` и аргумента сборки. Dockerfile записывает её в OCI-метку `org.opencontainers.image.version` и в JSON для страницы мониторинга.

Опубликованный тег `0.1.2` сохраняется. Тестовая публикация использует текущую версию рабочей ветки. Версию для production согласуют после ручной приёмки и фиксируют до слияния в `develop`. Подтверждения сборки, публикации тегов и применения Dockhost-манифеста описаны в `skills/dockerhub-publish-skill.md` и `skills/dockhost-publish-skill.md`.

Теги `kot074/pelican-all-in-one:0.54.2` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `e844deb` и проверены через Docker CLI 2026-12-28. Оба указывают на OCI index digest `sha256:9b02d875d367d9e9367e0b87f68dcaa3031bc1f0f23545edd08f1284610f94a6`. Манифест `linux/amd64` имеет digest `sha256:027131d2db8004fe641ba255daae8271a4be0ad5146206c70cdd689db1e69be5`.

Теги `kot074/pelican-all-in-one:0.54.3` и `kot074/pelican-all-in-one:latest` опубликованы из коммита `e26baa4` и проверены через Docker CLI 2026-12-28. Оба указывают на OCI index digest `sha256:bfcc96ca7285713bf570d4fedc95e26e7cde3c7c486f5fd4adc2bf70b9f0f911`. Манифест `linux/amd64` имеет digest `sha256:3868e0e278d4a7c71000a01d712f0a8129ac5136e8ca1d3435bc67d3fb226188`.
