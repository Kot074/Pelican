# Pelican.Consumers

UI доступен на странице `/consumers`. Префикс API через nginx — `/consumersApi/`. В едином контейнере Consumers слушает порт 7407 и использует настроенные для контейнера адреса `UsersService__BaseUrl` и `ProxyService__BaseUrl`.

| Метод | Маршрут сервиса | Результат |
|---|---|---|
| GET | `/api/info` | Имя, версия, описание и время сервиса |
| GET | `/api/info/logs/{date}` | Дневной лог за дату в формате `yyyy-MM-dd`, либо 404 |
| GET | `/api/consumers?search=...` | Список карточек |
| GET | `/api/consumers/{id}` | Карточка или 404 |
| POST | `/api/consumers` | Созданная карточка и 201 |
| PUT | `/api/consumers/{id}` | Обновлённая карточка или 404 |
| DELETE | `/api/consumers/{id}` | 204 или 404 |

Для всех операций кроме GET `/api/info` нужен Bearer JWT. Consumers проверяет токен через Users. Proxy хранит карточки и телефоны в MySQL и применяет миграцию `AddConsumerStorage` при запуске.

Для записи передавайте `lastName`, `firstName`, `email` и непустой массив `phones`. Текстовые поля принимают до 255 символов, номер телефона — до 64. При недопустимых данных API возвращает 400. Остальные поля — `patronymic`, `academicDegree`, `academicTitle`, `workplace`, `position`, `country`, `postalCode`, `region`, `city`, `street`, `houseNumber`, `apartmentNumber` и `recipient`. GUID создаёт сервис и возвращает как `id`.

Поиск выполняется по частичному совпадению без учёта регистра по текстовым полям, включая каждый телефон. Пустая строка возвращает весь список.

Поле `primaryPhoneIndex` задаёт индекс основного телефона в массиве `phones`, начиная с нуля. Если поле пропущено, используется первый номер. Индекс вне массива возвращает 400.

## Импорт клиентов из SQL Server

Команду запускают из корня репозитория. Перед запуском передайте строки подключения через переменные окружения `PELICAN_LEGACY_SQLSERVER` (база 1gb_tigr) и `ConnectionStrings__MySQL` (целевой каталог Pelican).

```powershell
dotnet run --project Pelican.Proxy/Pelican.Proxy -- import-legacy-consumers --preview
```

Предварительный отчёт не меняет базы. Он выводит исходные ключи и имена полей отклонённых записей, а последняя строка содержит счётчики total, ready, saved, skipped и rejected. Результат сверяется по сумме категорий.

Для согласованного переноса убедитесь, что выбрана нужная база и применена миграция AddLegacyConsumerMapping. Используйте ту же команду с параметром `--apply`. При повторе сопоставление по dbo.uch.schet защищает уже перенесённые карточки от повторной записи.

Для постраничного списка используйте GET /api/consumers/page?search=...&page=1.
Ответ содержит items, page, pageCount и total. Размер страницы — 50 карточек.
Порядок — фамилия, имя, GUID. Если запрошенная страница больше последней, возвращается последняя доступная страница.
