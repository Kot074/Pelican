# proxy-consolidation Specification

## Purpose

Описывает требования к объединённому `Pelican.Proxy`, предоставляющему MySQL/Joomla и FTP API, общую авторизацию и согласованные маршруты для потребителей.

## Requirements

### Requirement: Единственный сервис предоставляет MySQL API и FTP API

`Pelican.Proxy` MUST предоставлять существующие Joomla/MySQL REST-операции и FTP-операции управления файлами/каталогами в одном ASP.NET Core приложении, сохраняя маршруты, DTO и семантику ответов действующих API.

#### Scenario: Запрос Joomla API

- **WHEN** клиент вызывает существующий маршрут афиш, событий, категорий, разделов или контента
- **THEN** `Pelican.Proxy` обрабатывает его через прежнюю доменную логику и MySQL-схему Joomla

#### Scenario: Запрос FTP API

- **WHEN** клиент вызывает существующий `/api/files` или `/api/directories` маршрут
- **THEN** `Pelican.Proxy` выполняет соответствующую операцию на настроенном FTP-сервере

### Requirement: Общие endpoints и авторизация не конфликтуют

Единое приложение MUST иметь один однозначный `/api/info` маршрут и MUST сохранять публичный доступ к нему. Остальные API-маршруты MUST продолжать валидировать Bearer JWT через Users-сервис.

#### Scenario: Публичная информация о сервисе

- **WHEN** запрос без токена обращается к `/api/info`
- **THEN** сервис возвращает информацию о `Pelican.Proxy`

#### Scenario: Защищённая операция без валидного токена

- **WHEN** запрос к MySQL или FTP API не содержит действительный Bearer JWT
- **THEN** сервис отклоняет запрос как неавторизованный

### Requirement: Только базовый info endpoint публичен

Только `GET /api/info` MUST быть доступен без Bearer JWT для внешней проверки работоспособности. Остальные методы и маршруты `/api/info`, включая логи и список логов, MUST требовать действительный Bearer JWT.

#### Scenario: Публичная проверка работоспособности

- **WHEN** клиент без токена вызывает `GET /api/info`
- **THEN** сервис возвращает информацию о `Pelican.Proxy`

#### Scenario: Доступ к логам без токена

- **WHEN** клиент без действительного JWT вызывает `/api/info/logs/{date}` или `/api/info/logs-list/{date}`
- **THEN** сервис отвечает `401 Unauthorized`

### Requirement: UI мониторит объединённый proxy как один сервис

UI MUST показывать один сервис `Pelican.Proxy` для объединённых MySQL и FTP API и проверять доступность через сохранённый nginx-префикс `/mysqlApi/`. Health check использует публичный `GET /mysqlApi/Info`; скачивание логов использует Bearer JWT текущей сессии.

#### Scenario: Проверка доступности объединённого proxy

- **WHEN** UI обновляет статусы сервисов
- **THEN** оно выполняет одну проверку `GET /mysqlApi/Info` и показывает одну строку `Pelican.Proxy`

#### Scenario: Скачивание логов объединённого proxy

- **WHEN** администратор скачивает логи `Pelican.Proxy` за выбранную дату
- **THEN** UI запрашивает `/mysqlApi/Info/logs/{date}` с Bearer JWT текущей сессии

### Requirement: Миграция сервисов выполняется поэтапно

Backend `Pelican.Proxy` MUST быть создан и проверен до переключения потребителей. Старые проекты и их развертывание MUST оставаться доступными до отдельной проверки потребителей через новый сервис; удаление MUST выполняться только после успешной миграции.

#### Scenario: Первая фаза backend

- **WHEN** реализуется объединённый backend без миграции инфраструктуры
- **THEN** новый сервис слушает HTTP-порт `7401`, а старые проекты и потребители остаются без изменений

#### Scenario: Удаление старых проектов

- **WHEN** все потребители переключены и проверки в тестовом окружении успешны
- **THEN** отдельная миграционная фаза может удалить старые сервисные проекты и связанные настройки

### Requirement: Сохранять существующие API сайта и FTP

`Pelican.Proxy` MUST сохранять существующие Joomla/MySQL и FTP маршруты, DTO и семантику ответов.

#### Scenario: Запрос Joomla API

- **WHEN** клиент вызывает существующий маршрут афиш, событий, категорий, разделов или контента
- **THEN** `Pelican.Proxy` обрабатывает его через прежнюю доменную логику и MySQL-схему Joomla

