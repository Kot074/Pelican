# Proposal

## Why

В мониторинге кнопка скачивания логов отображается только для `Pelican.EventEditor`, хотя `Pelican.Proxy` и `Users` также предоставляют действующие endpoints получения лог-файлов. Это ограничение UI скрывает уже имеющуюся функциональность.

## What Changes

- Восстановить в UI мониторинга выбор даты и скачивание логов для онлайн-сервисов `Pelican.Proxy` и `Users`.
- Использовать существующие nginx-префиксы и `GET /api/info/logs/{date}` каждого сервиса.
- Сохранить текущие API, серверную авторизацию и поведение сервисов без изменений.
- Сохранить загрузку лога `Pelican.EventEditor`.

## Capabilities

### Modified Capabilities

- `service-monitoring` — доступность скачивания логов в таблице мониторинга для сервисов с поддерживаемым endpoint.

## Impact

- Только UI: `Pelican.UI/src/app/components/monitoring/monitoring.html` и `monitoring.ts`.
- OpenSpec-спецификация и задачи этого change.
- Backend `Pelican.Proxy`, `Pelican.Users` и `Pelican.EventEditor`, их API и конфигурация не изменяются.