# single-container-test-runtime Specification

## Purpose
Это capability описывает изолированный экспериментальный запуск пользовательского интерфейса и сервисов Pelican в одном тестовом Docker-контейнере, не изменяя штатное раздельное развертывание микросервисов.

## Requirements

### Requirement: Предоставлять изолированный одно-контейнерный test runtime

Экспериментальный test runtime MUST запускать UI, Users, Proxy и EventEditor в одном приложенческом контейнере и сохранять существующие публичные API-префиксы.

#### Scenario: Обращение к приложениям через UI gateway

- **WHEN** клиент вызывает UI, Users, Proxy или EventEditor через их существующие маршруты test gateway
- **THEN** запрос обслуживается соответствующим процессом внутри одно-контейнерного runtime

### Requirement: Изолировать эксперимент от штатного test runtime

Одно-контейнерный test runtime MUST использовать отдельные Compose project/network, test image, host port и logs volume и MUST NOT останавливать или изменять штатный test runtime.

#### Scenario: Запуск эксперимента параллельно штатному test окружению

- **WHEN** экспериментальный runtime собирается и запускается
- **THEN** штатные test containers, их volume и доступный host port остаются без изменений

### Requirement: Проверять жизнеспособность всех процессов

Test runtime MUST сообщать healthy только когда UI gateway и все три backend-процесса доступны для обслуживания.

#### Scenario: Backend-процесс завершается или недоступен

- **WHEN** любой backend-процесс внутри контейнера завершается или не отвечает
- **THEN** runtime не сообщает healthy

### Requirement: Сохранять внешние границы данных

Одно-контейнерный runtime MUST обращаться к существующей внешней тестовой MySQL через Proxy и MUST NOT создавать отдельную локальную БД или менять данные/схему в рамках запуска.

#### Scenario: Запуск с внешней тестовой БД

- **WHEN** Proxy запускается в экспериментальном runtime
- **THEN** он использует ту же настроенную тестовую MySQL, что и штатное тестовое окружение

### Requirement: Single-container runtime is the standard test target

Стандартный тестовый деплой Pelican MUST использовать single-container Compose, изолированные тестовые ресурсы и локальный образ `test-*:SemVer`, собранный из актуальных исходников. Семантическая версия тестового тега и аргумент сборки MUST браться из `pelican-container.version`. UI MUST быть доступен по документированному тестовому URL.

#### Scenario: Test deployment builds the current source

- **WHEN** выполняется тестовый деплой
- **THEN** Compose собирает локальный единый образ с тестовым префиксом и SemVer из канонического файла, затем запускает его без загрузки или повторной сборки на этапе `up`
