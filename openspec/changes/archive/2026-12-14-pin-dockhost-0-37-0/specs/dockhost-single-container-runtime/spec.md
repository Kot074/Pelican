## ADDED Requirements

### Requirement: Использовать подтверждённый образ выпуска 0.37.0 на Dockhost

При развёртывании Pelican 0.37.0 манифест Dockhost MUST использовать `kot074/pelican-all-in-one:0.37.0`.

#### Scenario: Подготовлен выпуск 0.37.0

- **WHEN** опубликованный образ 0.37.0 подтверждён для linux/amd64
- **THEN** манифест закрепляет тег 0.37.0 для сервиса pelican-all-in-one
