# Pelican VectorFTPProxy API Documentation

**Версия:** 0.0.1  
**Базовый URL:** `http://localhost:7403`  
**Описание:** FTP proxy service for site file management

---

## Аутентификация

Большинство endpoints требуют JWT-токен в заголовке `Authorization`:

```
Authorization: Bearer <your_jwt_token>
```

Endpoints, помеченные как `[AllowAnonymous]`, не требуют аутентификации.

---

## Endpoints

### InfoController `[AllowAnonymous]`

#### GET `/api/info`

Получение информации о сервисе.

**Ответ:** `200 OK`

```json
{
  "name": "Pelican VectorFTPProxy",
  "version": "0.0.1",
  "description": "FTP proxy service for site file management",
  "timestamp": "2026-09-27T12:00:00.000Z"
}
```

---

#### GET `/api/info/logs/{date:datetime}`

Получение файла логов за указанную дату.

**Параметры:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| date | DateTime | Дата в формате yyyy-MM-dd |

**Ответ:** `200 OK` — файл в формате `log_yyyyMMdd.txt`  
**Ответ:** `404 Not Found` — если файл не найден

```
No log file found for 2026-09-27
```

---

### DirectoriesController

#### GET `/api/directories/exists`

Проверить существование каталога.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к каталогу (например `/www/images`) |

**Ответ:** `200 OK`

```json
true
```

---

#### POST `/api/directories`

Создать каталог.

**Тело запроса:**

```json
{
  "path": "/www/new-folder"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| path | string | Полный путь создаваемого каталога |

**Ответ:** `201 Created`  
**Ответ:** `400 Bad Request` — если не удалось создать

---

#### DELETE `/api/directories`

Удалить каталог.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к каталогу |

**Ответ:** `204 No Content`  
**Ответ:** `404 Not Found` — если каталог не найден

---

#### GET `/api/directories/children`

Получить дочерние элементы указанного каталога (каталоги и файлы). Для корневого каталога использовать `path=/`.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к каталогу. Для корня: `/` |

**Ответ:** `200 OK`

```json
[
  {
    "path": "/www/images",
    "name": "images",
    "created": "2026-09-27T10:00:00.000Z",
    "modified": "2026-09-27T11:00:00.000Z",
    "size": null,
    "type": "Directory",
    "contentType": null
  },
  {
    "path": "/www/index.html",
    "name": "index.html",
    "created": "2026-09-27T09:00:00.000Z",
    "modified": "2026-09-27T08:00:00.000Z",
    "size": 2048,
    "type": "File",
    "contentType": "text/html"
  }
]
```

**Примеры:**
- Корень: `GET /api/directories/children?path=/`
- Вложенный: `GET /api/directories/children?path=/www/images`

---

### FilesController

#### GET `/api/files/exists`

Проверить существование файла.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к файлу |

**Ответ:** `200 OK`

```json
true
```

---

#### GET `/api/files`

Получить информацию о файле.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к файлу |

**Ответ:** `200 OK`

```json
{
  "path": "/www/index.html",
  "name": "index.html",
  "size": 2048,
  "modified": "2026-09-27T11:00:00.000Z",
  "contentType": "text/html"
}
```

**Ответ:** `404 Not Found` — если файл не найден

---

#### GET `/api/files/download`

Скачать файл.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к файлу |

**Ответ:** `200 OK` — файл с заголовком `Content-Disposition: attachment`  
**Ответ:** `404 Not Found` — если файл не найден

---

#### POST `/api/files`

Загрузить файл на FTP-сервер.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к файлу на FTP-сервере (например `/www/new-file.html`) |

**Тело запроса:** бинарные данные файла

**Ответ:** `201 Created`  
**Ответ:** `400 Bad Request` — если тело запроса пустое или не удалось загрузить

---

#### DELETE `/api/files`

Удалить файл.

**Query Parameters:**

| Параметр | Тип | Описание |
|----------|-----|----------|
| path | string | Полный путь к файлу |

**Ответ:** `204 No Content`  
**Ответ:** `404 Not Found` — если файл не найден

---

## DTO

### DirectoryEntryDto

```json
{
  "path": "/www/images",
  "name": "images",
  "created": "2026-09-27T10:00:00.000Z",
  "modified": "2026-09-27T11:00:00.000Z",
  "size": null,
  "type": "Directory",
  "contentType": null
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| path | string | Полный путь |
| name | string | Имя элемента |
| created | DateTime? | Дата создания |
| modified | DateTime? | Дата модификации |
| size | long? | Размер в байтах (null для каталогов) |
| type | DirectoryEntryType | Тип: `Directory` или `File` |
| contentType | string? | MIME-тип (только для файлов) |

---

### DirectoryDto

> **Устарел.** Используйте `DirectoryEntryDto` для получения списка элементов каталога.

```json
{
  "path": "/www/images",
  "name": "images",
  "created": "2026-09-27T10:00:00.000Z",
  "modified": "2026-09-27T11:00:00.000Z",
  "size": null
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| path | string | Полный путь |
| name | string | Имя каталога |
| created | DateTime? | Дата создания |
| modified | DateTime? | Дата модификации |
| size | long? | Размер (null для каталогов) |

---

### FileDto

```json
{
  "path": "/www/index.html",
  "name": "index.html",
  "size": 2048,
  "modified": "2026-09-27T11:00:00.000Z",
  "contentType": "text/html"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| path | string | Полный путь |
| name | string | Имя файла |
| size | long | Размер в байтах |
| modified | DateTime | Дата модификации |
| contentType | string? | MIME-тип |

---

### DirectoryCreateDto

```json
{
  "path": "/www/new-folder"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| path | string | Путь создаваемого каталога |

---

### CurrentUserDto

```json
{
  "userId": "550e8400-e29b-41d4-a716-446655440000",
  "phone": "+79001234567",
  "role": "admin",
  "name": "Иван",
  "lastName": "Иванов",
  "patronymic": "Иванович"
}
```

| Поле | Тип | Описание |
|------|-----|----------|
| userId | Guid | ID пользователя |
| phone | string | Телефон |
| role | string | Роль |
| name | string | Имя |
| lastName | string | Фамилия |
| patronymic | string | Отчество |

---

## HTTP Status Codes

| Код | Описание |
|-----|----------|
| 200 OK | Запрос выполнен успешно |
| 201 Created | Ресурс создан |
| 204 No Content | Запрос выполнен, тело ответа пусто |
| 400 Bad Request | Неверный запрос |
| 401 Unauthorized | Отсутствует или невалидный JWT-токен |
| 404 Not Found | Ресурс не найден |

---

## CORS

Сервис настроен на политику `PelicanPolicy`:
- `AllowAnyOrigin` — любые origin
- `AllowAnyMethod` — все HTTP методы
- `AllowAnyHeader` — все заголовки

Работает во всех режимах (Development и Production).
