## ADDED Requirements

### Requirement: Correlate backend logs across HTTP requests

Users, Proxy, EventEditor, Consumers и Conferences MUST выводить W3C Trace ID как `TraceId=<id>` в записях, созданных в контексте обработки HTTP-запроса. Внутренние HTTP-вызовы MUST передавать контекст трассировки через `traceparent`.

#### Scenario: An independent request enters Pelican

- **WHEN** сервис получает запрос без действительного контекста трассировки
- **THEN** записи обработки содержат новый Trace ID

#### Scenario: A request calls another service

- **WHEN** сервис во время обработки запроса вызывает другой сервис по HTTP
- **THEN** записи обоих сервисов содержат один и тот же Trace ID, включая записи об ошибках и отклонённых запросах
