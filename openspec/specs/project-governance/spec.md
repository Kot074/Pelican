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

### Requirement: Codex provides a Pelican coordination role

Репозиторий MUST предоставлять роль Codex `pelican_coordinator`. Для каждой задачи Codex с правками файлов Pelican главный агент MUST подключить координатора до первой правки, делегировать реализацию подагентам, передавать их отчёты координатору и отвечать за итог. Координатор MUST единолично вести OpenSpec change и обновлять задачи по подтверждённым результатам. При недоступности обязательной роли главный агент MUST сообщить о блокере и приостановить зависящий этап.

#### Scenario: A developer requests cross-domain coordination

- **WHEN** `pelican_coordinator` подключён для задачи с несколькими областями
- **THEN** координатор возвращает план с владельцем, границами и ожидаемым результатом каждой подзадачи, указывает порядок зависимых этапов и выделяет независимые исследования для параллельной работы

#### Scenario: The parent supplies specialist results

- **WHEN** главный агент передаёт результаты исполнителей координатору
- **THEN** координатор сопоставляет выводы на стыках областей, разделяет подтверждённые результаты и открытые вопросы и передаёт сводку главному агенту

#### Scenario: A requested change requires implementation

- **WHEN** пользователь поручает задачу Codex, которая изменяет файлы Pelican
- **THEN** главный агент подключает `pelican_coordinator` до первой правки, а координатор создаёт или актуализирует общий OpenSpec change, определяет владельцев файлов и зависимости до начала реализации
- **AND** главный агент делегирует правки реализации профильным ролям и назначает отдельного `worker` для файлов, для которых подходящей профильной роли нет

#### Scenario: A required role is unavailable

- **WHEN** обязательного координатора или назначенного исполнителя невозможно подключить
- **THEN** главный агент сообщает, какая роль недоступна, и приостанавливает зависящий от неё этап

#### Scenario: Specialists complete the change

- **WHEN** исполнители отчитались о завершении всех подзадач и координатор установил выполнение требований, обязательных проверок и требуемой приёмки
- **THEN** координатор отмечает выполненные задачи и архивирует change штатной командой OpenSpec с обновлением текущих спецификаций

#### Scenario: Completion has outstanding conditions

- **WHEN** отчёты исполнителей оставляют невыполненные требования или отсутствует обязательная приёмка
- **THEN** координатор сохраняет change активным и передаёт главному агенту оставшиеся действия и их владельцев

#### Scenario: The user requests read-only coordination

- **WHEN** координатор подключён к задаче, которую пользователь ограничил режимом чтения
- **THEN** координатор возвращает план и статус в ответе, сохраняя файлы без изменений

### Requirement: Pelican provides specialist agent roles

Репозиторий MUST предоставлять роли `pelican_frontend`, `pelican_backend` и `pelican_devops`, применяющие существующие профильные навыки и правила композиции. Исполнители MUST работать в назначенных границах и передавать результаты главному агенту для координатора, владеющего общим OpenSpec change.

#### Scenario: Backend work is delegated

- **WHEN** главному агенту требуется исполнитель для серверной логики или EF Core
- **THEN** роль pelican_backend выполняет назначенную работу по backend-навыку и сообщает изменённые файлы, результаты проверок и оставшиеся вопросы, соблюдая правила разрешений на операции с данными

#### Scenario: Frontend work is delegated

- **WHEN** главному агенту требуется исполнитель для Angular UI
- **THEN** роль pelican_frontend выполняет назначенную работу по frontend-навыку и сообщает изменённые файлы, результаты проверок и оставшиеся вопросы

#### Scenario: Infrastructure work is delegated

- **WHEN** главному агенту требуется исполнитель для инфраструктуры
- **THEN** роль pelican_devops выполняет работу по DevOps-навыку, соблюдая разрешения целевого окружения и передавая прикладные дефекты владельцам через главного агента

#### Scenario: Read-only work is requested

- **WHEN** пользователь ограничивает задачу чтением
- **THEN** все роли возвращают анализ в ответе и соблюдают ограничение на изменения файлов и состояния окружений

### Requirement: The Pelican coordinator manages the local Git lifecycle of a change

