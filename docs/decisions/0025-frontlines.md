# 0025: The two warzones have their own maps, laid out as on EVE's website

Status: Accepted
Date: 2026-12-30

## Context

[Decision 0002](0002-data-sources.md) made SMT's two faction warfare maps a filter on the main map. There, the systems of one war are spread over several regions with other systems in between, so the front is hard
to see. CCP draws both warzones on its website ([Minmatar](https://www.eveonline.com/frontlines/minmatar), [Caldari](https://www.eveonline.com/frontlines/caldari)) in a layout made for this: every system has
an area, and the areas of neighbouring systems touch.

## Decision

- A map can show the frontlines, chosen where a region is chosen, with a switch between the two wars. It has only this layout.
- The positions and areas are CCP's, kept in `data/authored/frontlines.csv` and shipped in `map.json`. None of this is requested from the website while the app runs.
- Gates come from the static data export. The website shows Actee - Old Man Star where the export has Hykanima - Ashitsu.
- The state of the war comes from ESI, as on the main map: who holds a system, how contested it is, and frontline, command operations or rearguard, which the app works out. A system next to enemy
  space outside the warzone is a frontline too. On 30 December 2026 this gave the same result as the website for all 160 systems.
- A warzone has its own value and background, which start as faction warfare. When the player goes back to the universe or a region, the map is as they left it. Workspaces only include them for a map that opens with a warzone ([0018](0018-workspaces-of-the-player.md)).
- The filter on the main map stays.

## Alternatives

- **CCP's schematic layout, cut to the warzone.** Needs no extra data, but does not look like the maps players know, and the areas do not touch.
- **Getting the layouts and state from the website while the app runs.** The website also has the advantage of each side, which ESI lacks. But the address is undocumented, and the map would be blank whenever it changes.

## Consequences

- If CCP adds a system to a war, `frontlines.csv` needs a new row. The system is still on all other maps.
- The advantage of each side is not shown.
- The areas are drawn by hand and can have corners that point inwards, so they are cut into convex pieces to be filled.
