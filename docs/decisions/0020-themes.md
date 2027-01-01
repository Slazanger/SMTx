# 0020: A theme changes the colours of existing brushes

Status: Proposed
Date: 2026-12-27

## Context

Whether the app was light or dark used to depend on the map's colour scheme. The maintainer wants six themes that apply instantly without recreating windows, panels or maps, and a map that can look different from the app.

## Decision

- **One place for the colours**: `Settings/AppThemes.cs` has ten colours and a map background for each theme. `Theme/Tokens.axaml` names them by purpose, and views only use those names.
- **Live changes update the colour of the brushes in place** (`ThemeApplier`). Avalonia still sees only its two variants, light and dark. Its palette only passes on the accent, so its other brushes, which are named after
  the part of the palette they show, are updated the same way.
- **Three kinds of colour are kept separate**: those of the theme, those with a meaning such as "out of date" (the same colour in every theme, shifted towards the text colour until it has enough contrast), and those for EVE's facts, which no theme changes.
- **The map follows the app** with the scheme `app`, or has its own scheme. Brightness only makes systems and gates fainter, never routes, bridges or the selection.
- Settings are now version 4. A "light" map is converted to the Light Grey theme and a "dark" one to Graphite, both with a map that follows the app. Other schemes are kept. A new installation starts with Ash.
- Density is a set of sizes in `ThemeApplier`. There are no separate views for it.
- In Light Grey, the muted text and the accent are darker than first proposed (#5A6772 and #3F688C), because #6C7A86 and #527DA3 were under 4.5 to 1 on grey.

## Alternatives

- **An Avalonia theme variant for each theme.** Every dictionary, including those of Avalonia and the docking library, would need six parts.
- **A file with all resources for each theme.** Six copies that drift apart.

## Consequences

- Adding a theme takes one line, and a text for its name. A test checks its contrast.
- An update of Avalonia can rename its brushes. `ThemeTests` fails if its controls no longer follow.
- An older SMTx cannot read settings of version 4.
