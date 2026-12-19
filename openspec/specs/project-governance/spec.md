# Project Governance Specification

## Purpose

This specification records the accepted workflow for proposing and managing changes in the Pelican repository.

## Requirements

### Requirement: OpenSpec is the source of truth for new changes

New feature, behavior, API, UI, and infrastructure changes MUST be represented by an OpenSpec change under `openspec/changes/` before implementation.

#### Scenario: New change is proposed

- **WHEN** a developer requests new or changed system behavior
- **THEN** the work is captured as a change with a proposal and applicable specification deltas, design, and implementation tasks before implementation begins

### Requirement: Accepted specifications describe current behavior

Accepted and current requirements MUST be maintained under `openspec/specs/`. A change proposal MUST express modifications as deltas and MUST NOT silently replace unrelated accepted requirements.

#### Scenario: Change is archived

- **WHEN** an implemented change is ready to be archived
- **THEN** its accepted requirements are incorporated into the relevant main specifications and the change is retained in the archive

### Requirement: Legacy task history is archived

Historical task descriptions and their former summary MUST be retained under `openspec/changes/archive/legacy-tasks/` as read-only records, not as active requirements or a task-management workflow.

#### Scenario: Existing task is encountered

- **WHEN** work references a legacy task
- **THEN** the historical record may be consulted, but current behavior is verified against the current code and accepted specifications

### Requirement: Project safety rules remain authoritative

OpenSpec artifacts MUST NOT override applicable repository rules, service boundaries, deployment approvals, secret-handling requirements, or explicit user confirmation requirements. Code-review or formatting findings that do not prevent a required component build MUST NOT, by themselves, block a requested commit. When a developer requests a commit, all project files not excluded by applicable `.gitignore` rules MUST be included; specific files may be left out only when the developer explicitly requests those exclusions. A failed required build and applicable safety restrictions remain blocking.

Repository ignore rules MUST exclude generated build/test outputs, local caches, temporary task diagnostics, and backup artifacts from the normal Git candidate set while preserving source files and documentation required to build the project or collaborate with agents.

#### Scenario: Generated build and test outputs are created

- **WHEN** local builds or tests create output, cache, coverage, or result files
- **THEN** those generated files are ignored by Git unless a specific checked-in fixture or project input is explicitly required

#### Scenario: Temporary task artifacts are created

- **WHEN** task execution creates logs, transient command output, local backups, or temporary diagnostics
- **THEN** those local artifacts are ignored without deleting them, while necessary source, build configuration, documentation, and agent instructions remain trackable

#### Scenario: Project source resembles a temporary file type

- **WHEN** a valid project source or required script uses a file type that may also be used for temporary artifacts
- **THEN** ignore patterns MUST target known temporary names/locations rather than broadly ignoring that source-file type

#### Scenario: Non-blocking code finding during commit preparation

- **WHEN** commit preparation identifies a code or formatting finding that does not prevent the required build from succeeding
- **THEN** the finding is reported as appropriate but does not by itself prevent the requested commit

#### Scenario: Commit includes all non-ignored project files

- **WHEN** a developer requests a commit and no specific file exclusions are stated
- **THEN** all changed and new project files not ignored by applicable `.gitignore` rules are included in the commit

#### Scenario: Developer explicitly excludes specific files

- **WHEN** a developer requests that named files be left outside the commit
- **THEN** those named files are excluded and all other non-ignored project files are included

#### Scenario: Required build fails

- **WHEN** a required component build fails
- **THEN** commit preparation stops and reports the build failure

#### Scenario: Safety restriction is encountered

- **WHEN** commit preparation encounters a secret, credential, unsafe or unclear file, or missing required approval
- **THEN** the applicable safety restriction remains in force and commit preparation stops for resolution

#### Scenario: Change requests a restricted operation

- **WHEN** a proposed task includes deployment, publication, destructive operations, or secret-sensitive work
- **THEN** the applicable project safety rule and its explicit approval requirements remain in force

#### Scenario: Archive retains accepted project governance scenarios

- **WHEN** the commit policy change is archived into the current project-governance specification
- **THEN** existing requirements for generated outputs, temporary task artifacts, and source files resembling temporary types remain alongside the new commit-policy requirements

### Requirement: Reference documentation remains maintained

