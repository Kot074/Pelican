## ADDED Requirements

### Requirement: Display the all-in-one container version in monitoring

На странице мониторинга UI MUST показывать сервисы, статусы и доступные действия с логами. Таблица MUST NOT содержать столбец с версиями отдельных компонентов. Заголовок страницы MUST показывать SemVer образа запущенного единого контейнера, когда контейнер предоставляет эти метаданные.

#### Scenario: The running container provides its version

- **WHEN** администратор открывает мониторинг, а `/pelican-container-version.json` возвращает SemVer образа
- **THEN** заголовок показывает `Мониторинг системы · v<SemVer>`, а таблица содержит столбцы «Сервис», «Статус» и «Логи»

#### Scenario: Version metadata is unavailable

- **WHEN** отдельный UI, старый контейнер или образ без заданной версии не предоставляет корректные метаданные
- **THEN** заголовок показывает `Мониторинг системы`, а статусы и доступные действия с логами продолжают работать

### Requirement: Expose version metadata from the all-in-one image

Единый контейнер, собранный с указанной версией, MUST отдавать эту версию как JSON-метаданные с текущего origin по пути `/pelican-container-version.json`. Ответ MUST содержать `Cache-Control: no-store`. Значение MUST соответствовать SemVer-тегу при сборке test-образа и образа для выпуска.

#### Scenario: A versioned test image is built

- **WHEN** тестовый Compose собирает образ с SemVer-тегом
- **THEN** JSON-метаданные внутри образа содержат ту же версию

#### Scenario: The release image is built with a version

- **WHEN** образ для выпуска собирают с SemVer-тегом и соответствующей версией в `PELICAN_CONTAINER_VERSION`
- **THEN** JSON-метаданные внутри образа содержат заданную версию
