## Why

Сотруднику нужна возможность удалить ошибочно внесённую запись о возврате из реестра.

## What Changes

- Добавить действие «Удалить» для отдельной записи с подтверждением.
- Добавить административный маршрут удаления возврата через Conferences и Proxy.
- Обновлять текущую выборку реестра после удаления.

## Impact

- Affected specs: conference-management
- Affected code: Pelican.UI, Pelican.Conferences, Pelican.Proxy
