## ADDED Requirements

### Requirement: Store each event file upload independently

EventEditor MUST использовать отдельный путь FTP для каждой успешной загрузки файла мероприятия и MUST вернуть этот путь в `filePath`. Поле `fileName` MUST содержать нормализованное имя загруженного файла.

#### Scenario: Event uploads share a normalized filename

- **WHEN** два файла загружаются в один день и их имена совпадают после нормализации
- **THEN** API возвращает разные пути, а по каждому пути доступно содержимое соответствующей загрузки

#### Scenario: An event links to an existing file

- **WHEN** мероприятие уже ссылается на ранее загруженный файл
- **THEN** новая загрузка файла с тем же именем сохраняет существующую ссылку и содержимое по ней
