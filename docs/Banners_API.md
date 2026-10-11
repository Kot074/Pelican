# Pelican.Banners API Documentation

**Версия:** 0.1.0
**Базовый URL:** `http://localhost:7402`
**Аутентификация:** JWT Bearer Token (кроме `/api/info`)

---

## Содержание

- [Авторизация](#авторизация)
- [InfoController](#infocontroller)
  - [GET /api/info](#get-apilnfo)
  - [GET /api/info/logs/{date}](#get-apilnlogsdate)
- [BannersController](#bannerscontroller)
  - [GET /api/banners](#get-apibanners)
  - [GET /api/banners/{id}](#get-apibannersid)
  - [POST /api/banners](#post-apibanners)
  - [PUT /api/banners/{id}](#put-apibannersid)
  - [DELETE /api/banners/{id}](#delete-apibannersid)
  - [POST /api/banners/migrate](#post-apibannersmigrate)
- [FilesController](#filescontroller)
  - [POST /api/files](#post-apifiles)
- [ArchiveController](#archivecontroller)
  - [GET /api/archive/categories](#get-apiarchivecategories)
  - [POST /api/archive/categories](#post-apiarchivecategories)
  - [DELETE /api/archive/categories/{categoryId}](#delete-apiarchivecategoriescategoryid)
  - [GET /api/archive/categories/{categoryId}/items](#get-apiarchivecategoriescategoryiditems)
  - [POST /api/archive/items](#post-apiarchiveitems)
  - [POST /api/archive/content-items](#post-apiarchivecontent-items)
  - [DELETE /api/archive/content-items/{contentId}](#delete-apiarchivecontent-itemscontentid)
- [DTO Reference](#dto-reference)
- [Ошибки](#ошибки)

---

## Авторизация

Все запросы, кроме `/api/info/*`, требуют передачу JWT токена в заголовке:

```
Authorization: Bearer {token}
```

Токен получается от Users-сервиса через `POST /api/Login` (телефон + пароль).

Валидация токена осуществляется на стороне Users-сервиса (порт 7400, метод `GET /api/Login/me`).

---

## InfoController

### GET /api/info

Получение информации о сервисе. Доступно без авторизации.

**Ответ 200 OK:**

```json
{
  "name": "Banners",
  "version": "0.1.0",
  "description": "Banner Management Service for the Pelican ecosystem",
  "timestamp": "2026-09-25T19:51:55.4890157Z"
}
```

### GET /api/info/logs/{date}

Получение файла логов за указанную дату. Доступно без авторизации.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| date | string | Дата в формате yyyy-MM-dd |

**Пример запроса:**
```http
GET /api/info/logs/2026-09-25
```

**Ответ 200 OK:**
Возвращает файл `log-2026-09-25.txt` с типом `text/plain`.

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

## BannersController

### Описание

Афиши хранятся в HTML-коде поля `content` таблицы `jos_modules` через VectorMySQLProxy:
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

#### Смена стороны афиши

Если в запросе указано поле `side`, происходит проверка смены стороны:

- **Сторона не изменилась** — обычное обновление афиши (GUID сохраняется)
- **Сторона изменилась** — афиша удаляется со старой стороны и создаётся новая на новой стороне (GUID меняется)

**Пример запроса со сменой стороны:**

```json
{
  "side": 74,
  "title": "Новые технологии в образовании 2027"
}
```

**Поведение при смене стороны:**
1. Афиша удаляется со старой стороны
2. Создаётся новая афиша на новой стороне с остальными данными из DTO (или из старой афиши, если не указаны)
3. Возвращается новая афиша с новым GUID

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

## FilesController

### POST /api/files

Загрузка файла на FTP-сервер через VectorFTPProxy.

**Тело запроса:** `multipart/form-data`

| Поле | Тип | Описание |
|------|-----|----------|
| File | IFormFile | Загружаемый файл (обязательно) |
| FileName | string | Имя файла (опционально, если не указано — используется оригинальное) |

**Пример запроса:**
```http
POST /api/files
Content-Type: multipart/form-data; boundary=----WebKitFormBoundary7MA4YWxkTrZu0gW

------WebKitFormBoundary7MA4YWxkTrZu0gW
Content-Disposition: form-data; name="File"; filename="Мой файл.jpg"
Content-Type: image/jpeg

[бинарные данные файла]
------WebKitFormBoundary7MA4YWxkTrZu0gW
Content-Disposition: form-data; name="FileName"

Мой файл.jpg
------WebKitFormBoundary7MA4YWxkTrZu0gW--
```

**Поведение:**
1. Файл нормализуется (транслитерация кириллицы, замена пробелов на `-`)
2. Путь сохранения: `/images/pelican/<yyyy-MM-dd>/<нормализованное_имя>`
3. Файл загружается на FTP через VectorFTPProxy

**Примеры нормализации:**
- `Мой файл.jpg` → `moy-fail.jpg`
- `Конкурс презентаций.pdf` → `konkurs-prezentatsiy.pdf`
- `test (копия).png` → `test-kopiya.png`

**Ответ 200 OK:**
```json
{
  "path": "/images/pelican/2026-09-27/moy-fail.jpg"
}
```

**Ответ 400 Bad Request:**
```json
{
  "error": "File is required and cannot be empty",
  "status": 400
}
```

**Ответ 500 Internal Server Error:**
```json
{
  "error": "File upload failed",
  "status": 500
}
```

---

## ArchiveController

### GET /api/archive/categories

Получение всех категорий для секции 33.

**Ответ 200 OK:**
```json
[
  {
    "id": 1,
    "title": "Конференции",
    "section": "33"
  }
]
```

### POST /api/archive/categories

Создание новой категории для секции.

**Тело запроса:**
```json
{
  "title": "Конкурсы"
}
```

**Ответ 201 Created:**
```json
{
  "id": 42,
  "title": "Конкурсы",
  "section": "33"
}
```

**Ответ 400 Bad Request:**
```json
{
  "error": "Title is required",
  "status": 400
}
```

### DELETE /api/archive/categories/{categoryId}

Удаление категории архива по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| categoryId | int | ID категории |

**Ответ 204 No Content:** Успешное удаление.
**Ответ 500 Internal Server Error:** Ошибка при удалении.

### GET /api/archive/categories/{categoryId}/items

Получение списка элементов контента для указанной категории.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| categoryId | int | ID категории |

**Ответ 200 OK:**
```json
[
  {
    "id": 1,
    "title": "Мероприятие",
    "content": "<p>HTML контент...</p>"
  }
]
```

### POST /api/archive/items

Добавление записи о мероприятии в контент. Запись добавляется в начало HTML-документа в виде ссылки. После архивирования баннер удаляется.

**Тело запроса:**
```json
{
  "contentId": 1,
  "eventType": "Конференция",
  "url": "http://векторнауки.рф/component/content/category/537",
  "startDate": "15.11.2026",
  "endDate": "20.12.2026",
  "bannerId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

**Формат записи:**
```html
<a href="http://векторнауки.рф/component/content/category/537" target="_blank">Конференция (15.11.2026 - 20.12.2026г.)</a>
```

**Ответ 200 OK:**
```json
{
  "id": 1,
  "title": "Мероприятие",
  "content": "<p><a href=\"http://векторнауки.рф/component/content/category/537\" target=\"_blank\">Конференция (15.11.2026 - 20.12.2026г.)</a></p><br><p>Остальной контент...</p>"
}
```

**Ответ 400 Bad Request:**
```json
{
  "error": "EventType is required",
  "status": 400
}
```

### POST /api/archive/content-items

Создание нового элемента контента в категории.

**Тело запроса:**
```json
{
  "title": "Новое мероприятие",
  "catId": 1
}
```

**Ответ 201 Created:**
```json
{
  "id": 42,
  "title": "Новое мероприятие",
  "introText": "",
  "catId": 1
}
```

**Ответ 400 Bad Request:**
```json
{
  "error": "Title is required",
  "status": 400
}
```

> **Примечание:** `introText` изначально пустой. Заполняется методом архивации `POST /api/archive/items`.

### DELETE /api/archive/content-items/{contentId}

Удаление элемента контента по ID.

**Параметры:**
| Параметр | Тип | Описание |
|----------|-----|----------|
| contentId | int | ID элемента контента |

**Ответ 204 No Content:** Успешное удаление.
**Ответ 500 Internal Server Error:** Ошибка при удалении.

---

## DTO Reference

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
  "side": 74,
  "url": "http://векторнауки.рф/component/content/category/520",
  "title": "Новые технологии 2027",
  "startDate": "2027-11-15T00:00:00.000Z",
  "endDate": "2027-12-20T00:00:00.000Z"
}
```

> **Примечание:** 
> - `side` — nullable (по умолчанию `null`). Если указан и отличается от текущей стороны, происходит перемещение афиши на другую сторону
> - `endDate` может быть `null` для одиночных дат. При этом `startDate` и `endDate` будут равны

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

### Кодировка

База данных использует `utf8mb4` — поддерживается кириллица и emoji.
