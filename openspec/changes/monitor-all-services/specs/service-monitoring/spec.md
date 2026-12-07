## ADDED Requirements

### Requirement: Monitor all Pelican application components

Страница мониторинга MUST показывать карточки Users, Proxy, EventEditor, Consumers, Conferences и UI. Мониторинг MUST проверять Conferences запросом GET к `/conferencesApi/info` при открытии страницы и при обновлении статусов.

#### Scenario: Conferences responds to the availability check

- **WHEN** администратор открывает мониторинг или обновляет статусы и получает успешный JSON-ответ Conferences
- **THEN** карточка Conferences показывает статус «Онлайн»

#### Scenario: Conferences availability check fails

- **WHEN** проверка Conferences завершается HTTP-ошибкой, сетевой ошибкой или тайм-аутом
- **THEN** карточка Conferences остаётся в списке и показывает статус «Оффлайн»
