# Задачи

- [x] 1. Снять baseline image sizes и idle RAM/CPU; зафиксировать ограничение: сопоставимого времени старой холодной сборки заранее не было.
- [x] 2. Удалить дублирующие `dotnet build` steps из шести .NET Dockerfiles, сохранив restore cache layers.
- [x] 3. Проверить `docker compose ... config --quiet` для test без вывода секретов.
- [x] 4. Собрать шесть .NET test-образов из обновлённых Dockerfiles; не выполнять `up` и не менять опубликованные образы.
- [x] 5. Снять итоговые image sizes и времена этого cold build прохода; размеры образов остались прежними, сравнить время со старым build нельзя.
- [x] 6. Перечитать diff, убедиться, что deployment targets и запущенные контейнеры не затронуты; выполнить OpenSpec strict validation. Все шесть .NET solution builds прошли; есть существующие NuGet vulnerability и compiler/nullability warnings.
- [x] 7. После подтверждения разработчика синхронизировать PATCH-версии пяти изменённых сервисов в метаданных и deployment image references; образы не публиковались.
- [x] 8. Повторно выполнить test Compose `config --quiet` и `build --no-cache` без `up`; зафиксировать wall-clock и точные PATCH image sizes. Проверить, что работающие test-контейнеры сохранили прежние image IDs и UI отвечает HTTP 200.
- [x] 9. Изучить сохранённые старые build-логи: они подтверждают старые отдельные build/publish шаги, но полный прогон не сопоставим с текущим по измерительной методике; использовать лишь как ориентир, не заявлять процент общего ускорения.