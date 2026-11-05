# Proposal

## Why

Система хранит данные в двух СУБД: внутренние данные Pelican — в PostgreSQL, а данные сайта — в MySQL, доступной через `Pelican.Proxy`. Отказ от PostgreSQL унифицирует хранение в имеющейся MySQL и сохраняет централизованный доступ к ней через Proxy; собственные таблицы Pelican будут отделены префиксом `pelican_`, не затрагивая таблицы сайта.

## What Changes

- **BREAKING**: прекратить использование PostgreSQL всеми сервисами и перевести принадлежащие Pelican данные на имеющуюся MySQL.
- Все сервисы Pelican MUST выполнять операции с MySQL только через `Pelican.Proxy`; прямые соединения сервисов с MySQL запрещены.
- Таблицы, принадлежащие Pelican, MUST иметь префикс `pelican_`. Существующие таблицы сайта и их имена/схема не переименовываются и не изменяются этим требованием.
- Расширить контракт Proxy необходимыми операциями для работы сервисов с данными Pelican, не нарушая существующие операции сайта.
- Не переносить PostgreSQL-данные в MySQL в рамках этого change. До переключения сохранить EventEditor `FileNames` в отдельный CSV-архив; остальные старые данные остаются только в PostgreSQL и не импортируются.
- EventEditor Events/Sections/Categories уже используют существующие Proxy/Joomla API и сохраняют этот контракт; PostgreSQL используется только для `FileNames`.
- Удалить PostgreSQL из прикладной и deployment-конфигурации после подтверждения миграции всех потребителей.

## Capabilities

### New Capabilities

- `application-data-storage`: общая СУБД приложения, доступ через Proxy, владение таблицами и миграция данных.
- `proxy-consolidation`: единая точка доступа к MySQL и FTP, расширенная операциями с данными Pelican.

### Modified Capabilities

- `event-editor`: убрать требование сохранять PostgreSQL-хранилище и установить использование MySQL через Proxy.

Proxy Pelican storage API, его авторизация, атомарные операции и тесты являются частью capability `proxy-consolidation` этого change; отдельный активный change для этого backend-среза не используется.

## Impact

- Сервисы `Pelican.Users` и `Pelican.EventEditor`, `Pelican.Proxy`, их API и потребители.
- EF Core providers, модели, миграции и тесты сервисов.
- Docker Compose, Dockhost и иные runtime/deployment-конфигурации, PostgreSQL-сервис, volumes и секреты подключения.
- Схема имеющейся MySQL и процесс миграции. Изменения ограничены таблицами Pelican с префиксом `pelican_`; таблицы сайта остаются под существующим владением и именами.