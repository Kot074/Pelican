## Why

Pelican нужен общий механизм отправки писем и страница, с которой администратор может настроить SMTP и отправить пробное письмо.

## What Changes

- Добавить пункт «Настройка Email» в подменю «Администрирование».
- Добавить центрированную панель настройки SMTP-сервера, адреса отправителя и пароля с пробной отправкой и toast-уведомлениями.
- Хранить общие настройки в MySQL через Pelican.Proxy и возвращать в UI только признак наличия SMTP-пароля.

## Capabilities

### New Capabilities

- `email-delivery`: сохранение SMTP-настроек и отправка писем.

### Modified Capabilities

- `administration-navigation`: переход на страницу «Настройка Email».

## Impact

- Pelican.UI, Pelican.Proxy и новая таблица Pelican в MySQL.
