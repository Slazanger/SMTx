# 0017: Workspaces are fixed presets, and changing one makes it the player's own

Status: Accepted, partly changed by [0018](0018-workspaces-of-the-player.md)
Date: 2026-12-26

## Context

What a player wants to see depends on what they are doing: hunting needs kills and targets, defending space needs timers. Until now that meant changing the value, the background, the layers
and the panels one by one. A drop-down with Explore, Hunt, Intel, Sovereignty, Travel and Custom does it in one step. These must remain presets of one interface, without taking any choice away.

## Decision

- A workspace holds the layout of the panels, the value and background of each map, and which layers are on: markers, constellation borders, names of characters, offline characters, fleet, jump
  bridges, wormholes, beacons and the jump range.
- **Everything else is shared**, such as colours, text size, alerts, route options, and what belongs to a character. So is the part of the map in view: switching workspace never moves the map.
- **Presets never change.** As soon as the player changes something that belongs to a workspace, what is on the screen becomes Custom and replaces the previous Custom. Picking the preset
  again restores it unchanged. Panel sizes, and which tab is in front, do not count as a change.
- **Everybody starts with Custom.** It is the setup a player had before there were workspaces, so updating changes nothing.
- The workspace in use lives in the ordinary settings, and only Custom is kept separately while another is in use. No other part of the app needs to know about workspaces.

## Alternatives

- **Each workspace remembers its changes.** The player's own setup is never overwritten, but "Hunt" then means something different for everybody, and needs a separate way back to the preset. This was built
  first, and changed at the maintainer's request.
- **Changes in a preset are lost.** Simple, but takes away the flexibility that was asked for.
- **Any number of workspaces of the player's own.** Useful, but needs naming, managing and sharing. The current saved format can be extended for this.

## Consequences

- A new layer has to be added to `SavedWorkspace`, or it is shared by all workspaces. Decide this for each new layer.
- One click on a layer in a preset replaces an earlier Custom without asking. If players lose setups that way, keep the previous one, or let them save workspaces under a name.
- Changes to panel sizes in a preset are lost after picking another workspace.
- The presets are a first guess and need checking by players of each play style.
- Files with a shared setup do not contain workspaces.
