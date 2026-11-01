# Design

## Решение

UI использует единый обработчик скачивания для `Users`, `Pelican.Proxy` и `Pelican.EventEditor`. Адрес строится из текущего origin, существующего `SERVICE_PREFIXES` и suffix `/info/logs/{date}`. Запрос остаётся `GET` с текущим Bearer token и blob-ответом.

Показывать выбор даты и кнопку следует только для онлайн-сервисов, для которых поддержка логов явно включена. Backend endpoints уже существуют:

- Users: `/usersApi/info/logs/{date}`; endpoint текущего сервиса анонимен согласно `[AllowAnonymous]` контроллера.
- Pelican.Proxy: `/mysqlApi/info/logs/{date}`; требуется Bearer JWT.
- Pelican.EventEditor: `/eventEditorApi/info/logs/{date}`; требуется Bearer JWT.

UI передаёт Bearer token по прежнему шаблону. Это необходимо Proxy; Users может его игнорировать. Различающиеся форматы серверных имён файлов нормализуются сохранением имени, полученного через `Content-Disposition`, если браузер его предоставляет; fallback — имя с датой. Изменения серверной авторизации и endpoint-ов вне scope.

## Ограничения

- Не менять backend проекты, серверные конфигурации, nginx маршруты, Docker/Compose или версии.
- Не трогать текущий change объединения EventEditor: это независимое восстановление UI мониторинга.
- Скачивание разрешается только для allowlist из трёх сервисов, а не автоматически для любого нового сервиса.