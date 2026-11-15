# users-ui Specification

## Purpose
Defines the responsive create and search controls on the users list.

## Requirements

### Requirement: Responsive user list controls

At viewport widths of 768 CSS pixels or less, the users list SHALL center the create action and search toggle below the page title and wrap the buttons when they do not fit side by side. The search toggle SHALL announce its expanded state and show or hide the search field below the buttons. The user card grid SHALL fit the available width.

#### Scenario: Open the users list on a narrow screen

- **WHEN** the users list finishes loading at a viewport width of 768 CSS pixels or less
- **THEN** the create action and search toggle appear below the title and the search field is collapsed

#### Scenario: Collapse and reopen search

- **WHEN** the user enters a query and collapses the search field
- **THEN** the list remains filtered and reopening the search field displays the same query

#### Scenario: Open the users list on a wide screen

- **WHEN** the users list finishes loading at a viewport width greater than 768 CSS pixels
- **THEN** the search field fills the available space between the page title and the create action, respecting the header gaps
