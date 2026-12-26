# 0015: A map can show one region on its own, with its neighbours moved beside it

Status: Accepted
Date: 2026-12-26

## Context

[Decision 0002](0002-data-sources.md) made the region view the universe map zoomed in, with labels where a gate leads far away. Players of SMT miss its region maps: one region, nothing else around it,
and the systems beyond its gates beside it, so that intel and characters just outside can be seen. On CCP's schematic map most of those systems are far from the region: 761 of the 853 that SMT placed by hand.

## Decision

- Each map panel can show the whole map, as before and by default, or one region. The panel remembers which.
- The region is where CCP put it. Every system one gate away, and the far end of every jump bridge out of the region, gets a free place beside the system it is reached from. `RegionCut` works these places
  out when the region is opened, and always finds the same ones.
- It is always schematic, so there is no choice of layout while a region is shown. The whole map keeps the layout the player chose for it. Real positions are not changed, and distances only come from those.
- It is drawn by the same renderer from a smaller scene. Systems beyond are in the colour of region exits, with their region below the name.
- Opening one of them with a double click, asking for a system that is not on the map, or following a character out of the region goes on to the other region.

## Alternatives

- **SMT's layouts.** Rejected in decision 0002 already, and nothing has changed about that.
- **The places of neighbours by hand.** Would look best in dense regions, but it is about 700 places to keep up with changes to gates.
- **SMT's choice of neighbours.** It adds 158 systems further out in 27 regions, 39 of them around Tribute, and lacks 7 that are one gate away. No simple rule gives the same ones, so they would be a list kept by hand.

## Consequences

- In Domain, Sinq Laison and Metropolis, with 21 to 26 neighbours, some gates to neighbours cross the region, and some names only appear one zoom step closer.
- If players miss systems further out, a list of extra ones for each region can be added to `data/authored`. Placing them needs more than the one gate they hang on now.
- Overlays still show neighbours where they are on the whole map.
