# ui-branding Specification

## Purpose
Defines the organization caption and its placement alongside the Pelican logo in the application interface.

## Requirements

### Requirement: Show the organization name alongside the Pelican logo

Where the Pelican logo is visible in the application interface, the UI SHALL display the caption `НОУ "Вектор науки"` in the same branding block. The logo and caption SHALL fit the available width on mobile screens.

The caption SHALL use a bold geometric italic with Cyrillic support and a dark blue color. On the login page, the spacing between the logo and caption SHALL be smaller than the spacing that separates the branding block from the surrounding controls.

#### Scenario: Open the login page

- **WHEN** a user opens the login page
- **THEN** the organization caption is displayed below the centered logo

#### Scenario: Open an authenticated page

- **WHEN** a signed-in user opens an application page
- **THEN** the organization caption is displayed in the shared header, horizontally centered between the logo and the user block. Its uppercase letters visually match the height of the PELICAN lettering and are vertically centered against it
