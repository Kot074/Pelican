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
