## ADDED Requirements

### Requirement: Caret after a dynamic template field

The template editor MUST treat a collapsed caret placed by mouse immediately after a dynamic field as a position after that field.

#### Scenario: Type after a dynamic field
- **WHEN** a user places the caret immediately after a dynamic field with the mouse and types a character
- **THEN** the editor inserts the character after the field and leaves the caret after the character.

#### Scenario: Press Enter after a dynamic field
- **WHEN** a user places the caret immediately after a dynamic field with the mouse and presses Enter
- **THEN** the field stays on its original line and the caret and any following text move to the next line.
