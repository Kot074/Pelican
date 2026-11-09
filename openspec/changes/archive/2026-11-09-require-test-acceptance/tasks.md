## 1. Регламент координатора

- [x] 1.1 `worker` закрепляет обязательную последовательность тестового деплоя и приёмки в `rules/skill-composition.md` и применяет её в роли `pelican_coordinator`.
- [x] 1.2 `worker` согласует `rules/openspec-required.md`, `openspec/AGENTS.md`, `skills/test-deploy-skill.md` и `skills/change-commit-skill.md` с общим порядком и границами разрешений.

## 2. Проверка запуска тестового контура

- [x] 2.1 После выполнения 1.1–1.2 `pelican_devops` разворачивает актуальное рабочее дерево и подтверждает корректный запуск тестового single-container по `skills/test-deploy-skill.md`.
