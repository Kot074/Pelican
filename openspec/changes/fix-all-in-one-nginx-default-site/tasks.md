# Tasks

## 1. Nginx image fix

- [x] 1.1 Отключить стандартный Debian Nginx site через удаление symlink `/etc/nginx/sites-enabled/default`; Dockerfile diff проверен.
- [x] 1.2 Собрать `test-pelican-all-in-one:0.1.1`; `nginx -t` успешен, Debian default site отсутствует, активен Pelican `conf.d/default.conf`.
- [x] 1.3 Проверить изолированный локальный UI через Nginx: HTTP 200, title `PelicanUI`, `Welcome to nginx!` отсутствует. Backend smoke test с фиктивной MySQL остановлен ожидаемой ошибкой соединения и не использовался как успешная backend-проверка.

## 2. Docker Hub и Dockhost rollout

- [x] 2.1 После согласования опубликовать `kot074/pelican-all-in-one:0.1.1` и `:latest`; оба push успешны, manifests подтверждены, linux/amd64 digest совпадает.
- [x] 2.2 Обновить альтернативный Dockhost manifest на `0.1.1`; diff проверен, секреты остаются ссылками на Dockhost variables.
- [x] 2.3 Проверить обязательные Dockhost variable names без значений, применить manifest; контейнер и оба route ready, custom и dynamic domains возвращают HTTP 200 с PelicanUI без default Nginx welcome page.