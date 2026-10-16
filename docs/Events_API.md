# Pelican.Events API Documentation

**Версия:** 0.6.0
**Базовый URL:** `http://localhost:7404`
**Аутентификация:** JWT Bearer Token (кроме `/api/info`)

---

## Содержание

- [Авторизация](#авторизация)
- [InfoController](#infocontroller)
  - [GET /api/info](#get-apilnfo)
  - [GET /api/info/logs/{date}](#get-apilnlogsdate)
- [EventsController](#eventscontroller)
  - [GET /api/events](#get-apievents)
  - [GET /api/events/{categoryId}](#get-apieventscategoryid)
  - [POST /api/events](#post-apievents)
  - [PUT /api/events/{categoryId}](#put-apieventscategoryid)
  - [DELETE /api/events/{categoryId}](#delete-apieventscategoryid)
- [SectionsController](#sectionscontroller)
  - [GET /api/sections](#get-apisections)
  - [GET /api/sections/{id}](#get-apisectionsid)
  - [POST /api/sections](#post-apisections)
  - [PUT /api/sections/{id}](#put-apisectionsid)
  - [DELETE /api/sections/{id}](#delete-apisectionsid)
- [CategoriesController](#categoriescontroller)
  - [GET /api/categories](#get-apicategories)
  - [GET /api/categories/{id}](#get-apicategoryid)
  - [POST /api/categories](#post-apicategories)
  - [PUT /api/categories/{id}](#put-apicategoryid)
  - [DELETE /api/categories/{id}](#delete-apicategoryid)
- [FilesController](#filescontroller)
  - [POST /api/files/upload](#post-apifilesupload)
- [FileNamesController](#filenamescontroller)
  - [GET /api/FileNames](#get-apifilenames)
  - [GET /api/FileNames/{id}](#get-apifilenamesid)
  - [POST /api/FileNames](#post-apifilenames)
  - [PUT /api/FileNames/{id}](#put-apifilenamesid)
  - [DELETE /api/FileNames/{id}](#delete-apifilenamesid)
- [DTO Reference](#dto-reference)

---

## Авторизация

Все запросы, кроме `/api/info/*`, требуют передачу JWT токена в заголовке:

```
Authorization: Bearer {token}
```

Токен получается от Users-сервиса через `POST /api/Login` (телефон + пароль).

---

## InfoController

### GET /api/info

Получение информации о сервисе. Доступно без авторизации.

**Ответ 200 OK:**

```json
{
  "name": "Pelican.Events",
  "version": "0.6.0",
  "description": "Event management service for Pelican platform",
  "timestamp": "2026-09-29T10:00:00.000Z"
}
```

### GET /api/info/logs/{date}

Получение файла логов за указанную дату. Доступно без авторизации.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| date | string | Дата в формате yyyy-MM-dd (regex: `^\d{4}-\d{2}-\d{2}$`) |

**Пример запроса:**
```http
GET /api/info/logs/2026-09-29
```

**Ответ 200 OK:**
Возвращает файл `log-20260929.txt` как вложение с типом `text/plain`:

```
2026-09-29 10:00:00.000 +0300 [Information] [Pelican.Events] Starting Pelican.Events service
```

**Ответ 404:**
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404,
  "traceId": "00-abc123..."
}
```

---

## EventsController

### Описание

Контроллер для CRUD-операций с мероприятиями. Все запросы проксируются к VectorMySQLProxy с прокидыванием JWT-токена.

**Важно:**
- Мероприятие хранится в `jos_categories`
- ContentItems — записи в `jos_content`, привязанные к категории через `CatId`
- При обновлении мероприятия старые ContentItems удаляются, если их нет в запросе

### GET /api/events

Получение списка всех мероприятий.

**Ответ 200 OK:**

```json
[
  {
    "sectionId": 21,
    "categoryId": 280,
    "contentItems": [
      {
        "id": 3343,
        "title": "Приказ о проведении конкурса",
        "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
      },
      {
        "id": 3342,
        "title": "Титульный лист и сопроводительное письмо",
        "fileUrl": "images/konkursi/GoldenAutumn-6/title.doc"
      }
    ]
  }
]
```

### GET /api/events/{categoryId}

Получение мероприятия по ID категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| categoryId | int | ID категории (мероприятия) |

**Пример запроса:**
```http
GET /api/events/280
```

**Ответ 200 OK:**
```json
{
  "sectionId": 21,
  "categoryId": 280,
  "contentItems": [
    {
      "id": 3343,
      "title": "Приказ о проведении конкурса",
      "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
    }
  ]
}
```

**Ответ 404:** Мероприятие не найдено.

### POST /api/events

Создание нового мероприятия. Автоматически создаётся новая категория с переданным `title`.

**Тело запроса:**

```json
{
  "title": "Научная конференция 2026",
  "sectionId": 21,
  "contentItems": [
    {
      "title": "Приказ о проведении конкурса",
      "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
    },
    {
      "title": "Титульный лист и сопроводительное письмо",
      "fileUrl": "images/konkursi/GoldenAutumn-6/title.doc"
    }
  ]
}
```

> **Примечание:**
> - `Title` — обязательное поле, не может быть пустым
> - `categoryId` возвращается в ответе с ID созданной категории
> - `PublishUp` для ContentItems устанавливается в текущую дату
> - `PublishDown` устанавливается в максимальную дату
> - `Ordering` для элементов контента устанавливается в соответствии с их индексом в списке

**Ответ 201 Created:**
```json
{
  "sectionId": 21,
  "categoryId": 500,
  "contentItems": [
    {
      "id": 5001,
      "title": "Приказ о проведении конкурса",
      "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
    },
    {
      "id": 5002,
      "title": "Титульный лист и сопроводительное письмо",
      "fileUrl": "images/konkursi/GoldenAutumn-6/title.doc"
    }
  ]
}
```

**Ответ 400:** Title is required

### PUT /api/events/{categoryId}

Обновление мероприятия по ID категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| categoryId | int | ID категории (мероприятия) |

**Тело запроса:**

```json
{
  "sectionId": 22,
  "categoryTitle": "Обновлённое название категории",
  "contentItems": [
    {
      "id": 5001,
      "title": "Приказ о проведении конкурса (обновлённый)",
      "fileUrl": "images/konkursi/GoldenAutumn-7/order-114.pdf"
    },
    {
      "title": "Новый документ",
      "fileUrl": "images/konkursi/GoldenAutumn-7/new-doc.pdf"
    }
  ]
}
```

> **Примечание:** `title` и `categoryId` **не требуются** — мероприятие находится по `categoryId` в URL, категория уже связана.

**Логика обновления контента:**
1. Элементы с `Id > 0` — обновляются (Title, FileUrl, Ordering)
2. Элементы с `Id = 0` или без Id — создаются как новые записи
3. Существующие элементы, которых нет в списке — **удаляются**
4. `Ordering` устанавливается в соответствии с индексом в списке

**Важно:** При указании `categoryTitle` происходит обновление категории. Если обновление категории не удалось — весь процесс откатывается и возвращается ошибка клиенту.

**Ответ 200 OK:** Обновлённое мероприятие.
**Ответ 404:** Мероприятие не найдено.

### DELETE /api/events/{categoryId}

Удаление мероприятия по ID категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| categoryId | int | ID категории (мероприятия) |

**Пример запроса:**
```http
DELETE /api/events/280
```

**Ответ 204 No Content:** Успешное удаление.
**Ответ 404:** Мероприятие не найдено.

---

## SectionsController

### Описание

Контроллер для CRUD-операций с разделами, помеченными `event_editor`. Все запросы проксируются к VectorMySQLProxy с прокидыванием JWT-токена.

### GET /api/sections

Получение списка всех ��азделов.

**Ответ 200 OK:**

```json
[
  {
    "id": 1,
    "title": "Конкурсы",
    "description": "Раздел конкурсных мероприятий"
  },
  {
    "id": 2,
    "title": "Конференции",
    "description": "Раздел научных конференций"
  }
]
```

### GET /api/sections/{id}

Получение раздела по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Пример запроса:**
```http
GET /api/sections/1
```

**Ответ 200 OK:**
```json
{
  "id": 1,
  "title": "Конкурсы",
  "description": "Раздел конкурсных мероприятий"
}
```

**Ответ 404:** Раздел не найден.

### POST /api/sections

Создание нового раздела.

**Тело запроса:**

```json
{
  "title": "Новый раздел",
  "description": "Описание нового раздела"
}
```

> **Примечание:**
> - `title` — обязательное поле, не может быть пустым

**Ответ 201 Created:**
```json
{
  "id": 10,
  "title": "Новый раздел",
  "description": "Описание нового раздела"
}
```

**Ответ 400:** Title is required

### PUT /api/sections/{id}

Обновление раздела по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Тело запроса:**

```json
{
  "title": "Обновлённое название",
  "description": "Обновлённое описание"
}
```

**Ответ 200 OK:** Обновлённый раздел.
**Ответ 404:** Раздел не найден.

### DELETE /api/sections/{id}

Удаление раздела по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Пример запроса:**
```http
DELETE /api/sections/1
```

**Ответ 204 No Content:** Успешное удаление.
**Ответ 404:** Раздел не найден.

---

## CategoriesController

### Описание

Контроллер для CRUD-операций с категориями. Все запросы проксируются к VectorMySQLProxy с прокидыванием JWT-токена.

**Важно:** Для Events-сервиса имеют значение только поля `Id` и `Title`.

### GET /api/categories

Получение списка всех категорий.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| section | int? | ID раздела для фильтрации (необязательный) |

**Ответ 200 OK (все категории):**

```json
[
  {
    "id": 280,
    "title": "Золотая осень 2026"
  },
  {
    "id": 281,
    "title": "Весенний конкурс"
  }
]
```

**Ответ 200 OK (категории по разделу, отсортированные по алфавиту):**

```json
[
  {
    "id": 281,
    "title": "Весенний конкурс"
  },
  {
    "id": 280,
    "title": "Золотая осень 2026"
  }
]
```

> **Примечание:** При указании `section` фильтрация выполняется на стороне прокси (VectorMySQLProxy поддерживает фильтрацию по параметру `section`).

### GET /api/categories/{id}

Получение категории по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Пример запроса:**
```http
GET /api/categories/280
```

**Ответ 200 OK:**
```json
{
  "id": 280,
  "title": "Золотая осень 2026"
}
```

**Ответ 404:** Категория не найдена.

### POST /api/categories

Создание новой категории.

**Тело запроса:**

```json
{
  "title": "Новая категория",
  "sectionId": 21
}
```

> **Примечание:**
> - `title` — обязательное поле, не может быть пустым
> - `sectionId` — ID раздела, к которому создаётся категория

**Ответ 201 Created:**
```json
{
  "id": 500,
  "title": "Новая категория"
}
```

**Ответ 400:** Title is required

### PUT /api/categories/{id}

Обновление категории по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Тело запроса:**

```json
{
  "title": "Обновлённое название"
}
```

**Ответ 200 OK:** Обновлённая категория.
**Ответ 404:** Категория не найдена.

### DELETE /api/categories/{id}

Удаление категории по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Пример запроса:**
```http
DELETE /api/categories/280
```

**Ответ 204 No Content:** Успешное удаление.
**Ответ 404:** Категория не найдена.

---

## FilesController

### Описание

Контроллер для загрузки файлов через VectorFTPProxy. Файлы сохраняются по пути `/images/pelican/<yyyy-MM-dd>/<нормализованное_название>`.

**Нормализация имени файла:**
- Кириллица → транслитерация (Latin)
- Пробелы → знак `-`
- Спецсимволы → удаляются
- Пример: `Мой документ.pdf` → `Moy-dokument.pdf`

### POST /api/files/upload

Загрузка файла.

**Тело запроса:** `multipart/form-data`
- `file` — файл для загрузки

**Пример запроса:**
```http
POST /api/files/upload
Content-Type: multipart/form-data
Authorization: Bearer {token}

file: Мой документ.pdf
```

**Ответ 200 OK:**
```json
{
  "filePath": "/images/pelican/2026-09-30/Moy-dokument.pdf",
  "fileName": "Moy-dokument.pdf"
}
```

**Ответ 400:** Файл не указан или имя файла пустое
**Ответ 500:** Ошибка загрузки через FTP

**Логика:**
1. Проверить наличие файла в запросе
2. Нормализовать имя файла (транслитерация + пробелы → `-`)
3. Сформировать путь `/images/pelican/<yyyy-MM-dd>/<normalizedName>`
4. Отправить файл на VectorFTPProxy (`POST /api/files?path=...`)
5. Вернуть путь к файлу

**Важно:** VectorFTPProxy требует JWT-токен в заголовке Authorization. Токен прокидывается автоматически из запроса клиента.

---

## FileNamesController

### Описание

Контроллер для управления записями таблиц FileNames в PostgreSQL. Использует EF Core через `ApplicationDbContext`.

### GET /api/FileNames

Получение списка всех записей.

**Ответ 200 OK:**

```json
[
  {
    "id": 1,
    "name": "order-113.pdf",
    "createdAt": "2026-10-06T10:00:00.000Z",
    "updatedAt": "2026-10-06T10:00:00.000Z"
  },
  {
    "id": 2,
    "name": "title.doc",
    "createdAt": "2026-10-06T11:00:00.000Z",
    "updatedAt": "2026-10-06T11:00:00.000Z"
  }
]
```

### GET /api/FileNames/{id}

Получение записи по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID записи |

**Пример запроса:**
```http
GET /api/FileNames/1
```

**Ответ 200 OK:**
```json
{
  "id": 1,
  "name": "order-113.pdf",
  "createdAt": "2026-10-06T10:00:00.000Z",
  "updatedAt": "2026-10-06T10:00:00.000Z"
}
```

**Ответ 404:** Запись не найдена.

### POST /api/FileNames

Создание новой записи.

**Тело запроса:**

```json
{
  "name": "new-document.pdf"
}
```

**Ответ 201 Created:**
```json
{
  "id": 3,
  "name": "new-document.pdf",
  "createdAt": "2026-10-06T12:00:00.000Z",
  "updatedAt": "2026-10-06T12:00:00.000Z"
}
```

### PUT /api/FileNames/{id}

Обновление записи по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID записи |

**Тело запроса:**

```json
{
  "name": "updated-document.pdf"
}
```

**Ответ 200 OK:** Обновлённая запись.
**Ответ 404:** Запись не найдена.

### DELETE /api/FileNames/{id}

Удаление записи по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID записи |

**Пример запроса:**
```http
DELETE /api/FileNames/1
```

**Ответ 204 No Content:** Успешное удаление.
**Ответ 404:** Запись не найдена.

---

## DTO Reference

### EventDto

```json
{
  "sectionId": 21,
  "categoryId": 280,
  "contentItems": [
    {
      "id": 3343,
      "title": "Приказ о проведении конкурса",
      "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
    }
  ]
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| sectionId | int | ID раздела |
| categoryId | int | ID категории (мероприятия) |
| contentItems | ContentItemDto[] | Массив элементов контента |

### EventCreateDto

```json
{
  "title": "Научная конференция 2026",
  "sectionId": 21,
  "contentItems": [
    {
      "title": "Приказ о проведении конкурса",
      "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
    }
  ]
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| title | string | **Обязательное.** Название мероприятия |
| sectionId | int | ID раздела |
| contentItems | ContentItemDto[] | Массив элементов контента |

### EventUpdateDto

```json
{
  "sectionId": 22,
  "categoryTitle": "Обновлённое название категории",
  "contentItems": [
    {
      "id": 5001,
      "title": "Обновлённый документ",
      "fileUrl": "images/konkursi/GoldenAutumn-7/new-doc.pdf"
    }
  ]
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| sectionId | int? | ID раздела (необязательный) |
| categoryTitle | string? | Название категории (опционально, при обновлении меняет категорию) |
| contentItems | ContentItemDto[] | Массив элементов контента |

> **Примечание:** При указании `categoryTitle` происходит обновление названия категории в `jos_categories`. Если обновление категории не удалось — весь процесс откатывается.

### ContentItemDto

```json
{
  "id": 3343,
  "title": "Приказ о проведении конкурса",
  "fileUrl": "images/konkursi/GoldenAutumn-6/order-113.pdf"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| id | int | ID элемента (0 = новый) |
| title | string | Название |
| fileUrl | string | URL файла |

### SectionDto

```json
{
  "id": 1,
  "title": "Конкурсы",
  "description": "Раздел конкурсных мероприятий"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| id | int | ID раздела |
| title | string | Название раздела |
| description | string | Описание раздела |

### SectionCreateDto

```json
{
  "title": "Новый раздел",
  "description": "Описание нового раздела"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| title | string | **Обязательное.** Название раздела |
| description | string | Описание раздела |

### SectionUpdateDto

```json
{
  "title": "Обновлённое название",
  "description": "Обновлённое описание"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| title | string | Название раздела |
| description | string | Описание раздела |

### CategoryDto

```json
{
  "id": 280,
  "title": "Золотая осень 2026",
  "sectionId": 21
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| id | int | ID категории |
| title | string | Название категории |
| sectionId | int | ID раздела |

### CategoryCreateDto

```json
{
  "title": "Новая категория",
  "sectionId": 21
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| title | string | **Обязательное.** Название категории |
| sectionId | int | ID раздела, к которому создаётся категория |

### CategoryUpdateDto

```json
{
  "title": "Обновлённое название"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| title | string | Название категории |

### InfoResponse

```json
{
  "name": "Pelican.Events",
  "version": "0.6.0",
  "description": "Event management service for Pelican platform",
  "timestamp": "2026-09-29T10:00:00.000Z"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| name | string | Имя сервиса |
| version | string | Версия сервиса |
| description | string | Описание |
| timestamp | DateTime | Временная метка |

### FileNameDto

```json
{
  "id": 1,
  "name": "order-113.pdf",
  "createdAt": "2026-10-06T10:00:00.000Z",
  "updatedAt": "2026-10-06T10:00:00.000Z"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| id | int | ID записи |
| name | string | Имя файла |
| createdAt | DateTime | Дата создания |
| updatedAt | DateTime? | Дата обновления |

### FileNameCreateDto

```json
{
  "name": "new-document.pdf"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| name | string | **Обязательное.** Имя файла |

### FileNameUpdateDto

```json
{
  "name": "updated-document.pdf"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| name | string | Имя файла |

### FileUploadResponse

```json
{
  "filePath": "/images/pelican/2026-09-30/Moy-dokument.pdf",
  "fileName": "Moy-dokument.pdf"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| filePath | string | Путь к файлу (/images/pelican/yyyy-MM-dd/filename) |
| fileName | string | Нормализованное имя файла |

---

## CORS

Сервис использует политику `PelicanPolicy`, которая разрешает:
- Любые источники (`AllowAnyOrigin`)
- Любые методы (`AllowAnyMethod`)
- Любые заголовки (`AllowAnyHeader`)

---

## Ошибки

| Код | Описание |
|-----|----------|
| 400 | Неверный запрос (например, пустой title) |
| 401 | Неавторизован (отсутствует или невалидный JWT токен) |
| 404 | Ресурс не найден |
| 500 | Внутренняя ошибка сервера |

---

## Swagger UI

API-документация доступна по адресу `http://localhost:7404/swagger` в режиме Development.
