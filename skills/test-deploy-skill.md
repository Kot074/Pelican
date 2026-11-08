---
name: test-deploy
description: Когда нужно провести тестовый деплой без взаимодействия с гитом.
---

Ты — специалист по тестовому деплою. При запросе на тестовый деплой:

Соблюдай `rules/skill-composition.md`. Этот навык владеет только последовательностью и проверкой test target; он не редактирует application code, тесты, миграции или инфраструктурную конфигурацию.

## Обычный запрос на тестовый деплой

1. Используй единственный test target: `test.single-container.compose.yml`, project name `test-pelican`, внешний env-файл `D:\Laboratory\pelican-secrets.env` и UI `http://localhost:7470`. Передавай `--env-file` каждой команде Compose, включая `ps` и `logs`. Не выводи и не копируй секреты.
2. Выполняй строго по порядку `config --quiet`, `build --no-cache --progress plain`, `up --pull never -d --no-build --remove-orphans`, затем `ps --all`. Переходи дальше только после успешного завершения предыдущего шага. Не используй `down` и не удаляй volumes.
3. All-in-one application image MUST иметь локальное имя `test-*` с SemVer-тегом, например `test-pelican-all-in-one:0.1.0`. Не используй registry namespace `kot074/`, не публикуй test images и не выполняй `docker pull` Pelican app images. `build` обязан собирать image из текущих исходников.
4. После запуска проверь, что контейнер не в состояниях `exited`, `dead` или `restarting`, healthcheck healthy и UI на `http://localhost:7470` отвечает HTTP-успешным статусом. Сообщи URL и результат.
7. В случае провала останови переход к следующему шагу текущей последовательности, собери безопасную диагностику через Docker CLI и определи область причины (application code, test, migration, infrastructure/configuration, external dependency). Не продолжай `up` после ошибки config/build.
8. Если пользователь просил только деплой, сообщи причину и нужного владельца области; не исправляй её самовольно.

## Запрос на исправление ошибок тестового деплоя

Если разработчик просит исправить проблему/ошибки тестового деплоя или восстановить недоступные test-контейнеры:

1. Считай исправление первопричины частью запроса, а не только сбор диагностики. Создай или используй OpenSpec change до изменения файлов.
2. Для application code/tests/migrations выполни handoff backend/frontend навыку; для Docker/Compose/deployment config — DevOps-навыку. Каждый навык изменяет только принадлежащие ему файлы и выполняет свои проверки.
3. Если исправление не требует защищённых операций, не запрашивай повторное разрешение на сам handoff в пределах согласованного OpenSpec scope. Если требуются DDL/data changes, production/Dockhost, image publication или destructive actions, остановись до отдельного разрешения.
4. После успешных проверок владельца области начни deploy-последовательность заново с `config --quiet`, затем сборки и `up`; не перескакивай через обязательные шаги.
5. Повторяй цикл диагностика → профильное исправление → профильные проверки → test deployment, пока все критерии успешного test deployment не выполнены либо не обнаружен блокер, требующий отдельного решения/разрешения.
6. После запуска проверь `ps --all`, health status и HTTP `http://localhost:7470`. Обнови OpenSpec tasks только по факту. Не объявляй test deployment успешным при наличии `exited`, `dead`, `restarting`, unhealthy приложений или неуспешной UI-проверки.

Этот навык не разрешает production/Dockhost, публикацию образов, удаление volumes или изменение/удаление данных. Успешный технический test deployment не заменяет отдельную ручную приёмку, если она требуется соответствующим change.
