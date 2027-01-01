# 0018: Workspaces are edited in the options, and players add their own

Status: Accepted
Date: 2026-12-26

## Context

[Decision 0017](0017-workspaces.md) made the workspaces that come with the app fixed, and left out workspaces with names. The maintainer now wants players to edit what is in each workspace
in the options, and to add and name their own.

## Decision

- **A workspace only changes in the options.** A change on the screen still makes what is there Custom, as in 0017. So nobody changes "Hunt" by trying out a layer.
- The page "Workspaces" in the options has every workspace, with its panels, the value and ground of each open map, and its layers. If the workspace is in use, the screen follows at once.
- **One that comes with the app can be changed and brought back** to how it came. It cannot be renamed or deleted: its name is a text in every language.
- **A new one starts as a copy** of the workspace that is chosen in the options. A copy of the one in use is in use at once, as it looks the same, and Custom is kept.
- The options show a picture of the main window, where panels are dragged to other groups or edges, and sized (added 2027-01-01). Or the player moves them on the screen and puts
  what is there into a workspace with one button.
- **A map can open with the universe, a region or a warzone** whenever its workspace is picked (added 2027-01-01). Without a choice it stays where the player left it, as in 0017. Going elsewhere on
  the screen does not make the workspace Custom. In a workspace that says nothing about a map, it goes back to where it was before.
- Names are made different from each other, so that the drop-down is clear. The ID of an added workspace is random and never changes.
- Only added and changed workspaces are saved. The others follow the app when an update improves them.

## Alternatives

- **Changes on the screen go into the workspace in use.** Rejected for 0017 already: a preset would change without anybody wanting it.
- **Only dragging on the screen, without an editor for the places of panels.** How it was at first, because an editor is a second way to do the same. Setting up several workspaces,
  each with several maps and groups, turned out to be awkward that way.

## Consequences

- A new layer has to be added to `SavedWorkspace` and to `WorkspaceOptionsViewModel`.
- A workspace of the app that a player changed no longer gets improvements until they bring it back.
- Changing the panels of the workspace in use builds the layout again, so windows with panels close and open.
- Deleting a workspace, and putting the screen into one, does not ask first.
- The picture shows panels in other windows or folded away only as a list. They can be moved into the main window there, but not out of it.
- New sizes in the options replace those that the player left the workspace with.
