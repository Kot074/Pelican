## Why
Редактор не открывает шаблон уведомления о возврате, потому что Pelican.Conferences возвращает 404 для запросов редактора к этому шаблону.

## What Changes
- Добавить маршруты GET и PUT в Pelican.Conferences и передавать их существующим обработчикам Pelican.Proxy.

## Impact
- Спецификация: conference-management.
- Код: маршруты Pelican.Conferences.
