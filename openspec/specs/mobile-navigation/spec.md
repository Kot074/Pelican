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
