# banners-ui Specification

## Purpose
Defines the responsive banner list layout and the behavior of its create and filter controls.

## Requirements

### Requirement: Responsive banner list controls

The banner list SHALL fit the available viewport width. At viewport widths of 768 CSS pixels or less, it SHALL center the create action and filter toggle together below the page title, wrapping the buttons only when they do not fit side by side. The initially collapsed filter panel SHALL expand below both buttons across the available content width. The filter toggle SHALL expose its expanded state and show the number of active filters when any are applied.

#### Scenario: Open the banner list on a narrow screen

- **WHEN** the banner list opens at a viewport width of 768 CSS pixels or less
- **THEN** the create action and filter toggle appear side by side in a centered row when space allows, the filter panel is collapsed, and the page requires no horizontal scrolling

#### Scenario: Collapse and reopen active filters

- **WHEN** the user opens the panel, sets a search query, side or completed-only condition, and collapses the panel
- **THEN** the conditions continue to filter the list, the toggle displays the active count, and reopening the panel restores the visible values

#### Scenario: View the banner list on a wide screen

- **WHEN** the viewport is wider than 768 CSS pixels
- **THEN** the filters and create action are visible in the header

### Requirement: Создание конференции из правой афиши
Карточка правой афиши SHALL показывать доступную кнопку-иконку создания конференции пользователю с правом записи конференций. Кнопки действий карточки SHALL располагаться вертикально.

#### Scenario: Открытие формы из афиши
- **WHEN** пользователь нажимает кнопку создания конференции на правой афише без связанной конференции
- **THEN** открывается форма создания конференции с названием из `title` и календарной датой из `startDate`

#### Scenario: Открытие связанной конференции
- **WHEN** пользователь нажимает кнопку на правой афише со связанной конференцией
- **THEN** открывается страница связанной конференции без показа формы создания

#### Scenario: Перемещение связанной афиши
- **WHEN** связанную афишу переносят на другую сторону и затем возвращают на правую
- **THEN** её идентификатор и связь с конференцией сохраняются

#### Scenario: Просмотр левой афиши
- **WHEN** пользователь просматривает карточку левой афиши
- **THEN** действие создания конференции отсутствует

### Requirement: Доступность архивации афиши на карточке
Кнопка «Архивировать» SHALL отображаться только на карточке левой афиши.

#### Scenario: Просмотр карточек афиш
- **WHEN** пользователь просматривает левую и правую афиши
- **THEN** кнопка «Архивировать» отображается на левой афише и отсутствует на правой