#### Scenario: Запрос FTP API

- **WHEN** клиент вызывает существующий `/api/files` или `/api/directories` маршрут
- **THEN** `Pelican.Proxy` выполняет соответствующую операцию на настроенном FTP-сервере

### Requirement: Предоставлять storage API для данных Pelican

`Pelican.Proxy` MUST предоставлять storage API для Users, refresh tokens и EventEditor FileNames под `/api/pelican-data/`. Consumers MUST NOT получать прямой доступ к MySQL. Таблицы Pelican MUST использовать зарезервированные имена с префиксом `pelican_`; таблицы Joomla MUST сохранять имена и mappings.

#### Scenario: Сервис запрашивает операцию с данными Pelican

- **WHEN** авторизованный сервис Pelican вызывает согласованный API хранения
- **THEN** Proxy выполняет операцию над таблицами Pelican и возвращает контрактный ответ

#### Scenario: Имена принадлежащих Pelican таблиц

- **WHEN** Proxy создаёт или обновляет таблицу приложения Pelican
- **THEN** имя таблицы соответствует `pelican_<service>_<entity>` в lower snake_case

### Requirement: FileNames поддерживают UTF-8 сравнение в MySQL

Proxy MUST хранить названия файлов с трёхбайтовой UTF-8 кодировкой и соответствующей UTF-8 collation на MySQL 5.6. Это обеспечивает полную уникальность `varchar(255)` в пределах legacy index limit 767 bytes.
Имена файлов MUST сохранять контракт максимальной длины в 255 символов и уникальность полного значения.

#### Scenario: Сравнение названия файла

- **WHEN** Proxy проверяет наличие или создаёт название файла с UTF-8 строковым параметром
- **THEN** сравнение выполняется без конфликта collation

### Requirement: Users сохраняет кириллические имена

Proxy MUST сохранять и возвращать имена, фамилии и отчества пользователей в UTF-8 без потери или изменения символов. Миграции MUST изменять только принадлежащую Pelican таблицу `pelican_users_users`, сохраняя существующие строки и ограничения.

#### Scenario: Создание и чтение пользователя с кириллическим ФИО

- **WHEN** Users отправляет в Proxy JSON с кириллическими `Name`, `LastName` и `Patronymic`
- **THEN** Proxy сохраняет и возвращает те же строки без mojibake или символов замены

### Requirement: Refresh обновляет access token после его истечения

Users MUST разрешать ротацию действующего refresh token с корректно подписанным access token, срок которого истёк. Users MUST продолжать проверять подпись, issuer, audience, алгоритм и согласованность пользователя/роли; Proxy MUST проверить срок и активность refresh token и выполнить ротацию атомарно.

#### Scenario: Истёкший access token и действующий refresh token

- **WHEN** клиент передаёт истёкший, но корректно подписанный access token и действующий refresh token того же пользователя и роли
- **THEN** Users возвращает новую пару токенов после успешной атомарной ротации Proxy

#### Scenario: Некорректная подпись или недействительный refresh token

- **WHEN** access token имеет неверную подпись либо refresh token отсутствует, истёк, отозван или не соответствует пользователю/роли
- **THEN** Users отклоняет refresh с `401 Unauthorized` и не выдаёт новую пару токенов

### Requirement: Создавать отсутствующие Pelican tables при запуске Proxy

При старте `Pelican.Proxy` MUST применить EF Core migrations только к `PelicanDataDbContext`, чтобы автоматически создать отсутствующие таблицы `pelican_*` и применить ожидаемые schema updates. Startup MUST завершиться ошибкой, если миграции не применились. Автоматическая миграция MUST NOT изменять Joomla-owned tables, запускать migrations для `ProxyDbContext`, импортировать PostgreSQL-данные или удалять существующие данные.

#### Scenario: Пустая схема Pelican

- **WHEN** Proxy запускается с доступной MySQL и таблицы `pelican_*` отсутствуют
- **THEN** Proxy создаёт их из migrations `PelicanDataDbContext` до начала обслуживания запросов

#### Scenario: Существующие таблицы сайта

- **WHEN** Proxy применяет Pelican migrations в общей MySQL
- **THEN** migrations создают/обновляют только объекты с префиксом `pelican_` и оставляют Joomla tables без изменений

#### Scenario: Ошибка применения migration

