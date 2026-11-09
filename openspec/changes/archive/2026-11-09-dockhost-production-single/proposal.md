## Why

Production на Dockhost уже обслуживает Pelican единым контейнером, но основной манифест в репозитории описывает раздельные контейнеры и PostgreSQL. Кроме того, общий entrypoint задаёт окружение `Development` даже при переданном `Production`.

## What Changes

- `dockhost/pelican.yaml` описывает единый контейнер Pelican. Публичный маршрут проекта продолжает обслуживать UI через его Nginx.
- Прикладные данные по-прежнему обслуживаются Proxy через внешнюю MySQL, файлы сайта доступны через внешний FTP.
- Общий entrypoint сохраняет переданное окружение, а контекст сборки исключает локальные `bin` и `obj`.

## Capabilities

### Modified Capabilities

- `dockhost-single-container-runtime` — единый контейнер становится основным production runtime на Dockhost и учитывает заданное окружение.

## Impact

- DevOps отвечает за production-манифест, entrypoint общего образа, Docker ignore для его контекста и реестр подтверждённых Docker-образов.
- Публикация образа и применение production-манифеста выполняются по действующим процедурам релиза.
