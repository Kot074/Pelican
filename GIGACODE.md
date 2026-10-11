# Pelican — Руководство для AI-агента

## Структура проекта

```
Pelican/
├── PROJECT.md          # Основная документация проекта
├── STYLES.md           # Стили UI
├── rules/              # Правила разработки
│   ├── files-rules.md  # Правила доступа к файлам
│   └── frontend-rules.md # Правила фронтенда
├── skills/             # Навыки AI
│   ├── backend-skill.md
│   ├── frontend-skill.md
│   ├── prod-deploy-skill.md
│   └── test-deploy-skill.md
├── docs/               # Документация (API, спецификации)
│   ├── Banners_API.md
│   ├── Events_API.md
│   ├── Users_API.md
│   ├── VectorFTPProxy_API.md
│   └── VectorMySQLProxy_API.md
├── Pelican.UI/         # Angular фронтенд
│   └── tasks/          # Задачи проекта UI
│       ├── 045.md
│       ├── 046.md
│       └── ...
├── Pelican.Events/     # Сервис мероприятий
│   └── tasks/          # Задачи проекта Events
│       ├── 010.md
│       ├── 015.md
│       └── ...
├── Pelican.Users/      # Сервис пользователей
│   └── tasks/          # Задачи проекта Users
│       └── 029-fix-user-update-email-translation.md
├── Pelican.Banners/    # Сервис баннеров
│   └── tasks/          # Задачи проекта Banners
│       ├── 022.md
│       ├── 023.md
│       └── ...
├── Pelican.VectorMySQLProxy/  # MySQL прокси
│   └── tasks/          # Задачи проекта VectorMySQLProxy
│       ├── 009.md
│       ├── 011.md
│       └── ...
├── Pelican.VectorFTPProxy/    # FTP прокси
│   └── tasks/          # Задачи проекта VectorFTPProxy
│       ├── 001.md
│       ├── 002.md
│       └── ...
├── docker-compose.yml  # Production окружение
├── test.docker.compose.yml  # Test окружение
└── deploy.bat          # Универсальный скрипт деплоя
```

## Запуск окружений

```cmd
# Production (http://localhost:7474)
deploy.bat prod

# Test (http://localhost:7470)
deploy.bat test
```

## Правила разработки

- Документация: `docs/`
- Правила: `rules/`
- Навыки: `skills/`
- Задачи: `tasks/`

## Стек

- Angular 22 (TypeScript)
- .NET 10 (C#)
- PostgreSQL
- Docker / Docker Compose
- EF Core
