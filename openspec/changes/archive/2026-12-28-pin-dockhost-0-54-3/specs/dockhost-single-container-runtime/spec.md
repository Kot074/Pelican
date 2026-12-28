## ADDED Requirements

### Requirement: Использовать подтверждённый образ выпуска 0.54.3 на Dockhost

При развёртывании Pelican 0.54.3 production-манифест MUST использовать проверенный образ `kot074/pelican-all-in-one:0.54.3`.

#### Scenario: Подготовлен выпуск 0.54.3

- **WHEN** опубликованный образ 0.54.3 подтверждён для linux/amd64
- **THEN** манифест закрепляет тег 0.54.3 для сервиса pelican-all-in-one
