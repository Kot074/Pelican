## ADDED Requirements

### Requirement: Использовать подтверждённый образ выпуска 0.54.1 на Dockhost

При развёртывании Pelican 0.54.1 production-манифест MUST использовать проверенный образ `kot074/pelican-all-in-one:0.54.1`.

#### Scenario: Подготовлен выпуск 0.54.1

- **WHEN** опубликованный образ 0.54.1 подтверждён для linux/amd64
- **THEN** production-манифест закрепляет тег 0.54.1 для сервиса pelican-all-in-one
