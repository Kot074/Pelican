# application-data-storage Specification

## Purpose
TBD - created by archiving change remove-postgresql-use-proxy-mysql. Update Purpose after archive.

## Requirements

### Requirement: Pelican application data uses the existing MySQL database

Все сервисы Pelican MUST хранить долговременные прикладные данные в имеющейся MySQL базе и MUST обращаться к ней только через `Pelican.Proxy`. Сервисы MUST NOT подключаться к MySQL напрямую или использовать PostgreSQL либо другую СУБД для прикладного хранения.

#### Scenario: Сервис читает или изменяет прикладные данные

- **WHEN** сервис Pelican выполняет операцию чтения или записи прикладных данных
- **THEN** он вызывает соответствующую операцию `Pelican.Proxy`, а Proxy выполняет её в MySQL

#### Scenario: Сервис пытается использовать отдельное подключение к базе

- **WHEN** конфигурация или runtime сервиса проверяется на зависимость от СУБД
- **THEN** у сервиса отсутствуют прямые подключения к PostgreSQL и MySQL; доступ к MySQL осуществляется только через API Proxy

### Requirement: Pelican-owned tables use a reserved prefix

Каждая таблица MySQL, которой владеет Pelican, MUST иметь имя формата `pelican_<service>_<entity>` в нижнем snake_case. `<service>` идентифицирует сервис-владелец, а `<entity>` — хранимую сущность. Требование относится к таблицам данных Pelican и MUST NOT приводить к переименованию или изменению существующих таблиц сайта.

#### Scenario: Создаётся таблица для данных Pelican

- **WHEN** миграция или развёртывание создаёт таблицу, принадлежащую Pelican
- **THEN** её имя соответствует формату `pelican_<service>_<entity>` в нижнем snake_case

#### Scenario: Работа Proxy с существующими таблицами сайта

- **WHEN** Proxy выполняет существующую операцию над таблицей сайта
- **THEN** операция сохраняет имя и схему таблицы сайта и не переименовывает её ради префикса Pelican

### Requirement: PostgreSQL data is not imported by this change

В рамках этого change данные PostgreSQL MUST NOT импортироваться или синхронизироваться в MySQL. PostgreSQL-источники MUST оставаться нетронутыми; до переключения EventEditor таблица `FileNames` MUST быть экспортирована в отдельный CSV-файл, проверенный по заголовкам и числу записей. CSV является архивом, а не источником автоматического импорта.

#### Scenario: Перенос данных проверяется перед переключением

- **WHEN** выполняется этот change
- **THEN** данные не копируются в MySQL, CSV `FileNames` хранится отдельно, а PostgreSQL остаётся без изменений

#### Scenario: Перенос не подтверждён

- **WHEN** CSV-экспорт отсутствует или его число записей не совпадает с источником
- **THEN** переключение EventEditor FileNames не выполняется; PostgreSQL остаётся доступным

### Requirement: PostgreSQL is retired only after all consumers migrate

Активные сервисы и runtime/deployment-конфигурации Pelican MUST NOT зависеть от PostgreSQL после завершения миграции. PostgreSQL-сервис, его подключения, volumes и секреты могут быть удалены из активной конфигурации только после проверки всех потребителей и подтверждения переноса данных.

#### Scenario: Проверяется готовность к удалению PostgreSQL

- **WHEN** PostgreSQL удаляется из активной конфигурации окружения
- **THEN** все сервисы запускаются и выполняют свои проверенные сценарии через `Pelican.Proxy` и MySQL без подключения к PostgreSQL
