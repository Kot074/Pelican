## MODIFIED Requirements

### Requirement: Предоставлять UI и backend Pelican одним контейнером

Основной production-манифест `dockhost/pelican.yaml` MUST обслуживать UI, Users, Proxy и EventEditor одним Pelican app-container с закреплённым SemVer-тегом. Развёртывание MUST сохранять действующие публичные HTTP-префиксы и отдавать Pelican UI для корневого HTTP-маршрута вместо страницы приветствия базового Nginx.

#### Scenario: Запросы через публичный UI gateway

- **WHEN** пользователь обращается к UI, Users, MySQL/FTP Proxy или EventEditor через домен проекта
- **THEN** запрос обслуживает соответствующее приложение внутри единого контейнера

#### Scenario: Корневой маршрут открывает Pelican UI

- **WHEN** браузер запрашивает `/` через публичный маршрут Dockhost
- **THEN** ответ содержит Pelican UI и не содержит стандартную страницу `Welcome to nginx!`

### Requirement: Не использовать volumes

Основной production-манифест MUST NOT объявлять или монтировать volumes.

#### Scenario: Создание ресурсов по альтернативному манифесту

- **WHEN** манифест развёрнут в Dockhost-проекте
- **THEN** для этого развёртывания не создаются или монтируются persistent либо ephemeral volumes

### Requirement: Сохранять внешние подключения данных

Единый контейнер MUST получать MySQL через Proxy и обращаться к внешнему FTP. Production-манифест MUST NOT создавать PostgreSQL или задавать параметры подключения к нему.

#### Scenario: Вызов внешней MySQL или FTP операции

- **WHEN** Pelican выполняет операцию с MySQL или FTP
- **THEN** её обрабатывает настроенный Proxy с внешними подключениями

## ADDED Requirements

### Requirement: Сохранять окружение запуска backend

Entrypoint единого контейнера MUST передавать backend-процессам заданный `ASPNETCORE_ENVIRONMENT`. Production-манифест MUST задавать `Production`.

#### Scenario: Единый контейнер запускается на Dockhost

- **WHEN** Dockhost запускает production-контейнер с `ASPNETCORE_ENVIRONMENT=Production`
- **THEN** Users, Proxy и EventEditor запускаются в окружении `Production`

#### Scenario: Тестовый контейнер запускается локально

- **WHEN** тестовый контейнер запускается с `ASPNETCORE_ENVIRONMENT=Development`
- **THEN** Users, Proxy и EventEditor запускаются в окружении `Development`
