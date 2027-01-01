# 0002: Built-in map data, separate live sources, CCP's positions

Status: Accepted. [Decision 0015](0015-a-region-on-its-own.md) adds a map of a single region alongside the zoomed universe map, and [decision 0025](0025-frontlines.md) adds maps of the two warzones
Date: 2026-12-23

## Context

SMTx needs CCP's static data export (SDE), CCP's live API (ESI), zKillboard, EVE-Scout, the EVE client's log files, and some data kept by hand.
In SMT, `EveManager` handles nearly all of it, identifies systems by name, and keeps a hand-drawn layout for each region.

SMT's hand-kept files were compared with SDE build 3857798 and EVE-Scout's API on 23 December 2026. Much of that work is no longer needed.

## Decision

**1. Split by when the data is needed.** Slow-changing data is built into one file that ships with the app. Everything else is read while the app runs.

```
data/authored/        hand-kept files, keyed by ID
data/sde.lock.json    the exact SDE build used
tools/SMTx.DataGen    SDE + authored -> one map data file

src/SMTx.Core         SMTx's own types, and the rules for combining sources
src/SMTx.Eve/Esi            CCP's live API and sign-in
src/SMTx.Eve/ZKillboard     kill feed
src/SMTx.Eve/EveScout       wormholes and storms
src/SMTx.Eve/ClientLogs     chat and game logs, desktop only
```

**2. Every live source follows the same rules.** Its wire format stays private and is converted to Core types. It has its own schedule, and reports whether
it is live, stale, off or unavailable. It can fail without affecting the others. Where two sources cover the same fact, such as location from logs or ESI,
one place in Core decides which to use.

**3. Client logs are an optional capability.** They are private local files, not a web service, and do not exist on phones or in browsers.

**4. Layouts come from CCP, and the player can switch between two.** All regions share one plane in each, so the region view is the universe map zoomed in.

| Layout | SDE field | Good for |
|---|---|---|
| Schematic (default) | `position2D` | Following gates, routes and intel. Replaces SMT's region layouts |
| Geographic | `position`, seen from above | Real distances: jump ranges, capital routes. SMT's universe view already works this way |

The names are CCP's. Each map panel has its own setting and remembers it, so two panels can show both side by side. Switching keeps the selected system and
the area in view. Every map layer works in both.

**5. Hand-kept data is the exception.**

| Data | Source |
|---|---|
| System, region and item names, Chinese included | SDE (has 8,604 of SMT's 8,610 translations; the rest is mostly app wording) |
| Gates | SDE (now has all 6 that SMT added by hand) |
| Both layouts | SDE |
| Pochven membership | SDE |
| Blue A0 stars | SDE: star type 3801 gives exactly SMT's list |
| Storms | EVE-Scout `/v2/public/observations` |
| Jove observatories | Authored. DataGen reports differences from EVE-Scout's `/v2/public/systems` |
| Other Triglavian and EDENCOM systems | Authored: the SDE marks only the 27 Pochven systems |
| Ice systems, Jove gates, points of interest | Authored |
| Layout corrections | Authored: a list of systems to move. Starts empty |
| Yasna Zakh map | Authored |

DataGen fails on an ID it does not recognise. SMT's data still says Arzad, which the SDE now calls Starkman; matching by name would fail there.

## Evidence for the layouts

CCP documents `position2D` as the position "used for the in-game 2D map". It does not say who made it.

| 65 region maps | SMT | `position2D` | 3D positions seen from above |
|---|---|---|---|
| Gate lines that cross | 146 | 135 | 1,880 |

Delve and Aridia were also drawn side by side and are plainly the same style of layout. Pochven differs the most.

## Alternatives

- **Schematic layout only.** Simpler, but loses the real distances SMT's universe view shows today.
- **Keep SMT's layouts.** Familiar, but there are 65 files to maintain, Exordium is missing, and they started from Dotlan's maps.
- **One project per source.** Stronger separation, but more overhead than four small folders justify. Revisit if one of them gains its own dependencies.
- **zKillboard's MCP server as a source.** It only serves API documentation. It is set up in `.mcp.json` as a development aid; the app calls the normal API.

## Consequences

- Distance is always calculated from the 3D positions, never from the screen. Seen from above, height is lost: in a sample of 300 systems, 20% of those
  inside a 6 light year circle were really out of range (11% at 10). So jump range marks the systems in reach. A circle is at most a guide, and is not
  drawn on the schematic layout, where distance means nothing.
- Regions overlap and gates cross in the geographic layout (1,880 crossings against 135), so it needs more fading and label control.
- SMT places 853 neighbouring systems by hand around its region maps. On CCP's map 761 of them are far from the region, so SMTx needs automatic,
  labelled exits at a region's edge.
- Names would overlap in Domain, Stain, Sinq Laison, Vale of the Silent, Kador and Fountain at SMT's page size. Labels need to adapt to zoom.
- The two faction warfare maps become a filter on the main map.
- Three regions with code names (`UUA-F4`, `J7HZ-F`, `A821-A`) have 2D positions and are hidden by default.
- We depend on CCP keeping `position2D`. The locked SDE build means a change there cannot break a release.

Sources: [map data guide](https://developers.eveonline.com/docs/guides/map-data/), [EVE-Scout API](https://api.eve-scout.com/ui/),
[zKillboard API](https://zkillboard.com/api/docs/).
