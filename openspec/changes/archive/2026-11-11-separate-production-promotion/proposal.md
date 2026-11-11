## Why

Продвижение изменений в master и запуск production-деплоя требуют отдельных команд разработчика.

## What Changes

- Разрешить слияние develop в master только по отдельной явной команде.
- Выполнять production-деплой с текущего master и останавливать его, если нужный релиз ещё не продвинут.

## Capabilities

### Modified Capabilities

- `project-governance`: разделение продвижения и production-деплоя.

## Impact

Регламент Git, OpenSpec и навыки выпуска Pelican.