Detailed API references and operational instructions MUST remain in `docs/`; OpenSpec specifications complement and do not replace those documents.

#### Scenario: API behavior changes

- **WHEN** an implemented change alters documented API behavior
- **THEN** the relevant API reference in `docs/` is reviewed and updated as required by project instructions

### Requirement: OpenSpec is the only active change workflow

All new feature, behavior, API, UI, and infrastructure changes MUST be represented and tracked through OpenSpec changes and accepted specifications. Active project instructions MUST NOT prescribe legacy task files, task numbering, or a separate task summary.

#### Scenario: A new change is requested

- **WHEN** a developer requests new or changed system behavior
- **THEN** the work is captured and tracked through OpenSpec without creating a legacy task record

### Requirement: Cross-domain tasks compose skills by file ownership

When one user request spans application implementation and deployment, applicable skills MUST be composed by responsibility: backend/frontend skills own application source, tests, and migrations; DevOps owns infrastructure and deployment configuration; deployment skills own the ordered execution and verification of their target environment. Each skill MUST edit only files within its ownership boundary.

#### Scenario: Test deployment reveals an application-code defect

- **WHEN** the test-deploy workflow identifies that a container failure is caused by backend or frontend source, tests, or migrations
- **THEN** it records safe diagnostics and stops the current deployment sequence, then hands the defect to the owning implementation skill for correction and verification under an OpenSpec change

#### Scenario: Test deployment reveals an infrastructure defect

- **WHEN** the test-deploy workflow identifies that a failure is caused by Compose, Dockerfile, or deployment configuration
- **THEN** the DevOps skill owns the permitted infrastructure fix and the test-deploy workflow reruns its ordered validation

#### Scenario: Request spans application and infrastructure files

- **WHEN** one requested outcome requires coordinated application and infrastructure changes
- **THEN** one appropriately scoped OpenSpec change MAY cover both areas, while each file is edited only under its owning skill and applicable approval rules

### Requirement: Deployment handoff preserves the authorized target

After the owning implementation or infrastructure skill completes and verifies a fix discovered during deployment, the deployment workflow MAY resume from its first required step, but it MUST use only the target environment originally authorized by the user.

#### Scenario: Test deployment resumes after a verified fix

- **WHEN** a test-deployment blocker is fixed and the owning skill's checks pass
- **THEN** the test-deploy workflow MAY restart its ordered procedure for the same test environment

### Requirement: Deployment authorization does not expand across environments or protected actions

Authorization for a test deployment MUST NOT be treated as authorization for stage, production, Dockhost publication, image publication, destructive actions, or separately restricted data/schema changes.

#### Scenario: Test deployment request is not a production authorization

- **WHEN** a user authorizes a test deployment or repair of the test environment
- **THEN** that authorization applies only to the test target and does not authorize stage, production, Dockhost, image publication, destructive actions, or separately restricted data operations

### Requirement: Every project file change is tracked through OpenSpec

Any planned change that creates, edits, renames, or deletes a file within the project MUST be described by an OpenSpec change created before the first file modification. This applies to application code, tests, configuration, documentation, rules, skills, and OpenSpec artifacts. One change MAY cover multiple files that belong to the same initiative. Routine commits that record work already covered by an existing change do not require a new change.

#### Scenario: A project file change is requested

- **WHEN** a developer requests a change that will modify one or more project files
- **THEN** an OpenSpec change describing its scope is created before any project file is modified

#### Scenario: Multiple related files are changed

- **WHEN** one initiative requires edits to several project files
- **THEN** one OpenSpec change MAY describe and track the complete related file set

#### Scenario: Existing work is committed

- **WHEN** a routine commit records changes already described by an active OpenSpec change
- **THEN** a new OpenSpec change is not required solely for creating that commit

### Requirement: Pelican has two deployment targets

Pelican MUST define exactly two active deployment targets: a single-container test deployment and a Dockhost production deployment. The test target MUST use local test-prefixed SemVer application images and isolated test resources. The production target MUST use the Dockhost project manifest. Active deployment instructions MUST NOT prescribe a separate stage target or the retired multi-container test target.

#### Scenario: A developer requests a test deployment

- **WHEN** a developer requests a test deployment
- **THEN** the single-container Compose configuration is built from current source and run with isolated test resources

