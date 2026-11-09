## MODIFIED Requirements

### Requirement: Expose version metadata from the all-in-one image

Единый контейнер MUST отдавать версию образа как JSON с текущего origin по пути `/pelican-container-version.json` с `Cache-Control: no-store`. Тестовая и релизная сборки MUST брать версию из `pelican-container.version` и использовать её для Docker-тега, аргумента сборки и OCI-метки `org.opencontainers.image.version`. Версия в JSON MUST совпадать со значением метки и тега.

#### Scenario: A versioned test image is built

- **WHEN** тестовый Compose собирает образ из актуальных исходников
- **THEN** SemVer тестового тега, OCI-метка и JSON совпадают с версией из `pelican-container.version`

#### Scenario: The release image is built with a version

- **WHEN** релизная конфигурация собирает единый образ
- **THEN** SemVer релизного тега, OCI-метка и JSON совпадают с версией из `pelican-container.version`

#### Scenario: The version source is missing or invalid

- **WHEN** канонический файл отсутствует или содержит значение, непригодное в качестве SemVer-тега Docker
- **THEN** подготовка тестовой или релизной сборки завершается ошибкой без подстановки запасной версии
