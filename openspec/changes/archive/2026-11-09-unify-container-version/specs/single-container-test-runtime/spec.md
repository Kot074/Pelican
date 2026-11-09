## MODIFIED Requirements

### Requirement: Single-container runtime is the standard test target

Стандартный тестовый деплой Pelican MUST использовать single-container Compose, изолированные тестовые ресурсы и локальный образ `test-*:SemVer`, собранный из актуальных исходников. Семантическая версия тестового тега и аргумент сборки MUST браться из `pelican-container.version`. UI MUST быть доступен по документированному тестовому URL.

#### Scenario: Test deployment builds the current source

- **WHEN** выполняется тестовый деплой
- **THEN** Compose собирает локальный единый образ с тестовым префиксом и SemVer из канонического файла, затем запускает его без загрузки или повторной сборки на этапе `up`
