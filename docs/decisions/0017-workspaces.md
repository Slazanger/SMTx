# 0017: Workspaces are fixed presets, and a change makes it the player's own

Status: Accepted, partly changed by [0018](0018-workspaces-of-the-player.md)
Date: 2026-12-26

## Context

What a player wants to see depends on what they are doing: hunting needs kills and targets, defending space needs timers. Until now that meant changing the lens, the ground, the layers
and the panels one by one. A drop-down with Explore, Hunt, Intel, Sovereignty, Travel and Custom does it at once. These must stay presets of one interface, and not take any choice away.

## Decision

- A workspace holds the places of the panels, the lens and ground of each map, and which layers are on: markers, constellation borders, names of characters, offline characters, fleet, jump
  bridges, wormholes, beacons and the jump range.
- **Everything else is shared**, such as colours, text size, alerts, route options, and what belongs to a character. So is where a map looks: another workspace never moves the map.
- **Presets never change.** As soon as the player changes something that belongs to a workspace, what is on the screen becomes Custom, and replaces what Custom was. Picking the preset again
  brings it back as it was. The sizes of panels, and which tab is in front, do not count as a change.
- **Custom is where everybody starts.** It is what a player had before there were workspaces, so an update changes nothing.
- The workspace in use lives in the ordinary settings, and only Custom is kept apart while another is in use. No other part of the app needs to know about workspaces.

## Alternatives

- **Each workspace remembers its changes.** Nothing of the player's is ever overwritten, but "Hunt" then means something else for everybody, and needs its own way back to the preset. Built first,
  and changed at the maintainer's wish.
- **Changes in a preset are lost.** Simple, but takes away the flexibility that was asked for.
- **As many workspaces of the player's own as they like.** Useful, but needs names, managing and sharing. What is saved now can grow into it.

## Consequences

- A new layer has to be added to `SavedWorkspace`, or it is shared by all workspaces. Decide that for each.
- One click on a layer in a preset replaces an earlier Custom without asking. If players lose setups that way, keep the one before, or let them save workspaces under a name.
- Sizes of panels that were changed in a preset are gone after picking another workspace.
- The presets are a first guess and need checking by players of each kind.
- Files with a shared setup do not contain workspaces.
