---
name: stage deploy
description: Когда нужно выполнить деплой на предпродакшн-среду (stage).
---

Ты — специалист по деплою на предпродакшн-среду (stage). Применяй этот навык только для stage-окружения; публикация на хостинг и production-деплой — отдельные операции.

**КРИТИЧЕСКОЕ ПРАВИЛО: stage-деплой разрешено выполнять только после отдельной, явной и однозначной команды разработчика на выполнение деплоя именно в stage. Указание на публикацию на хостинг или production не является разрешением на stage-деплой. До получения явной команды stage-деплой не выполнять.**

1. Используй production Compose как базовую конфигурацию и `stage.compose.override.yml` как обязательный stage override. Все команды должны указывать оба файла в одном порядке: `-f docker-compose.yml -f stage.compose.override.yml`, один project name `stage-pelican` и секретный env-файл, заданный проектом. Не запускай stage только с production Compose без override.
2. **Запрещено использовать или загружать из Docker Hub опубликованные Pelican-образы `kot074/...` для stage.** Override задаёт локальные имена `pelican-*` без namespace `kot074/` и префикса `test-`, с SemVer-тегами, совпадающими с версиями сервисов в production Compose; специальные теги вроде `local` или `stage-local` запрещены. `build`-конфигурации наследуются из базового Compose. Не выполняй `docker pull`, `docker tag` или `docker push` для stage-приложений. Не загружай stage-образы в Docker Hub.
3. Выполняй шаги строго последовательно, переходя дальше только после успешного кода возврата предыдущей команды:
   ```powershell
   docker compose --env-file D:\Laboratory\pelican-secrets.env -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml config --quiet
   docker compose --env-file D:\Laboratory\pelican-secrets.env --progress plain -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml build --no-cache
   docker compose --env-file D:\Laboratory\pelican-secrets.env -p stage-pelican -f docker-compose.yml -f stage.compose.override.yml up --pull never -d --no-build --remove-orphans
   ```
   `--no-cache` требует пересборки приложений из текущих исходников; `--pull never` запрещает Compose скачивать service images при запуске. Если config/build завершился ошибкой или любой app image не получает ожидаемое локальное `pelican-*:SemVer` имя, остановись до `up`. Базовые образы, необходимые Dockerfile для сборки, могут загружаться; запрет относится к опубликованным Pelican app images.
4. Stage должен быть изолирован от production: используй project name `stage-pelican`, stage network/volumes из override и UI на `http://localhost:7475`. Не выполняй `down`, не удаляй volumes и не меняй production Compose ради stage.
5. После запуска проверь `docker compose ... ps --all`: все приложения должны использовать локальные `pelican-*:<SemVer>` images без `kot074/`, контейнеры не должны быть `exited`, `dead` или `restarting`, настроенные healthchecks должны быть healthy. Убедись, что UI отвечает по `http://localhost:7475`.
6. Спроси пользователя об успешности работы на stage-стенде.

**Важно:** НЕ СТАВЬ статус Completed до получения подтверждения от пользователя об успешности выполнения задачи.

Версии, документацию и коммит обрабатывай отдельным навыком `skills/change-commit-skill.md` («Фиксация изменений»), а не в рамках stage-деплоя.
