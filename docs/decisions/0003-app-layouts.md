# 0003: Docking on desktop, fixed layouts elsewhere, one set of panels

Status: Accepted
Date: 2026-12-23

## Context

SMT is built on a docking framework: panels can be dragged, floated onto other monitors and saved. That suits a player with several screens. It does not
work on a phone, where dragging panels is awkward and the map needs the whole screen.

## Decision

The same panels are shown by three layouts:

| Layout | Used for | How it works |
|---|---|---|
| Docking | Windows, macOS, Linux | Drag, float, save and reset, using Dock.Avalonia |
| Two-pane | Tablets, browser | Map plus one side panel that can be switched or hidden |
| Single-pane | Phones | Full-screen map, tabs along the bottom, and the selected system's details in a panel dragged up from the bottom |

- **Panels do not know where they are.** Each declares an ID, name, icon, the capabilities it needs (such as client logs) and whether it suits a small
  screen. The layout decides where it goes and leaves out what the device cannot support.
- **Docking types stay inside the docking layout.** Panels and their view models never reference Dock.Avalonia.
- **Panels ask for actions, not places.** "Show this system" focuses a docked map on desktop and switches to the Map tab on a phone.
- **Available width chooses** between two-pane and single-pane, not the platform. Desktop always uses docking.
- **Everything is reachable by tap.** Hover and right-click are shortcuts. Tapping a system opens its details, which hold the same actions.

Phone tabs: Map, Route, Kills, More. More holds the remaining panels and settings. Intel is not a tab because phones have no EVE logs.

## Alternatives

- **Docking everywhere.** One layout to build, but poor on touch screens.
- **Fixed layouts everywhere.** Simpler, but takes away something SMT players rely on.
- **Separate panels for mobile.** The best fit for each device, but every feature would be built twice and the two versions would drift apart.

## Consequences

- The panel rules apply from phase 1, though only the docking layout is built then. The smaller layouts come in phase 8.
- Panels are checked at phone and tablet width in a resized desktop window before then.
- Avalonia 12 has tabs, page navigation, side drawers and styles that respond to width. No ready-made drag-up panel was found, so we expect to build it.
- Built on 27 December 2026 in `src/SMTx.App/Companion`. Both layouts use the same view with a single page, shown beside the map, over it or in place of it. The two-pane layout starts at a width of 700, or wider with larger text.
- None of this has been tried on a device yet.
- `SMTAvalonia` created and arranged its panels inside its docking code, which is what these rules avoid.

Sources: [page navigation](https://docs.avaloniaui.net/controls/navigation/navigationpage),
[tabs](https://docs.avaloniaui.net/controls/navigation/tabbedpage), [drawers](https://docs.avaloniaui.net/controls/navigation/drawerpage).
