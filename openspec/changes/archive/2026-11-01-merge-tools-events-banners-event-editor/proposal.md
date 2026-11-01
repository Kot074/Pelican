# Proposal

## Why

Функциональность редактирования мероприятий, афиш и инструментов распределена между `Pelican.Events`, `Pelican.Banners` и `Pelican.Tools`, что усложняет поддержку, маршрутизацию UI и взаимодействие сервисов. Объединение в `Pelican.EventEditor` создаст единый backend и единый внешний API, сохранив действующие пользовательские сценарии и подключения к существующим хранилищам.

## What Changes

- Создать `Pelican.EventEditor` на основе функциональности Events, Banners и Tools; сохранить их API-операции, DTO, авторизацию, файловые сценарии, мониторинг и обработку ошибок.
- **BREAKING** Перевести UI и все внутренние потребители со старых адресов и сервисных имён на единый префикс `/eventEditorApi/` и сервис `pelican-event-editor:7406`. Старые `/toolsApi/`, `/eventsApi/`, `/bannersApi/` алиасами не поддерживаются.
- Обновить nginx, Compose для test/production/stage и Dockhost-конфигурацию так, чтобы разворачивался только EventEditor вместо трёх старых сервисов.
- Удалить исходные проекты и поддерживающие артефакты устаревших сервисов после проверки переноса и отсутствия ссылок; их история остаётся в Git.
- Проанализировать дельту SemVer EventEditor; по итоговому решению разработчика сохранить версию `0.1.0` во всех метаданных и image tags. Повышение версии не входит в этот change.
- Собрать, проверить и выполнить test deployment по принятой процедуре; результаты и известные ограничения записать в change.

## Capabilities

### New Capabilities

- `event-editor` — единый API и поведение сервиса EventEditor для управления мероприятиями, афишами и существующими инструментами.

### Modified Capabilities

Нет.

## Impact

- Backend-проекты `Pelican.Events`, `Pelican.Banners`, `Pelican.Tools` и новый `Pelican.EventEditor`.
- Потребители UI и сервисы, API-конфигурация Angular, monitoring, nginx-маршруты.
- `docker-compose.yml`, `test.docker.compose.yml`, `stage.compose.override.yml`, `dockhost/pelican.yaml`, Dockerfiles и конфигурация ресурсов/переменных.
- API-документация Events/Banners/Tools и реестр Docker-образов.
- Версия объединённого сервиса, OpenSpec-артефакты и test deployment.
- Существующая БД `Pelican_Events`/EF migrations и MySQL/FTP через `Pelican.Proxy` сохраняются; перенос данных или изменение схемы не предполагаются этим планом.