# Tasks

- [x] 1. Подготовить отдельные test-only Dockerfile/Compose и process supervisor для UI, Users, Proxy и EventEditor; штатное окружение не изменялось.
- [x] 2. Compose `config --quiet` и no-cache build образа `test-pelican-all-in-one:0.1.0` прошли. Первый deployment обнаружил CRLF у shell entrypoint и race старта Users/Proxy; файл нормализован в image build, supervisor ожидает Proxy readiness.
- [x] 3. Изолированный project `test-pelican-single` запущен на `http://localhost:7471`; единственный контейнер healthy. UI и `/usersApi/Info`, `/mysqlApi/Info`, `/eventEditorApi/info` вернули HTTP 200. Штатные четыре `test-pelican` контейнера продолжают работать без изменений.
- [x] 4. Строгая OpenSpec-валидация прошла. Эксперимент использует ту же внешнюю test MySQL; database CRUD/concurrency и FTP операции отдельно не проверялись. Образы не публиковались, production/stage не затрагивались.