Для задачи Codex с правками файлов `pelican_coordinator` MUST работать на отдельной ветке от локального `master`. После архивирования координатор MUST зафиксировать изменения по `skills/change-commit-skill.md`, локально влить ветку в `master` и проверить результат. Явные ограничения пользователя и правила безопасности действуют на каждом этапе.

#### Scenario: A new change starts

- **WHEN** координатор начинает новый OpenSpec change
- **THEN** он до правок создаёт отдельную ветку от локального `master`, переключается на неё и передаёт главному агенту имя ветки и путь рабочего дерева

#### Scenario: A change resumes

- **WHEN** координатор продолжает существующий change
- **THEN** он использует уже назначенную ему ветку и рабочее дерево

#### Scenario: The initial worktree contains unrelated edits

- **WHEN** исходное рабочее дерево содержит посторонние изменения
- **THEN** координатор выполняет новую задачу в отдельном чистом рабочем дереве и сохраняет пользовательские правки и индекс исходного дерева

#### Scenario: The change is archived

- **WHEN** координатор архивировал change в рамках стандартного процесса реализации
- **THEN** он проверяет и фиксирует весь неигнорируемый набор файлов проекта в дереве задачи, включая отслеживаемые изменённые и удалённые файлы и новые неигнорируемые файлы, соблюдая явные исключения, проверки и ограничения безопасности `skills/change-commit-skill.md`

#### Scenario: The change branch is integrated

- **WHEN** коммит задачи успешно создан в рамках стандартного процесса реализации
- **THEN** координатор вливает ветку в локальный `master`, при конфликтах привлекает владельцев затронутых файлов через главного агента, проверяет включение коммита, состояние рабочего дерева и применимые проверки

#### Scenario: A Git operation is blocked

- **WHEN** подготовку ветки, коммит или слияние блокируют явное ограничение пользователя, правило безопасности, проверка, состояние Git или риск задеть пользовательские изменения
- **THEN** координатор приостанавливает зависящий этап, сохраняет рабочее состояние и сообщает главному агенту причину и выполненные шаги

#### Scenario: Local master has a dirty worktree

- **WHEN** локальный `master` занят рабочим деревом с незавершёнными изменениями
- **THEN** координатор сохраняет ветку с готовым коммитом, оставляет рабочее дерево `master` в текущем состоянии и сообщает о блокере слияния

### Requirement: Codex changes require acceptance on the test target before closure

Стандартный процесс реализации MUST включать тестовый деплой актуального дерева задачи и явное подтверждение разработчиком успешной ручной проверки результата до архивирования OpenSpec, коммита и локального слияния. Запрос на реализацию разрешает тестовый деплой по `skills/test-deploy-skill.md` в пределах явных ограничений разработчика. Отдельные разрешения защищённых операций сохраняют силу.

#### Scenario: Исполнители успешно завершили реализацию

- **WHEN** главный агент передал успешные отчёты всех исполнителей и нет блокеров для тестового деплоя
- **THEN** по поручению координатора главный агент назначает `pelican_devops` тестовый деплой текущего дерева задачи на single-container
- **AND** после подтверждённого запуска главный агент сообщает разработчику URL тестового контура для ручной проверки

#### Scenario: Изменены только правила или документация

- **WHEN** все правки относятся к правилам, навыкам, инструкциям или документации и стандартный процесс реализации применим
- **THEN** DevOps выполняет тестовый деплой, а главный агент передаёт разработчику URL и сами правки для ручной проверки

#### Scenario: Тестовый контур или ручная приёмка ещё не готовы

- **WHEN** тестовый деплой не разрешён, заблокирован или завершился ошибкой либо разработчик ещё не подтвердил ручную проверку
- **THEN** координатор оставляет change активным без архивирования, коммита и слияния и передаёт главному агенту блокер или оставшийся шаг

#### Scenario: Реализация изменилась после тестового деплоя

- **WHEN** исправления влияют на развернутый результат или предмет ручной проверки
- **THEN** после успешных проверок владельцев `pelican_devops` повторяет тестовый деплой актуального дерева, а главный агент получает подтверждение ручной проверки обновлённого результата

#### Scenario: Разработчик принял актуальный результат

- **WHEN** обязательные проверки завершены, тестовый запуск актуального дерева подтверждён и разработчик явно подтвердил ручную проверку
- **THEN** координатор архивирует change и выполняет предусмотренную локальную Git-финализацию с соблюдением действующих ограничений
