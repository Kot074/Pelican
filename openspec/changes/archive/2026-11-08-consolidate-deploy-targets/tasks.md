## 1. Перевод тестового target

- [x] 1.1 Обновить single-container Compose и healthcheck как единственный тестовый target.
- [x] 1.2 Обновить test-deploy skill на single-container project, порт и secret env workflow.

## 2. Удаление прежних target-ов

- [x] 2.1 Вывести multi-container test Compose и stage override из активной схемы.
- [x] 2.2 Удалить stage-only skill из активных инструкций и обновить ссылки на два target-а.

## 3. Production на Dockhost

- [x] 3.1 Согласовать активные production-инструкции и Dockhost skill как единственный production target.

## 4. Проверка

- [x] 4.1 Проверить корректность запуска single-container test deployment по разрешённой процедуре.

## Итог проверки

- 2026-11-08: Compose config и сборка `test-pelican-all-in-one:0.1.0` прошли; контейнер `test-pelican-pelican-all-in-one-1` — healthy, UI на `http://localhost:7470` ответил HTTP 200.
- Проверка выполнена только для тестового target. Production Dockhost не применялся.
