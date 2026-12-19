## ADDED Requirements

### Requirement: Выпуск хотфикса генерации PDF на Dockhost

Для выпуска исправления генерации PDF версии 0.38.1 production-манифест MUST указывать на проверенный образ `kot074/pelican-all-in-one:0.38.1`.

#### Scenario: Подготовлен выпуск 0.38.1

- **WHEN** опубликованный образ версии 0.38.1 подтверждён через Docker CLI
- **THEN** манифест закрепляет тег 0.38.1 для production-контейнера Pelican
