# Spec Delta

## Purpose

Определяет поведение одно-контейнерного Dockhost runtime: корневой публичный HTTP-маршрут должен показывать интерфейс Pelican, а API-маршруты должны продолжать обслуживаться соответствующими backend-процессами.

## ADDED Requirements

### Requirement: Предоставлять UI и backend Pelican одним контейнером

Альтернативное Dockhost-развёртывание MUST обслуживать UI, Users, Proxy и EventEditor одним Pelican app-container, сохранять действующие публичные HTTP-префиксы и отдавать Pelican UI для корневого HTTP-маршрута вместо страницы приветствия базового Nginx.

#### Scenario: Запросы через публичный UI gateway

- **WHEN** пользователь обращается к UI, Users, MySQL/FTP Proxy или EventEditor через домен проекта
- **THEN** запрос обслуживает соответствующее приложение внутри единого контейнера

#### Scenario: Корневой маршрут открывает Pelican UI

- **WHEN** браузер запрашивает `/` через публичный маршрут Dockhost
- **THEN** ответ содержит Pelican UI и не содержит стандартную страницу `Welcome to nginx!`