#### Scenario: A developer requests production deployment

- **WHEN** a developer explicitly requests publishing Pelican to Dockhost
- **THEN** the Dockhost project manifest is applied following the production deployment procedure and its permissions

#### Scenario: Deployment guidance is consulted

- **WHEN** an agent reads active deployment guidance
- **THEN** it presents only the single-container test and Dockhost production targets

### Requirement: Test release acceptance precedes promotion to production

Тестовая сборка MUST использовать текущую версию рабочей ветки. Новая версия MUST согласовываться и фиксироваться после явной ручной приёмки и до слияния в целевую ветку. Слияние `develop` в `master` MUST выполняться через fast-forward только по отдельной явной команде разработчика. Production MUST развёртываться с текущей `master` при наличии Git-тега `v<SemVer>` соответствующей версии на текущем коммите.

#### Scenario: Исполнители успешно завершили реализацию

- **WHEN** завершены обязательные проверки изменения приложения
- **THEN** агент фиксирует исходники в рабочей ветке, выполняет тестовый деплой с текущей версией и передаёт URL и SHA для ручной приёмки

#### Scenario: Повторяется тестовая публикация

- **WHEN** рабочая ветка повторно публикуется на тестовом окружении до приёмки, в том числе после исправлений
- **THEN** используется текущая версия без повышения, а сборка идентифицируется по SHA

#### Scenario: Разработчик принял актуальный результат

- **WHEN** разработчик принял тестовый релиз, он доступен в `master` и разработчик явно запросил production-деплой
- **THEN** агент сверяет исходники с принятым тестовым коммитом и версию с согласованной после приёмки по текущей `master` и перед деплоем проверяет, что Git-тег версии указывает на `HEAD` ветки `master`, создавая отсутствующий тег на этом коммите

#### Scenario: Изменены только правила или документация

- **WHEN** правки касаются только правил, навыков, инструкций или документации
- **THEN** агент проверяет и закрывает изменение. Тестовая публикация проводится по отдельному запросу

#### Scenario: Тестовый контур или ручная приёмка ещё не готовы

- **WHEN** для изменения приложения тестовый запуск не подтверждён либо ручная приёмка отсутствует
- **THEN** изменение остаётся открытым в рабочей ветке до приёмки

#### Scenario: Реализация изменилась после тестового деплоя

- **WHEN** после тестового деплоя в рабочей ветке изменились входы релиза, в том числе при обновлении из целевой ветки
- **THEN** агент повторяет публикацию с рабочей ветки и получает приёмку актуальной сборки до слияния. Изменение только метаданных согласованной версии и служебных записей вне контекста сборки не требует повторной ручной приёмки

#### Scenario: Рабочая ветка прошла ручную приёмку

- **WHEN** разработчик принял тестовую сборку
- **THEN** агент согласует новую версию и фиксирует её в рабочей ветке до закрытия изменения и слияния в целевую ветку

#### Scenario: Git-тег production-версии отсутствует или указывает на другой коммит

- **WHEN** непосредственно перед production-деплоем Git-тег версии отсутствует или указывает на коммит, отличный от HEAD ветки master
- **THEN** при отсутствии тега агент создаёт его на `HEAD` ветки `master`, проверяет цель и продолжает деплой
- **AND** при несовпадении коммита или ошибке создания либо проверки тега агент приостанавливает деплой и сообщает причину

#### Scenario: Нужный релиз ещё отсутствует в master

- **WHEN** разработчик запросил production-деплой, а принятые исходники, согласованная версия или подготовленный манифест нужного релиза ещё отсутствуют в `master`
- **THEN** агент приостанавливает деплой и сообщает, что требуется отдельная команда на слияние `develop` в `master`

### Requirement: Codex handles Pelican tasks in one agent

Агент Codex MUST выполнять задачи Pelican самостоятельно, без запуска субагентов. Для изменения файлов агент MUST подготовить ветку и OpenSpec change до реализации, последовательно применять навыки затронутых областей и отмечать задачи по подтверждённым результатам.

#### Scenario: A task spans multiple domains

- **WHEN** изменение затрагивает несколько областей Pelican
- **THEN** агент определяет границы файлов и зависимости, применяет соответствующие навыки по порядку и выполняет их проверки в рамках одного OpenSpec change

