# 0008: The docked layout is saved in our own form

Status: Accepted
Date: 2026-12-23

## Context

Players arrange panels themselves, and expect to find them again after a restart and after an update. Dock.Avalonia has its own serializers, which write its
view model classes. The other layouts of [decision 0003](0003-app-layouts.md) do not use Dock.

## Decision

- The settings file holds the layout as rows, columns and tab groups of panel IDs, with windows and folded panels beside them. `Docking/DockTree.cs` turns that
  into Dock's classes and back. No other folder refers to Dock.
- Panels that are not known, or listed twice, are left out. If nothing is left, the app starts with the layout it comes with.
- All settings are in one versioned JSON file. A file that cannot be read is kept under another name, and the player is told.

## Alternatives

- **Dock's own serializer.** Less code, but the files would depend on Dock's class names and version, and it needs reflection or Newtonsoft.Json, which our
  rules exclude.

## Consequences

- An update of Dock, or a change to another library, does not lose anyone's layout.
- What Dock can do and our form cannot describe, such as pinned previews, is not remembered.
