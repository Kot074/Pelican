## Why

Сборка Pelican.Proxy сообщает об уязвимой транзитивной зависимости PKCS и об отсутствии запрошенной версии провайдера MySQL.

## What Changes

- Использовать исправленную версию System.Security.Cryptography.Pkcs.
- Явно указать опубликованную версию MySql.EntityFrameworkCore, уже выбираемую при восстановлении.

## Capabilities

### Modified Capabilities

- `proxy-consolidation`: безопасные и доступные зависимости Proxy.

## Impact

Зависимости Pelican.Proxy и сборка единого контейнера.
