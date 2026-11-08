# Tasks

## 1. Спецификация и конфигурация

- [x] 1.1 Описать альтернативный без-volume runtime и ограничения публикации/apply в OpenSpec; `openspec validate dockhost-single-container --strict` завершился успешно.
- [x] 1.2 Создать альтернативный Dockhost YAML с одним контейнером, loopback API и секретами-ссылками; проверка подтвердила один контейнер, UI route, отсутствие volume/mount keys и inline-секретов.

## 2. Внешняя готовность

- [x] 2.1 Опубликовать и подтвердить `kot074/pelican-all-in-one:0.1.0` по отдельному разрешению; тег проверен через `docker manifest inspect` после успешной публикации.
- [x] 2.2 Проверить существующие Dockhost ресурсы и лимиты перед согласованием применения; `dockhost project limits pelican` и `dockhost container list --project pelican` выполнены без вывода секретов; текущие 8 контейнеров имеют статус `ready`.
- [x] 2.3 Применить альтернативный манифест после подтверждения image tag, переменных (проверялись только имена) и ресурсов; `dockhost compose apply` завершился успешно, новый контейнер и маршрут ready, UI ответил HTTP 200.