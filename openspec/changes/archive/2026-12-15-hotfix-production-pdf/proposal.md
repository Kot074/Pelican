## Why

Linux-образы содержат Liberation Fonts, а генератор PDF ищет файлы Microsoft Core Fonts. Без этих файлов Proxy возвращает 422 при формировании PDF для вложения.

## What Changes

- Использовать установленные шрифты Liberation как замену отсутствующим системным шрифтам на Linux.
- Сохранить выбор пользовательских шрифтов через `PELICAN_PDF_FONTS_DIR`.

## Capabilities

### Modified Capabilities

- `conference-management` — формирование PDF документов конференции в Linux-образах.

## Impact

Генератор PDF и модульные тесты Pelican.Proxy.
