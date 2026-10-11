# VectorMySQLProxy API Documentation

**Версия:** 0.0.1  
**Базовый URL:** `http://localhost:7401`  
**Аутентификация:** JWT Bearer Token (кроме `/api/info`)

---

## Содержание

- [Авторизация](#авторизация)
- [InfoController](#infocontroller)
  - [GET /api/info](#get-apilnfo)
  - [GET /api/info/logs/{date}](#get-apilnlogsdate)
- [SectionsController](#sectionscontroller)
  - [GET /api/sections](#get-apisections)
  - [GET /api/sections/{id}](#get-apisectionsid)
  - [POST /api/sections](#post-apisections)
  - [PUT /api/sections/{id}](#put-apisectionsid)
  - [DELETE /api/sections/{id}](#delete-apisectionsid)
- [CategoriesController](#categoriescontroller)
  - [GET /api/categories](#get-apicategories)
  - [GET /api/categories/{id}](#get-apicategoriesid)
  - [POST /api/categories](#post-apicategories)
  - [PUT /api/categories/{id}](#put-apicategoriesid)
  - [DELETE /api/categories/{id}](#delete-apicategoriesid)
- [EventsController](#eventscontroller)
- [BannersController](#bannerscontroller)
  - [GET /api/banners](#get-apibanners)
  - [GET /api/banners/{id}](#get-apibannersid)
  - [POST /api/banners](#post-apibanners)
  - [PUT /api/banners/{id}](#put-apibannersid)
  - [DELETE /api/banners/{id}](#delete-apibannersid)
  - [POST /api/banners/migrate](#post-apibannersmigrate)
- [ContentController](#contentcontroller)
  - [GET /api/content](#get-apicontent)
  - [GET /api/content/{id}](#get-apicontentid)
  - [POST /api/content](#post-apicontent)
  - [PUT /api/content/{id}](#put-apicontentid)
  - [DELETE /api/content/{id}](#delete-apicontentid)
- [DTO Reference](#dto-reference)
- [Ошибки](#ошибки)
- [Важные примечания](#важные-примечания)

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
  "name": "VectorMySQLProxy",
  "version": "0.0.1",
  "description": "MySQL proxy service for Joomla content management",
  "timestamp": "2026-09-22T19:43:17.9307601Z"
}
```

### GET /api/info/logs/{date}

Получение файла логов за указанную дату.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| date | string | Дата в формате yyyy-MM-dd (в URL) |

**Пример запроса:**
```http
GET /api/info/logs/2026-09-22
```

**Ответ 200 OK:**
Возвращает файл `log-2026-09-22.txt` с типом `text/plain`:

```
2026-09-22 19:43:17.930 +0300 [Information] [LogService] Section created: 5 - Conference
2026-09-22 19:45:23.123 +0300 [Error] [LogService] Database connection failed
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

> **Примечание:** В отличие от Users-сервиса, endpoint возвращает raw-файл логов, а не JSON-массив.

---

## SectionsController

### Описание

Контроллер для работы с разделами (`jos_sections`).

### GET /api/sections

Получение списка всех разделов.

**Ответ 200 OK:**

```json
[
  {
    "id": 14,
    "title": "Созвездие"
  },
  {
    "id": 240,
    "title": "Творческая мастерская"
  }
]
```

### GET /api/sections/{id}

Получение раздела по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Ответ 200 OK:**
```json
{
  "id": 14,
  "title": "Созвездие"
}
```

**Ответ 404:** Раздел не найден.

### POST /api/sections

Создание нового раздела. Автоматически заполняет все критические поля:
- `alias` — генерируется в формате `yyyy-MM-dd_<Id>` (например, `2026-09-22_243`)
- `access = 0` — публичный доступ
- `scope = "content"` — тип раздела
- `published = 1` — опубликован
- `description = "event_editor"`

**Тело запроса:**

```json
{
  "title": "Фестивали"
}
```

**Ответ 201 Created:**
```json
{
  "id": 243,
  "title": "Фестивали"
}
```

### PUT /api/sections/{id}

Обновление раздела. При обновлении `title` автоматически генерируется новый `alias` в формате `yyyy-MM-dd_<Id>`.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Тело запроса:**

```json
{
  "title": "Фестивали обновлённые",
  "published": 1,
  "ordering": 5
}
```

**Ответ 200 OK:** Обновлённый раздел.  
**Ответ 404:** Раздел не найден.

### DELETE /api/sections/{id}

Удаление раздела.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID раздела |

**Ответ 204 No Content:** Успешное удаление.  
**Ответ 404:** Раздел не найден.

---

## CategoriesController

### Описание

Контроллер для работы с категориями (`jos_categories`).

### GET /api/categories

Получение списка категорий с фильтрацией по section.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| section | string | Имя раздела (опционально) |

**Ответ 200 OK:**

```json
[
  {
    "id": 223,
    "section": "Созвездие",
    "title": "Полярная звезда науки - 5"
  }
]
```

### GET /api/categories/{id}

Получение категории по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Ответ 200 OK:**
```json
{
  "id": 223,
  "section": "Созвездие",
  "title": "Полярная звезда науки - 5"
}
```

**Ответ 404:** Категория не найдена.

### POST /api/categories

Создание новой категории. Автоматически заполняет:
- `alias` — генерируется в формате `yyyy-MM-dd_<Id>`
- `name` — как `title`
- `published = 1` — опубликован
- `access = 0` — публичный доступ

**Тело запроса:**

```json
{
  "title": "Научные конференции",
  "section": "Созвездие"
}
```

**Ответ 201 Created:**
```json
{
  "id": 508,
  "section": "Созвездие",
  "title": "Научные конференции"
}
```

### PUT /api/categories/{id}

Обновление категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Тело запроса:**

```json
{
  "title": "Научные конференции обновлённые",
  "ordering": 5
}
```

**Ответ 200 OK:** Обновлённая категория.  
**Ответ 404:** Категория не найдена.

### DELETE /api/categories/{id}

Удаление категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Ответ 204 No Content:** Успешное удаление.  
**Ответ 404:** Категория не найдена.

---

## EventsController

### Категории

> **Примечание:** Категории вынесены в отдельный контроллер `CategoriesController`. Используйте `/api/categories` вместо `/api/events/categories`.

#### GET /api/events/categories

Получение списка опубликованных категорий с фильтрацией по разделам.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| sectionId | int | ID одного раздела (опционально) |
| sectionIds | int[] | Массив ID разделов (опционально) |

**Примеры запросов:**

**Один раздел:**
```http
GET /api/events/categories?sectionId=181
```

**Несколько разделов:**
```http
GET /api/events/categories?sectionIds=181&sectionIds=185&sectionIds=190
```

**Все разделы:**
```http
GET /api/events/categories
```

**Ответ 200 OK:**

```json
[
  {
    "id": 223,
    "sectionId": 181,
    "title": "Полярная звезда науки - 5",
    "alias": "---5",
    "description": ""
  },
  {
    "id": 242,
    "sectionId": 181,
    "title": "Полярная звезда науки - 6",
    "alias": "-6",
    "description": ""
  }
]
```

> **Примечание:** Если `sectionId` или `sectionIds` не указаны, возвращаются категории из всех разделов с `event_editor`.

#### GET /api/events/categories/{id}

Получение категории по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Ответ 200 OK:**
```json
{
  "id": 223,
  "sectionId": 181,
  "title": "Полярная звезда науки - 5",
  "alias": "---5",
  "description": ""
}
```

**Ответ 404:** Категория не найдена.

#### POST /api/events/sections/{sectionId}/categories

Создание новой категории для раздела. Автоматически заполняет:
- `section` — устанавливается `sectionId.ToString()`
- `alias` — генерируется в формате `yyyy-MM-dd_<Id>` (например, `2026-09-22_508`)
- `published = 1` — опубликован

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| sectionId | int | ID раздела (в URL) |

**Тело запроса:**

```json
{
  "title": "Научные конференции",
  "description": "Категория для научных конференций"
}
```

> **Примечание:** `sectionId` не нужно передавать в теле запроса — он уже есть в URL.

**Ответ 201 Created:**
```json
{
  "id": 508,
  "sectionId": 181,
  "title": "Научные конференции",
  "description": "Категория для научных конференций"
}
```

> **Примечание:** `alias` не возвращается в ответе — это техническое поле.

#### PUT /api/events/categories/{id}

Обновление категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Тело запроса:**

```json
{
  "title": "Научные конференции обновлённые",
  "description": "Обновлённое описание"
}
```

**Ответ 200 OK:** Обновлённая категория.  
**Ответ 404:** Категория не найдена.

#### DELETE /api/events/categories/{id}

Удаление категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID категории |

**Ответ 204 No Content:** Успешное удаление.  
**Ответ 404:** Категория не найдена.

---

## BannersController

### Описание

Афиши хранятся в HTML-коде поля `content` таблицы `jos_modules`:
- **Модуль 80** — левая сторона (side=80)
- **Модуль 74** — правая сторона (side=74)

Каждая афиша имеет уникальный **GUID** в HTML-комментарии: `<!-- banner_id: {guid} -->`

### GET /api/banners?side={80|74}

Получение списка афиш для указанной стороны.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| side | int | 80 = левая сторона, 74 = правая сторона |

**Ответ 200 OK:**

```json
[
  {
    "id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "side": 80,
    "url": "http://векторнауки.рф/component/content/category/555",
    "color": "aqua",
    "type": "XI Международный конкурс презентаций, посвященный Всемирному дню учителя",
    "title": "Педагогические мгновения",
    "startDate": "2026-09-02T00:00:00.000Z",
    "endDate": "2026-10-02T00:00:00.000Z"
  }
]
```

> **Примечание:** В DTO title возвращается БЕЗ кавычек `«»`. Кавычки добавляются только при отображении на UI.

**Особенности:**
- Левая сторона (80): дата может быть диапазоном (`02.09.2026 - 02.10.2026г.`)
- Правая сторона (74): одиночная дата (`12 декабря 2026г.`)

### GET /api/banners/{id}

Получение афиши по GUID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | Guid | GUID афиши |

**Ответ 200 OK:**
```json
{
  "id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "side": 80,
  "url": "http://векторнауки.рф/component/content/category/555",
  "color": "aqua",
  "type": "XI Международный конкурс презентаций, посвященный Всемирному дню учителя",
  "title": "Педагогические мгновения",
  "startDate": "2026-09-02T00:00:00.000Z",
  "endDate": "2026-10-02T00:00:00.000Z"
}
```

**Ответ 404:** Афиша не найдена.

### POST /api/banners

Создание новой афиши. Автоматически генерирует GUID и добавляет афишу в HTML модуля.

**Тело запроса:**

```json
{
  "side": 80,
  "url": "http://векторнауки.рф/component/content/category/519",
  "color": "blue",
  "type": "XVI Международная конференция",
  "title": "Новые технологии в образовании",
  "startDate": "2026-11-15T00:00:00.000Z",
  "endDate": "2026-11-15T00:00:00.000Z"
}
```

> **Примечание:** Title передаётся БЕЗ кавычек `«»`. Кавычки автоматически добавляются при сохранении в HTML.

**Ответ 201 Created:**
```json
{
  "id": "b2c3d4e5-f6a7-8901-bcde-f12345678901",
  "side": 80,
  "url": "http://векторнауки.рф/component/content/category/519",
  "color": "blue",
  "type": "XVI Международная конференция",
  "title": "Новые технологии в образовании",
  "startDate": "2026-11-15T00:00:00.000Z",
  "endDate": "2026-11-15T00:00:00.000Z"
}
```

**Цвета:** `red`, `green`, `violet`, `blue`, `base`, `aqua`

### PUT /api/banners/{id}

Обновление афиши. GUID сохраняется, изменяются только данные.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | Guid | GUID афиши |

**Тело запроса:**

```json
{
  "title": "Новые технологии в образовании 2027",
  "startDate": "2027-11-15T00:00:00.000Z",
  "endDate": "2027-12-20T00:00:00.000Z"
}
```

**Ответ 200 OK:** Обновлённая афиша (тот же GUID).  
**Ответ 404:** Афиша не найдена.

### DELETE /api/banners/{id}

Удаление афиши из HTML модуля.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | Guid | GUID афиши |

**Ответ 204 No Content:** Успешное удаление.  
**Ответ 404:** Афиша не найдена.

### POST /api/banners/migrate

**Только для администраторов!** Миграция существующих афиш — добавление GUID в HTML.

Этот endpoint автоматически:
1. Просканирует модули 74 и 80
2. Найдёт все афиши без GUID
3. Добавит GUID в HTML каждой афиши
4. Вернёт количество мигрированных афиш

**Тело запроса:** отсутствует

**Ответ 200 OK:**
```json
42
```

> **Важно:** После миграции все существующие афиши получат стабильные GUID, и CRUD-операции начнут работать корректно.

---

## ContentController

### Описание

Контроллер для работы с записями в таблице `jos_content` (основная таблица контента Joomla).

### GET /api/content

Получение списка контента с фильтрацией.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| catid | int | ID категории (опционально) |
| state | int | Статус: 1=опубликован, 0=не опубликован, -1=в корзине (опционально) |

**Примеры запросов:**

**Фильтрация по категории:**
```http
GET /api/content?catid=181
```

**Фильтрация по категории и статусу:**
```http
GET /api/content?catid=181&state=1
```

**Весь контент:**
```http
GET /api/content
```

**Ответ 200 OK:**

```json
[
  {
    "id": 123,
    "title": "Как использовать новые технологии в образовании",
    "introText": "В статье рассматриваются современные подходы...",
    "catid": 181,
    "ordering": 1
  }
]
```

### GET /api/content/{id}

Получение контента по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID контента |

**Ответ 200 OK:**
```json
{
  "id": 123,
  "title": "Как использовать новые технологии в образовании",
  "introText": "В статье рассматриваются современные подходы...",
  "catid": 181,
  "ordering": 1
}
```

**Ответ 404:** Контент не найден.

### POST /api/content

Создание нового контента. Автоматически генерирует алиас в формате `yyyy-MM-dd_<Id>`.

**Тело запроса:**

```json
{
  "title": "Новая статья",
  "introText": "Вступительный текст статьи",
  "catid": 181,
  "showOnFrontpage": true
}
```

**Ответ 201 Created:**
```json
{
  "id": 456,
  "title": "Новая статья",
  "introText": "Вступительный текст статьи",
  "catid": 181,
  "ordering": 0
}
```

> **Примечание:** Если `showOnFrontpage: true`, создаётся запись в таблице `jos_content_frontpage` для отображения на главной странице.

### PUT /api/content/{id}

Обновление контента. При обновлении `title` автоматически генерируется новый алиас.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID контента |

**Тело запроса:**

```json
{
  "title": "Обновлённый заголовок",
  "introText": "Обновлённый вступительный текст",
  "showOnFrontpage": false
}
```

**Ответ 200 OK:** Обновлённый контент.  
**Ответ 404:** Контент не найден.

> **Примечание:** Если `showOnFrontpage` изменён, автоматически добавляется или удаляется запись из таблицы `jos_content_frontpage`.

### DELETE /api/content/{id}

Удаление контента.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| id | int | ID контента |

**Ответ 204 No Content:** Успешное удаление.  
**Ответ 404:** Контент не найден.

---

## DTO Reference

### SectionDto
```json
{
  "id": 14,
  "title": "Созвездие"
}
```

### SectionCreateDto
```json
{
  "title": "Новый раздел"
}
```

### SectionUpdateDto
```json
{
  "title": "Обновлённый заголовок",
  "alias": "festivals",
  "published": 1,
  "ordering": 5
}
```

### ContentDto
```json
{
  "id": 123,
  "title": "Как использовать новые технологии в образовании",
  "introText": "В статье рассматриваются современные подходы...",
  "catid": 181,
  "ordering": 1
}
```

### ContentCreateDto
```json
{
  "title": "Новая статья",
  "introText": "Вступительный текст статьи",
  "catid": 181,
  "showOnFrontpage": false
}
```

### ContentUpdateDto
```json
{
  "title": "Обновлённый заголовок",
  "introText": "Обновлённый вступительный текст",
  "catid": 182,
  "ordering": 5,
  "showOnFrontpage": true
}
```

### CategoryDto
```json
{
  "id": 223,
  "section": "Созвездие",
  "title": "Полярная звезда науки - 5"
}
```

### CategoryCreateDto
```json
{
  "title": "Научные конференции",
  "section": "Созвездие"
}
```

### CategoryUpdateDto
```json
{
  "title": "Обновлённый заголовок",
  "section": "Созвездие",
  "ordering": 5
}
```

### BannerDto
```json
{
  "id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "side": 80,
  "url": "http://векторнауки.рф/component/content/category/555",
  "color": "aqua",
  "type": "XI Международный конкурс презентаций, посвященный Всемирному дню учителя",
  "title": "Педагогические мгновения",
  "startDate": "2026-09-02T00:00:00.000Z",
  "endDate": "2026-10-02T00:00:00.000Z"
}
```

### BannerCreateDto
```json
{
  "side": 80,
  "url": "http://векторнауки.рф/component/content/category/519",
  "color": "blue",
  "type": "XVI Международная конференция",
  "title": "Новые технологии в образовании",
  "startDate": "2026-11-15T00:00:00.000Z",
  "endDate": "2026-11-15T00:00:00.000Z"
}
```

### BannerUpdateDto
```json
{
  "url": "http://векторнауки.рф/component/content/category/520",
  "title": "Новые технологии 2027",
  "startDate": "2027-11-15T00:00:00.000Z",
  "endDate": "2027-12-20T00:00:00.000Z"
}
```

> **Примечание:** `endDate` может быть `null` для одиночных дат. При этом `startDate` и `endDate` будут равны.

---

## Ошибки

| Код | Описание |
|-----|----------|
| 400 | Неверный формат запроса |
| 401 | Неавторизован (невалидный или отсутствующий JWT токен) |
| 404 | Ресурс не найден |
| 500 | Внутренняя ошибка сервера |

### Формат ответа об ошибке:

```json
{
  "error": "Unauthorized"
}
```

---

## Важные примечания

### Разделы (jos_sections)

При создании/обновлении разделов автоматически заполняются:
- **alias** — формат `yyyy-MM-dd_<Id>` (например, `2026-09-22_243`)
- **access** — `0` (публичный доступ)
- **scope** — `"content"`
- **published** — `1`
- **description** — `"event_editor"`

### Категории (jos_categories)

- Категории хранятся с полем `section` — имя раздела (не FK)
- При создании автоматически генерируется `alias` из `title` с помощью `AliasGenerator`
- **Endpoint:** `GET/POST/PUT/DELETE /api/categories`
- **Фильтрация:** `GET /api/categories?section=Созвездие`

### Афиши (jos_modules)

- **Хранение:** Афиши хранятся в HTML-коде поля `content` таблицы `jos_modules`
- **Модули:** ID 80 (левая сторона), ID 74 (правая сторона)
- **GUID:** Каждая афиша имеет уникальный GUID в HTML-комментарии `<!-- banner_id: {guid} -->`
- **Стабильность GUID:** GUID не меняется при обновлении афиши
- **Миграция:** Для добавления GUID в существующие афиши используйте `POST /api/banners/migrate`
- **Парсинг дат:**
  - Левая сторона (80): диапазон `02.09.2026 - 02.10.2026г.` → `startDate` и `endDate`
  - Правая сторона (74): одиночная дата `12 декабря 2026г.` → `startDate` и `endDate` (одинаковые)
- **Формат дат:**
  - Диапазон: `dd.MM.yyyy - dd.MM.yyyyг.` (короткий)
  - Одиночная: `dd месяц yyyyг.` (полный, месяц на русском)

### Контент (jos_content)

- **Отображение на главной:** Используется отдельная таблица `jos_content_frontpage`
  - Если запись существует в `jos_content_frontpage` → контент отображается на главной
  - Поле `ordering` контролирует последовательность отображения
  - Управляется через поле `showOnFrontpage` в DTO
- **Автоматическое заполнение:**
  - `CreatedBy` и `ModifiedBy` — из JWT токена (сейчас = 62)
  - `SectionId` — определяется автоматически из категории
  - `Alias` — генерируется в формате `yyyy-MM-dd_<Id>`
  - `PublishUp` — текущая дата и время
  - `PublishDown` — `DateTime.MaxValue` (без ограничения по времени)
  - `Access` — `0` (публичный доступ)
  - `State` — `1` (опубликован)
  - `Ordering` — `-1`

### Кодировка

База данных использует `utf8mb4` — поддерживается кириллица и emoji.
