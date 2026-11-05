# Design

## Контекст

Штатный test Compose запускает четыре приложения независимо. Пользователь хочет проверить альтернативный эксперимент с одним приложенческим контейнером. Данные MySQL остаются внешней зависимостью, обслуживаемой Proxy.

## Решение

- Создать отдельный корневой Dockerfile и Compose-файл для эксперимента. Image использует имя `test-pelican-all-in-one:<SemVer>`; Compose project, bridge network, log volume и host port отделены от `test-pelican`.
- В контейнер публикуются четыре приложения: Nginx/UI на 80, Users на 7400, Proxy на 7401 и EventEditor на 7406. Nginx направляет API-префиксы на `127.0.0.1` соответствующих backend-портов.
- Лёгкий process supervisor запускает три .NET приложения и Nginx, контролирует дочерние процессы и завершает контейнер при выходе любого обязательного процесса. Health check проверяет каждый HTTP endpoint, а не только Nginx.
- Сервисы собираются из существующих Docker build stages в единый runtime image; test configuration переопределяет `ProxyService:BaseUrl`, `UsersService:BaseUrl`, ASP.NET environment/URLs, сохраняя секреты только через внешний env-file.
- Эксперимент не меняет существующий test Compose, Dockerfiles отдельных приложений, backend/UI source, базы/volumes или production/stage конфигурацию.

## Риски и проверки

- Один контейнер объединяет жизненные циклы процессов и усложняет диагностику; supervisor обязан завершать контейнер при отказе компонента.
- Nginx URI rewrite для существующих префиксов должен сохранить API paths; проверять HTTP endpoints через опубликованный gateway.
- Из-за отсутствия отдельного тестового порта навыком test-deploy проверки выполняются на порт, выделенный для изолированного эксперимента; штатный порт 7470 не переиспользуется.
- Compose `config --quiet` выполняется первым, затем последовательная no-cache сборка и изолированный `up --pull never --no-build`. Не использовать `down`, удаление volumes, pull/push или DB-команды.