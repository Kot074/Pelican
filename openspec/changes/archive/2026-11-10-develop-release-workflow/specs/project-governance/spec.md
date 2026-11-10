## MODIFIED Requirements

### Requirement: Test release acceptance precedes promotion to production

Тестовый релиз MUST собираться с чистой локальной `develop` после фиксации новой версии в этой ветке. Ручная приёмка тестового релиза MUST предшествовать его продвижению в production.

#### Scenario: Исполнители успешно завершили реализацию

- **WHEN** завершены обязательные проверки и рабочая ветка влита в `develop`
- **THEN** для тестовой публикации обновляется каноническая версия, сборка выполняется с `develop`, а разработчик получает URL, версию и коммит для ручной проверки

#### Scenario: Повторяется тестовая публикация

- **WHEN** повторно публикуется тот же коммит `develop`
- **THEN** используется уже зафиксированная версия

#### Scenario: Разработчик принял актуальный результат

- **WHEN** разработчик принял тестовый релиз и явно запросил production-деплой
- **THEN** проверенный коммит `develop` вливается в `master`, а production-деплой выполняется с `master` с принятой версией

#### Scenario: Изменены только правила или документация

- **WHEN** правки касаются только правил, навыков, инструкций или документации
- **THEN** агент проверяет и закрывает изменение. Тестовая публикация проводится по отдельному запросу

#### Scenario: Тестовый контур или ручная приёмка ещё не готовы

- **WHEN** тестовый запуск не подтверждён, коммит `develop` изменился либо ручная приёмка отсутствует
- **THEN** production-деплой приостанавливается до проверки и приёмки актуального релиза

#### Scenario: Реализация изменилась после тестового деплоя

- **WHEN** после тестового деплоя в `develop` интегрированы новые правки, влияющие на релиз
- **THEN** агент готовит и публикует новый тестовый релиз и передаёт его на ручную приёмку

### Requirement: The active Codex agent manages the local Git lifecycle of a change

Новая рабочая ветка MUST создаваться от локальной `develop`. После закрытия OpenSpec change агент MUST зафиксировать изменения по `skills/change-commit-skill.md`, локально влить ветку в `develop` и проверить результат.

#### Scenario: A new change starts

- **WHEN** агент начинает новый OpenSpec change
- **THEN** он до правок создаёт рабочую ветку от локальной `develop` и переключается на неё

#### Scenario: A change resumes

- **WHEN** агент продолжает существующий change
- **THEN** он использует назначенную рабочую ветку и рабочее дерево и проверяет совместимость с актуальной `develop` перед слиянием

#### Scenario: The initial worktree contains unrelated edits

- **WHEN** исходное дерево содержит посторонние изменения
- **THEN** агент работает в отдельном чистом дереве и сохраняет пользовательские правки и индекс

#### Scenario: The change is archived

- **WHEN** агент архивировал change
- **THEN** он проверяет и фиксирует все неигнорируемые файлы дерева задачи с учётом явных исключений и ограничений безопасности

#### Scenario: The change branch is integrated

- **WHEN** коммит задачи создан и рабочее дерево `develop` чистое
- **THEN** агент вливает ветку в `develop` и проверяет включение коммита и чистоту дерева

#### Scenario: A Git operation is blocked

- **WHEN** Git-операция заблокирована либо `develop` занята грязным рабочим деревом
- **THEN** агент сохраняет рабочее состояние и сообщает разработчику причину и выполненные шаги

#### Scenario: Local master has a dirty worktree

- **WHEN** при подготовке production-деплоя `master` занят грязным рабочим деревом
- **THEN** агент сохраняет рабочее дерево и сообщает о блокере продвижения

### Requirement: Codex follows the repository task workflow across chats

Корневой `AGENTS.md` MUST направлять агента к обязательному порядку реализации в `rules/skill-composition.md`. Агент MUST применять этот порядок при начале и продолжении задачи с правками файлов Pelican.

#### Scenario: A new implementation task starts

- **WHEN** разработчик поручает новую задачу с правками файлов Pelican
- **THEN** агент читает применимые правила и навыки, создаёт ветку от `develop` и валидирует OpenSpec change до правок
- **AND** агент выполняет реализацию и обязательные проверки, закрывает change и вливает ветку в `develop`

#### Scenario: An implementation task resumes in another chat

- **WHEN** разработчик продолжает задачу в новом чате
- **THEN** агент сверяет рабочее дерево, OpenSpec change и подтверждённые результаты и продолжает с первого незавершённого этапа

## RENAMED Requirements

- FROM: `### Requirement: Codex changes require acceptance on the test target before closure`
- TO: `### Requirement: Test release acceptance precedes promotion to production`
