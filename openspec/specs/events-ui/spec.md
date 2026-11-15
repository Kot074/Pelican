# events-ui Specification

## Purpose
Defines the responsive event list layout and the behavior of its create and search controls.

## Requirements

### Requirement: Responsive event list controls

At viewport widths of 768 CSS pixels or less, the event list SHALL center the create action and search toggle together below the page title, wrapping the buttons only when they do not fit side by side. The search toggle SHALL expose its expanded state and reveal or hide the search field below the buttons. The event cards SHALL fit the available content width.

#### Scenario: Open the event list on a narrow screen

- **WHEN** the event list finishes loading at a viewport width of 768 CSS pixels or less
- **THEN** the create action and search toggle appear in a centered row when space allows, the search field is hidden, and the page requires no horizontal scrolling

#### Scenario: Enter a query and toggle the search field

- **WHEN** the user opens search, enters a query, and closes search
- **THEN** the list remains filtered by the query and the same value is visible when the user reopens search

#### Scenario: Open the event list on a wide screen

- **WHEN** the event list finishes loading at a viewport width greater than 768 CSS pixels
- **THEN** the search field fills the available space between the page title and the create action, respecting the header gaps, and the header has a 20 CSS pixel top inset
