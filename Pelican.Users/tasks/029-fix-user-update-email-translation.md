# Задача: Исправить ошибку обновления пользователя

## Цель
Исправить ошибку `System.InvalidOperationException` при обновлении пользователя через `PUT /api/Users/{id}`.

## Описание
При попытке обновить данные пользователя (например, email) возникает необработанное исключение:

```
System.InvalidOperationException: The LINQ expression 'DbSet<User>()
    .Any(u => u.Email.Equals(
        value: @request_Email, 
        comparisonType: OrdinalIgnoreCase) && u.Id != @id)' could not be translated.
```

**Причина:** EF Core не может перевести `StringComparison.OrdinalIgnoreCase` в SQL-запрос.

**Stack Trace:**
- `UserService.UpdateAsync()` line 75
- `UsersController.Update()` line 50

**Воспроизведение:**
1. Отправить `PUT /api/Users/{id}` с изменённым email
2. Получить 500 Internal Server Error

## Решение
Заменить `String.Equals()` с `StringComparison` на `EF.Functions.Like()` для регистронезависимого сравнения, которое транслируется в SQL.

**Файлы для исправления:**
- `Pelican.Users/Services/UserService/UserService.cs`
  - Строка ~49: `CreateAsync` — проверка уникальности email
  - Строка ~75: `UpdateAsync` — проверка уникальности email
  - Строка ~105: `GetByEmailAsync` — поиск по email

## Статус

Completed