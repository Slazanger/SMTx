# 0020: A theme changes the colours of brushes that stay the same

Status: Proposed
Date: 2026-12-27

## Context

The app was light or dark because the scheme of the map was. The maintainer wants six themes that change at once without making windows, panels or maps again, and a map that can differ from the app.

## Decision

- **One place for the colours**: `Settings/AppThemes.cs` has ten colours and a map background for each theme. `Theme/Tokens.axaml` names them by what they are for, and views only use those names.
- **Live changes set the colour of the brushes in place** (`LookOfApp`). Avalonia still sees only its two variants, light and dark. Its palette passes on only the accent, so its other brushes, named after
  the part of the palette they show, are set the same way.
- **Three kinds of colour stay apart**: the theme, what has a meaning such as "out of date" (the same colour, moved towards the text until its contrast is enough), and EVE's facts, which no theme changes.
- **The map follows the app** with the scheme `app`, or has a scheme of its own. Brightness only makes systems and gates fainter, never routes, bridges or what is picked.
- Settings are version 4. A map that was "light" gives Light Grey, and "dark" gives Graphite, both with a map that follows. Other schemes stay. A new installation starts with Ash.
- Density is a set of sizes in `LookOfApp`. There are no other views for it.
- In Light Grey, the muted text and the accent are darker than first proposed (#5A6772 and #3F688C), because #6C7A86 and #527DA3 were under 4.5 to 1 on grey.

## Alternatives

- **An Avalonia theme variant for each theme.** Every dictionary, also those of Avalonia and the docking library, would need six parts.
- **A file with all resources for each theme.** Six copies that drift apart.

## Consequences

- A new theme is one line, and a text for its name. A test checks its contrast.
- An update of Avalonia can rename its brushes. `ThemeTests` fails if its controls no longer follow.
- An older SMTx cannot read settings of version 4.
