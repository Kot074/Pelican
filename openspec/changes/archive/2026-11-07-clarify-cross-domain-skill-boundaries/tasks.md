# Tasks

## 1. Установить общее правило композиции навыков

- [x] 1.1 Добавить правило владельцев application code, infrastructure и deployment execution с handoff между ними
- [x] 1.2 Согласовать `rules/files-rules.md` с новым правилом, сохранив остановку при неразрешённом конфликте требований

## 2. Согласовать профильные навыки

- [x] 2.1 Уточнить backend и frontend навыки: область кода, проверки, OpenSpec и повторный test-deploy через профильную процедуру
- [x] 2.2 Уточнить DevOps границы и handoff для дефекта application code без снятия запрета на прямые правки кода
- [x] 2.3 Уточнить test-deploy: только тестовый target, последовательные шаги, безопасная диагностика, handoff и повтор после исправления

## 3. Валидация

- [x] 3.1 Выполнить `openspec validate clarify-cross-domain-skill-boundaries --strict`
- [x] 3.2 Перечитать изменённые инструкции, проверить согласованность и выполнить `git diff --check`

Проверки завершены: change прошёл `openspec validate clarify-cross-domain-skill-boundaries --strict`; все 9 OpenSpec changes/specs прошли `openspec validate --all --strict`; `git diff --check` прошёл. Изменённые правила, навыки и OpenSpec-артефакты перечитаны для проверки владельцев файлов, handoff и ограничений target-разрешений.