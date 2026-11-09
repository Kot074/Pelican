## 1. Сборка единого образа

- [x] 1.1 `pelican_devops` создаёт `pelican-container.version` с `0.1.2` и резолвер `scripts/Get-PelicanContainerVersion.ps1`.
- [x] 1.2 `pelican_devops` связывает `Dockerfile.test-single`, `test.single-container.compose.yml` и `release.single-container.compose.yml` с общим контрактом аргумента версии, JSON и OCI-метки.

## 2. Процедуры окружений

- [x] 2.1 `worker` обновляет `dockerhub-images.md`, `skills/dockerhub-publish-skill.md`, `skills/dockhost-publish-skill.md` и `skills/test-deploy-skill.md` по общему контракту сборки и закрепления опубликованного тега.

## 3. Проверка запуска тестового контура

- [x] 3.1 После пунктов 1.1–2.1 `pelican_devops` разворачивает актуальное рабочее дерево и подтверждает корректный запуск тестового single-container по `skills/test-deploy-skill.md`.
