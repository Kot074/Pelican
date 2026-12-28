## ADDED Requirements

### Requirement: Использовать исправленную версию PKCS в Proxy

Pelican.Proxy MUST использовать версию System.Security.Cryptography.Pkcs с исправлениями GHSA-846f-f764-76mx и GHSA-2fmv-rv2c-59x7. Ссылка на MySql.EntityFrameworkCore MUST указывать на опубликованную версию провайдера.

#### Scenario: Восстановление зависимостей Proxy

- **WHEN** NuGet восстанавливает зависимости Pelican.Proxy
- **THEN** граф содержит исправленный пакет PKCS и опубликованную запрошенную версию провайдера MySQL
