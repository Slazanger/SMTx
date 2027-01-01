# 0018: Workspaces are edited in the options, and players add their own

Status: Accepted
Date: 2026-12-26

## Context

[Decision 0017](0017-workspaces.md) made the workspaces that come with the app fixed, and left out named workspaces. The maintainer now wants players to be able to edit the contents of each workspace
in the options, and to add and name their own.

## Decision

- **A workspace can only be changed in the options.** A change on the screen still turns the current setup into Custom, as in 0017, so nobody changes "Hunt" by trying out a layer.
- The "Workspaces" page in the options lists every workspace, with its panels, the value and background of each open map, and its layers. If the workspace is in use, the screen follows at once.
- **A workspace that comes with the app can be changed and reset** to its original state. It cannot be renamed or deleted, because its name is translated into every language.
- **A new workspace starts as a copy** of the one selected in the options. A copy of the workspace in use becomes the one in use straight away, as it looks the same, and Custom is kept.
- The options show a picture of the main window, in which panels can be dragged to other groups or edges, and resized (added 2027-01-01). Alternatively, the player moves them on the screen
  and saves the result into a workspace with one button.
- **A map can open with the universe, a region or a warzone** whenever its workspace is picked (added 2027-01-01). If nothing is chosen, it stays where the player left it, as in 0017. Going elsewhere on
  the map does not make the workspace Custom. In a workspace that does not specify what a map opens with, the map returns to where it was before.
- Names are made unique, so that the drop-down is clear. The ID of an added workspace is random and never changes.
- Only added and changed workspaces are saved. The others change with the app when an update improves them.

## Alternatives

- **Changes on the screen go into the workspace in use.** Already rejected in 0017: a preset would change without anybody intending it.
- **Only dragging on the screen, without a layout editor.** This is how it was at first, because an editor is a second way to do the same thing. It turned out to be awkward
  for setting up several workspaces, each with several maps and groups.

## Consequences

- A new layer has to be added to `SavedWorkspace` and to `WorkspaceOptionsViewModel`.
- If a player changes a workspace that comes with the app, it no longer gets improvements until they reset it.
- Changing the panels of the workspace in use rebuilds the layout, so windows with panels close and reopen.
- Deleting a workspace, or saving the screen into one, does not ask for confirmation.
- In the picture, panels that are in other windows or folded away only appear as a list. They can be moved into the main window there, but not out of it.
- New sizes set in the options replace the sizes that the workspace last had on the screen.