- **WHEN** Proxy не может применить Pelican migration
- **THEN** startup завершается ошибкой и Proxy не объявляет readiness

#### Scenario: Сервис запрашивает операцию с данными Pelican

- **WHEN** авторизованный сервис Pelican вызывает согласованный API хранения
- **THEN** Proxy выполняет операцию над таблицами Pelican и возвращает контрактный ответ

#### Scenario: Пользовательские и файловые справочные данные

- **WHEN** авторизованный JWT-потребитель вызывает CRUD `/api/pelican-data/users`, `/api/pelican-data/users/{id}` или `/api/pelican-data/file-names`
- **THEN** Proxy выполняет соответствующую операцию, сохраняет существующую форму FileName DTO и возвращает 404 для отсутствующей записи

#### Scenario: Секретные учётные данные пользователя

- **WHEN** только Users вызывает `POST /api/pelican-data/users/credentials` с service credential
- **THEN** Proxy возвращает запись для credential verification, включая password hash; вызов без service credential отклоняется

#### Scenario: Users API не раскрывает password hash

- **WHEN** Users возвращает списки или отдельные пользовательские DTO
- **THEN** `PasswordHash` отсутствует в публичном DTO и JSON; hash используется только внутри login verification после service-authenticated credential lookup

#### Scenario: Начальное создание Admin

- **WHEN** Users вызывает `POST /api/pelican-data/users/bootstrap-admin` с service credential и Admin payload
- **THEN** Proxy в одной storage transaction создаёт Admin только если в storage нет ни одного Admin, в том числе при наличии обычных пользователей; если Admin уже есть — операция no-op, существующие credentials не сравниваются и не изменяются, JWT Admin не требуется

#### Scenario: Проверка наличия Admin при старте Users

- **WHEN** Users вызывает `POST /api/pelican-data/users/admin-exists` с service credential
- **THEN** Proxy возвращает JSON boolean о наличии Admin; маршрут доступен только service credential

#### Scenario: Refresh token rotation атомарна

- **WHEN** Users вызывает refresh rotation для активного refresh token
- **THEN** Proxy в одной транзакции отзывает исходный token и сохраняет replacement либо не изменяет ни одну запись

#### Scenario: Начальные seed-данные не используют admin CRUD

- **WHEN** Users создаёт начальные записи через выделенную операцию `/api/pelican-data/users/seed`
- **THEN** операция идемпотентна и недоступна через обычный admin CRUD-маршрут

#### Scenario: Публичные storage DTO не раскрывают password hash

- **WHEN** JWT-authorized request читает или изменяет user record
- **THEN** Proxy не включает `PasswordHash` в response; hash доступен только service-authenticated credential lookup

#### Scenario: Атомарное удаление пользователя

- **WHEN** Admin удаляет пользователя
- **THEN** Proxy атомарно проверяет ограничение последнего Admin, удаляет пользователя и каскадно удаляет refresh tokens либо отклоняет операцию без частичных изменений

#### Scenario: Refresh rotation и role mismatch

- **WHEN** Users ротирует действующий refresh token
- **THEN** Proxy атомарно отзывает исходный token и создаёт replacement; при role mismatch отзывает исходный token без replacement, а при прочем отказе не оставляет частичных изменений

#### Scenario: Ошибки storage API

- **WHEN** запись отсутствует, нарушено ограничение уникальности или payload невалиден
- **THEN** Proxy возвращает соответствующий 404, 409 ProblemDetails или 400 ProblemDetails без утечки password hash или DB credentials

#### Scenario: Существующая операция сайта использует его таблицы

- **WHEN** Proxy выполняет операцию над данными сайта
- **THEN** он использует существующие таблицы сайта без переименования или изменения их схемы ради префикса Pelican

### Requirement: Защитить операции данных Pelican пользовательским или сервисным удостоверением

Операции Proxy над данными Pelican MUST требовать подходящее route credential. User JWT MUST валидироваться локально без запроса к Users; Users CRUD/query требует актуальную роль Admin, FileNames требует действительный user JWT. Только credential lookup, seed, bootstrap-admin и refresh-token routes могут принимать `X-Pelican-Service-Key`; этот shared bearer secret не заменяет user JWT на CRUD/FileNames.

#### Scenario: Общая HS256 trust boundary

- **WHEN** Proxy проверяет JWT, подписанный общей HS256 signing key
- **THEN** Proxy и Users считаются одной доверенной security boundary, и Proxy технически способен выпустить такой JWT

