## Why

Сотрудникам Pelican нужен единый интерфейс для ведения карточек клиентов и поиска по контактным и адресным данным.

## What Changes

- Добавить сервис Consumers с CRUD, поиском, публичным Info и защищённой выгрузкой логов.
- Добавить в Proxy операции хранения клиентов и телефонов в существующей MySQL.
- Добавить в UI страницу управления клиентами и подключить Consumers к тестовой и production-конфигурациям.
- Перенос исторических записей из SQL Server предусмотрен отдельным change import-legacy-consumers.

## Capabilities

### New Capabilities

- `consumer-management`: хранение, поиск и редактирование карточек клиентов через API и UI.

### Modified Capabilities

## Impact

Pelican.Consumers, Pelican.Proxy, Pelican.Users (проверка JWT), Pelican.UI, существующая MySQL, маршрутизация UI и манифесты окружений.