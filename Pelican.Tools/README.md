# Pelican.Tools

Сервис инструментов для экосистемы Pelican.

## Структура

```
Pelican.Tools/
├── Pelican.Tools/           # Проект сервиса
│   ├── Controllers/         # Контроллеры
│   ├── Services/            # Сервисы
│   ├── DTOs/                # DTO
│   ├── Program.cs           # Точка входа
│   └── Pelican.Tools.csproj
├── Pelican.Tools.sln        # Solution файл
├── Dockerfile               # Docker-контейнер
└── tasks/                   # Задачи
```

## Запуск

```bash
# Локально
dotnet run --project Pelican.Tools/Pelican.Tools.csproj

# Docker
docker compose up pelican-tools
```

## Порт

**7405**
