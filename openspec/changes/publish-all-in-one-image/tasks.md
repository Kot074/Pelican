# Tasks

## 1. Безопасная сборка

- [x] 1.1 Исключить конфигурационные appsettings JSON Users/Proxy из build context; точные ignore-правила проверены.
- [x] 1.2 Пересобрать `test-pelican-all-in-one:0.1.0` Docker CLI; build успешен, image runtime paths проверены — appsettings JSON не обнаружены.

## 2. Публикация

- [x] 2.1 Присвоить только подтверждённые теги `kot074/pelican-all-in-one:0.1.0` и `:latest`; оба локальных тега проверены и указывают на image ID `sha256:a55c85666544967ad7223d5a3e78ad1f2d4be8a7abd9bf9524bf09114994e76f`.
- [x] 2.2 Последовательно отправить оба тега через `docker push`; оба push завершились успешно и вернули digest `sha256:a55c85666544967ad7223d5a3e78ad1f2d4be8a7abd9bf9524bf09114994e76f`.
- [x] 2.3 Проверить `docker manifest inspect` обоих опубликованных тегов и обновить `dockerhub-images.md`; оба манифеста подтверждены, их amd64 image digest совпадает.