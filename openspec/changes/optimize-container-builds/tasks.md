# Задачи

- [x] 1. Снять baseline image sizes и idle RAM/CPU; зафиксировать ограничение: сопоставимого времени старой холодной сборки заранее не было.
- [x] 2. Удалить дублирующие `dotnet build` steps из шести .NET Dockerfiles, сохранив restore cache layers.
- [x] 3. Проверить `docker compose ... config --quiet` для test без вывода секретов.
- [x] 4. Собрать шесть .NET test-образов из обновлённых Dockerfiles; не выполнять `up` и не менять опубликованные образы.
- [x] 5. Снять итоговые image sizes и времена этого cold build прохода; размеры образов остались прежними, сравнить время со старым build нельзя.
- [x] 6. Перечитать diff, убедиться, что deployment targets и запущенные контейнеры не затронуты; выполнить OpenSpec strict validation. Все шесть .NET solution builds прошли; есть существующие NuGet vulnerability и compiler/nullability warnings.
- [x] 7. После подтверждения разработчика синхронизировать PATCH-версии пяти изменённых сервисов в метаданных и deployment image references; образы не публиковались.