## ADDED Requirements

### Requirement: Open mobile navigation over page content

At viewport widths up to 768 CSS pixels, the menu SHALL open below the header over the page content without changing its position or scroll offset. A dimmed backdrop SHALL intercept taps on the covered content and dismiss the menu.

#### Scenario: Open the mobile menu

- **WHEN** a user opens the menu on a mobile viewport
- **THEN** the navigation appears over the current page with a dimmed backdrop and the page stays in place
- **AND** the panel unfolds from top to bottom when reduced motion is off

#### Scenario: Open the menu with reduced motion enabled

- **WHEN** a user opens the mobile menu with reduced motion enabled
- **THEN** the panel appears immediately

#### Scenario: Tap the backdrop

- **WHEN** a user taps the dimmed page outside the navigation
- **THEN** the menu and backdrop close and the underlying page does not receive the tap

#### Scenario: Use desktop navigation

- **WHEN** the viewport is wider than 768 CSS pixels
- **THEN** the navigation remains in the normal page layout
