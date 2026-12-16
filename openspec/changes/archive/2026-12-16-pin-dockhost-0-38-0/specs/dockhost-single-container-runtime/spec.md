## ADDED Requirements

### Requirement: Версия production после выпуска устойчивой отправки email

Production-манифест Pelican MUST закреплять проверенный версионный тег 0.38.0 при выпуске защиты от повторной отправки email.

#### Scenario: Подготовка выпуска

- **WHEN** релиз 0.38.0 готов к применению на Dockhost
- **THEN** манифест ссылается на kot074/pelican-all-in-one:0.38.0
