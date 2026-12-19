## Why

Справки и договоры могут завершаться ошибкой из-за 10-секундного лимита рендеринга в Pelican.Proxy или 30-секундного лимита запроса от Pelican.Conferences к Proxy. Во второй лимит входит пересылка тела запроса.

## What Changes

- Увеличить лимит рендеринга справок и договоров до 45 секунд, а лимит их пересылки до 90 секунд.

## Capabilities

### New Capabilities

### Modified Capabilities

- `conference-management` — сроки выполнения запроса PDF справки и договора.

## Impact

Pelican.Conferences и Pelican.Proxy.