#### Scenario: The user requests read-only work

- **WHEN** пользователь ограничивает задачу чтением
- **THEN** агент возвращает результаты анализа в ответе и сохраняет файлы и состояние окружений

### Requirement: The active Codex agent manages the local Git lifecycle of a change

Для обычных задач новая рабочая ветка MUST создаваться от локальной `develop`. После обязательных проверок, применимой ручной приёмки и закрытия OpenSpec change агент MUST зафиксировать изменения по `skills/change-commit-skill.md`, локально влить ветку в `develop` и проверить результат.

#### Scenario: A new change starts

- **WHEN** агент начинает новый OpenSpec change для обычной задачи
- **THEN** он до правок создаёт рабочую ветку от локальной `develop` и переключается на неё

#### Scenario: A change resumes

- **WHEN** агент продолжает существующий change
- **THEN** он использует назначенную рабочую ветку и рабочее дерево и проверяет совместимость с актуальной целевой веткой перед слиянием

#### Scenario: The initial worktree contains unrelated edits

- **WHEN** исходное дерево содержит посторонние изменения
- **THEN** агент работает в отдельном чистом дереве и сохраняет пользовательские правки и индекс

#### Scenario: The change is archived

- **WHEN** агент архивировал change
- **THEN** он проверяет и фиксирует все неигнорируемые файлы дерева задачи с учётом явных исключений и ограничений безопасности

#### Scenario: The change branch is integrated

- **WHEN** финальный коммит обычной задачи создан после применимой приёмки и рабочее дерево `develop` чистое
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

- **WHEN** разработчик поручает новую обычную задачу с правками файлов Pelican
- **THEN** агент читает применимые правила и навыки, создаёт ветку от `develop` и валидирует OpenSpec change до правок
- **AND** агент выполняет реализацию, обязательные проверки и применимую тестовую публикацию с приёмкой, затем закрывает change и вливает ветку в `develop`

#### Scenario: An implementation task resumes in another chat

- **WHEN** разработчик продолжает задачу в новом чате
- **THEN** агент сверяет рабочее дерево, OpenSpec change и подтверждённые результаты и продолжает с первого незавершённого этапа

### Requirement: Жизненный цикл хотфикса

По явному запросу на хотфикс агент MUST создать OpenSpec change в ветке хотфикса до реализации, выполнить профильные проверки и опубликовать исправление на тестовом контуре с текущей версией. После явной ручной приёмки агент MUST согласовать и зафиксировать новую версию, закрыть change и влить ветку в локальную `master`.

#### Scenario: Хотфикс ожидает ручную приёмку

- **WHEN** исправление развёрнуто на тестовом контуре
- **THEN** агент передаёт URL, текущую версию и SHA и ждёт явного подтверждения исправления

#### Scenario: Хотфикс принят

- **WHEN** разработчик подтвердил исправление и согласовал новую версию
- **THEN** агент фиксирует новую версию в ветке хотфикса, архивирует change и вливает ветку в чистую локальную `master` после проверки принятых входов релиза

#### Scenario: После приёмки изменились входы релиза

- **WHEN** актуализация от `master` меняет принятые входы релиза
- **THEN** агент повторяет тестовую публикацию и ручную приёмку до слияния

### Requirement: Перенос хотфикса из master в develop

Если хотфикс внесён в `master` в обход `develop`, агент MUST перенести коммиты с исправлением из `master` в локальную `develop` через `git cherry-pick` и подтвердить наличие исправления в обеих ветках до завершения хотфикса.

#### Scenario: Исправление есть только в master

- **WHEN** исправление попало в `master` в обход `develop` и отсутствует в `develop`
- **THEN** агент переносит коммиты с исправлением через cherry-pick и проверяет наличие исправления в `develop`

#### Scenario: Исправление уже есть в develop

- **WHEN** агент подтвердил, что `develop` уже содержит эквивалентное исправление
- **THEN** агент считает перенос выполненным

#### Scenario: Перенос заблокирован

- **WHEN** конфликт или состояние рабочего дерева не позволяют безопасно завершить cherry-pick
- **THEN** агент сообщает о блокере и оставляет перенос незавершённым