#### Scenario: Ограничение service credential

- **WHEN** вызов предъявляет shared service credential
- **THEN** Proxy принимает его только на credential lookup, seed, bootstrap-admin и refresh routes; он подтверждает знание секрета, но не идентичность процесса

#### Scenario: Секреты Proxy

- **WHEN** Proxy загружает signing/service secrets
- **THEN** значения поступают через конфигурацию окружения и не попадают в логи

#### Scenario: Авторизованный запрос данных с пользовательским JWT

- **WHEN** клиент вызывает защищённую операцию данных Pelican с действительным JWT
- **THEN** Proxy локально проверяет подпись, issuer, audience и срок действия и выполняет операцию без запроса к Users

#### Scenario: Внутренний вызов Users без пользовательского JWT

- **WHEN** Users вызывает credential lookup, seed или refresh route с действительным service credential
- **THEN** Proxy выполняет только разрешённую для этого удостоверения операцию

#### Scenario: Service credential не открывает произвольное хранилище

- **WHEN** вызов с service credential обращается к user CRUD или FileName route вместо разрешённых Users pre-auth routes
- **THEN** Proxy отклоняет запрос и требует user JWT

#### Scenario: Service key scope проверяется по точным method и route

- **WHEN** service credential предъявлен на route, похожий по path, но не являющийся разрешённой комбинацией method/route
- **THEN** Proxy не принимает service credential для этого запроса

#### Scenario: Вызов без действительного удостоверения

- **WHEN** запрос к операции данных Pelican не содержит действительный JWT или service-to-service credential
- **THEN** Proxy отвечает `401 Unauthorized` или `403 Forbidden` и не выполняет операцию

#### Scenario: Initial Admin bootstrap при старте Users

- **WHEN** Users стартует и в Proxy storage нет Admin
- **THEN** Users использует обязательные operator-provided `InitialAdmin` settings и service-authenticated bootstrap-admin operation; пароль не имеет default, передаётся только как password hash; отсутствующие/невалидные настройки или ошибка Proxy завершают startup ошибкой

#### Scenario: Initial Admin settings не нужны при существующем Admin

- **WHEN** Users стартует и в Proxy storage уже есть Admin
- **THEN** bootstrap не сравнивает и не изменяет существующую учётную запись, а startup не требует initial-admin credentials

### Requirement: Контракт Proxy storage проверяется автоматизированными тестами

Model/storage/API tests MUST проверять Pelican table names, индексы и FK/cascade, неизменность имён Joomla mappings, storage CRUD/atomicity, error contracts и route-scoped authorization. SQLite tests не считаются подтверждением MySQL concurrency semantics.

#### Scenario: Локальный Proxy contract suite

- **WHEN** выполняются локальные Proxy tests
- **THEN** они проверяют storage/API contracts на изолированном тестовом хранилище без подключения к реальной MySQL

#### Scenario: Проверка MySQL concurrency перед cutover

- **WHEN** consumers готовятся к переключению на Proxy/MySQL
- **THEN** конкурентные bootstrap, refresh rotation и admin role/delete операции проверяются на разрешённой изолированной целевой MySQL схеме; SQLite результаты не подменяют эту проверку

### Requirement: Proxy daily log filename matches the rolling sink

Pelican.Proxy MUST locate the daily log using the Serilog rolling filename `Logs/log-yyyyMMdd.txt` for the requested date. The public endpoint MUST continue accepting dates in `yyyy-MM-dd` format.

#### Scenario: Download an existing daily Proxy log

- **WHEN** an authorized client requests `/api/info/logs/{date}` for a date with a Serilog daily log
- **THEN** Proxy returns the bytes from `Logs/log-yyyyMMdd.txt` as a downloadable `text/plain` response

### Requirement: Использовать исправленную версию PKCS в Proxy

Pelican.Proxy MUST использовать версию System.Security.Cryptography.Pkcs с исправлениями GHSA-846f-f764-76mx и GHSA-2fmv-rv2c-59x7. Ссылка на MySql.EntityFrameworkCore MUST указывать на опубликованную версию провайдера.

#### Scenario: Восстановление зависимостей Proxy

- **WHEN** NuGet восстанавливает зависимости Pelican.Proxy
- **THEN** граф содержит исправленный пакет PKCS и опубликованную запрошенную версию провайдера MySQL
