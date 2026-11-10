# mobile-navigation Specification

## Purpose
Defines how the mobile navigation toggle displays and announces the menu state.

## Requirements

### Requirement: Mobile menu toggle indicates its state

The mobile menu toggle SHALL display three horizontal bars while the menu is closed and a cross while it is open. The toggle SHALL expose the current expanded state and an accessible name for its action. The icon transition SHALL respect the user's reduced-motion preference.

#### Scenario: Toggle the mobile menu

- **WHEN** a user opens the collapsed mobile menu
- **THEN** the bars form a cross and the toggle announces that it can close the expanded menu

#### Scenario: Close the mobile menu

- **WHEN** the mobile menu is closed by the toggle, a navigation link, or an outside click
- **THEN** the icon returns to three horizontal bars and the toggle exposes the collapsed state and the action to open the menu

#### Scenario: Reduced motion is enabled

- **WHEN** the mobile menu is opened or closed with reduced motion enabled
- **THEN** the toggle icon updates without animation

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
