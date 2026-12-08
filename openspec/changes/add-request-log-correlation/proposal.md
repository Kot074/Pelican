## Why

По журналам Pelican нужно восстанавливать ход одного HTTP-запроса, включая обращения к другим сервисам.

## What Changes

- Выводить W3C Trace ID в записях, созданных при обработке HTTP-запроса.
- Использовать штатную передачу контекста через ASP.NET Core и HttpClient.

## Capabilities

### Modified Capabilities

- `service-monitoring`: сквозная корреляция записей в журналах backend-сервисов.

## Impact

Users, Proxy, EventEditor, Consumers и Conferences. Формат вывода Serilog и диагностика запросов.
