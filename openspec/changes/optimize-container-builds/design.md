# Дизайн

## Сборка .NET

Сохранить существующие restore layers (`COPY` solution/project files → `dotnet restore` → `COPY` source), удалить `dotnet build` step и оставить `dotnet publish -c Release -o /app/publish /p:UseAppHost=false`. Это устраняет очевидную повторную компиляцию; выигрыш необходимо измерить на одинаковых builder/cache условиях.

## Измерения

- Снять размер точных итоговых test image tags до и после изменения.
- Сравнить холодную сборку (`--no-cache`) и тёплую сборку отдельно; не смешивать результаты.
- Для RAM/CPU фиксировать Compose project, контейнер, время после старта и нагрузку. `docker stats` без нагрузки — только idle baseline, не основание для memory limits.
- Проверить конфигурацию test Compose и выполнить сборку test образов. Не выполнять `up`, не публиковать и не менять production/stage.

## Отложенные гипотезы

Alpine/chiseled могут сократить runtime image, но требуют проверки libc, globalization/ICU, native dependencies, TLS и healthcheck. Trimming/AOT способны уменьшить размер или ускорить startup, но имеют риск несовместимости и должны проходить сервисные тесты отдельно. Docker image deduplication на одном host может снизить дисковое использование за счёт общих слоёв, но не размер каждого тегируемого image и не RAM процесса.