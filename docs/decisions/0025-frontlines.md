# 0025: The two warzones have maps of their own, laid out as on EVE's website

Status: Accepted
Date: 2026-12-30

## Context

[Decision 0002](0002-data-sources.md) made SMT's two faction warfare maps a filter on the main map. There, the systems of one war are spread over several regions with others between them, so the front is hard
to see. CCP draws both warzones on its website ([Minmatar](https://www.eveonline.com/frontlines/minmatar), [Caldari](https://www.eveonline.com/frontlines/caldari)) in a layout made for this: every system
has an area, and the areas of neighbours touch.

## Decision

- A map can show the frontlines, chosen where a region is chosen, with a switch between the two wars. It has only this layout.
- The places and areas are CCP's, kept in `data/authored/frontlines.csv` and shipped in `map.json`. Nothing is asked of the website while the app runs.
- Gates are those of the static data export. The website has Actee - Old Man Star, where the export has Hykanima - Ashitsu.
- The state of the war comes from ESI, as on the main map: who holds a system, how contested it is, and frontline, command operations or rearguard, which the app works out. A system next to space
  of the enemy outside the warzone is a frontline too. On 30 December 2026 this gave the same answer as the website for all 160 systems.
- A warzone has a value and a background of its own, faction warfare to begin with. Whoever goes back to the universe or a region finds the map as it was. Workspaces only include them for a map that opens with a warzone ([0018](0018-workspaces-of-the-player.md)).
- The filter on the main map stays.

## Alternatives

- **CCP's schematic layout, cut to the warzone.** Needs no data of its own, but does not look like the maps players know, and the areas do not touch.
- **Asking the website for layouts and state while the app runs.** It also has the advantage of each side, which ESI lacks. But the address is undocumented, and the map would be blank whenever it changes.

## Consequences

- If CCP adds a system to a war, `frontlines.csv` needs a new row. The system is still on all other maps.
- The advantage of each side is not shown.
- The areas are drawn by hand and can have corners that point inwards, so they are cut into convex pieces to be filled.
