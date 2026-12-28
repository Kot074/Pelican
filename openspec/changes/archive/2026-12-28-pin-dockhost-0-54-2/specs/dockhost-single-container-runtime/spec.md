## ADDED Requirements

### Requirement: Использовать подтверждённый образ выпуска 0.54.2 на Dockhost

При развёртывании Pelican 0.54.2 production-манифест MUST использовать проверенный образ `kot074/pelican-all-in-one:0.54.2`.

#### Scenario: Подготовлен выпуск 0.54.2

- **WHEN** опубликованный образ 0.54.2 подтверждён для linux/amd64
- **THEN** манифест закрепляет тег 0.54.2 для сервиса pelican-all-in-one
