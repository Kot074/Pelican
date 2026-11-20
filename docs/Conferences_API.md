# API конференций

Шлюз направляет `/conferencesApi/` в Pelican.Conferences на порт 7408. Сервис передаёт запросы в Pelican.Proxy по `ProxyService__BaseUrl`. Proxy проверяет Bearer-токен, применяет миграцию хранилища PelicanData при запуске и выполняет операции в MySQL. Чтение доступно активным пользователям, изменение — роли Admin.

| Метод | Путь через шлюз | Назначение |
|---|---|---|
| GET | `/conferencesApi/info` | Проверка запуска |
| GET | `/conferencesApi/conferences/templates/paper-receipt` | Получение общего шаблона «Прием доклада» |
| PUT | `/conferencesApi/conferences/templates/paper-receipt` | Сохранение общего шаблона «Прием доклада» |
| GET | `/conferencesApi/conferences?archived=false` | Список по статусу |
| GET | `/conferencesApi/conferences/{id}` | Название и статус конференции |
| POST | `/conferencesApi/conferences` | Создание активной конференции с полем `name` |
| PUT | `/conferencesApi/conferences/{id}` | Переименование конференции с полем `name` |
| DELETE | `/conferencesApi/conferences/{id}` | Удаление конференции и всех её докладов |
| PUT | `/conferencesApi/conferences/{id}/status` | Установка статуса из поля `archived` |
| GET | `/conferencesApi/conferences/{id}/papers` | Доклады конференции |
| POST | `/conferencesApi/conferences/{id}/papers` | Создание доклада |
| PUT | `/conferencesApi/conferences/{id}/papers/{paperId}` | Редактирование доклада |
| DELETE | `/conferencesApi/conferences/{id}/papers/{paperId}` | Удаление доклада активной конференции |

Переименование и удаление доступны администратору для активных конференций. Имя после удаления пробелов по краям должно быть непустым, длина входного значения ограничена 255 символами. Обе операции возвращают HTTP 204 при успехе, HTTP 403 при отсутствии права записи, HTTP 404, если конференция не существует, и HTTP 409, если конференция находится в архиве. Удаление конференции каскадно удаляет её доклады.

Обе операции с шаблоном требуют роли Admin. GET возвращает документ в формате Quill Delta с массивом `operations`. Пустой шаблон содержит пустой массив. PUT принимает документ такого же формата, разрешает текстовые операции `insert` с необязательным объектом `attributes` и возвращает HTTP 204 при успехе. Максимальный размер запроса составляет 256 КиБ. Сохранение заменяет общий шаблон целиком.

Тело запроса записи доклада содержит `incomingNumber`, `authorId`, `coauthors` (массив GUID), `title`, `section`, `pages`, `phone`, `receivedAt` (ISO 8601 с часовым поясом), `costs` (словарь чисел) и `noPrintedCopy` (признак «Печатный вариант не требуется», по умолчанию `false`). При создании пустой или отсутствующий `incomingNumber` назначается сервером: максимальный положительный целочисленный номер выбранной конференции плюс один, либо `1`, если таких номеров нет. При редактировании номер необходимо передать. Справочник участников доступен через `/consumersApi/consumers/page` и карточку клиента по GUID.

Ключи стоимости — `payment2` (тариф за страницу), `certificate`, `diploma`, `shipping`, `program`, `digital`, `contest`, `coauthorParticipation`, `medal`, `agreement`, `sms`. Пропущенная стоимость равна нулю. В ответе `pricing.pageCost` — тариф, умноженный на `pages`; `pricing.total` — стоимость страниц плюс все суммы услуг, включая СМС и общую стоимость участия соавторов. Признак `noPrintedCopy` не влияет на расчёт. Ответ также включает имя обработавшего. Дата оплаты хранится отдельно, начальное значение пустое.

Попытка изменить архивный доклад или использовать занятый входящий номер возвращает HTTP 409.
