# 0015: A map can show one region on its own, with neighbouring systems moved next to it

Status: Accepted
Date: 2026-12-26

## Context

[Decision 0002](0002-data-sources.md) made the region view a zoomed-in universe map, with labels where a gate leads far away. SMT players miss its region maps: a single region with nothing else around it, and
the systems beyond its gates placed next to it, so that intel and characters just outside are visible. On CCP's schematic map most of those systems are far from the region: 761 of the 853 that SMT placed by hand.

## Decision

- Each map panel can show the whole map, as before and by default, or one region. The panel remembers which.
- The region's systems stay where CCP put them. Every system one gate away, and the far end of every jump bridge out of the region, gets a free spot next to the system it is reached from. `RegionMapBuilder` works these positions
  out when the region is opened, and always arrives at the same ones.
- It is always schematic, so there is no choice of layout while a region is shown. The whole map keeps the layout the player chose for it. Real positions are not changed, and distances are only calculated from those.
- It is drawn by the same renderer from a smaller scene. Systems outside the region have the colour of region exits, with their region below the name.
- Double-clicking one of them, going to a system that is not on the map, or following a character out of the region switches to the other region.

## Alternatives

- **SMT's layouts.** Already rejected in decision 0002, and nothing has changed since.
- **Placing the neighbours by hand.** Would look best in dense regions, but about 700 positions would have to be kept up to date with changes to gates.
- **SMT's choice of neighbours.** It adds 158 systems further out in 27 regions, 39 of them around Tribute, and lacks 7 that are one gate away. No simple rule gives the same selection, so it would have to be a list kept by hand.

## Consequences

- In Domain, Sinq Laison and Metropolis, with 21 to 26 neighbours, some gates to neighbours cross the region, and some names only appear after zooming in one more step.
- If players miss systems further out, a list of extra ones for each region can be added to `data/authored`. Placing them would take more than the single gate that positions a neighbour now.
- Overlays still show neighbours at their positions on the whole map.
