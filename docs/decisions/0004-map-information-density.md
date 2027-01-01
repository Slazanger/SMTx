# 0004: Lenses, zoom levels and fixed places for map information

Status: Accepted
Date: 2026-12-23

## Context

SMT can show more about a system than fits on it, and most of it competes for the same small symbol (`RegionControl.xaml.cs`):

- The ADM colour replaces the security colour.
- NPC kills, pod kills, ship kills and jumps share one circle, so only one shows. A large circle spreads over its neighbours.
- Jove observatories are hidden while ADM or timers are on.
- Zooming enlarges everything but adds no detail.

## Decision

**1. Lenses.** The player picks a subject, which decides the colour and the one number on each system. One optional extra value can be added, as text or as
the background colour around each system. Lenses are set per map panel, and players can save their own.

| Lens | Main value | Also shown |
|---|---|---|
| Intel | Recent kills | Age of reports, danger zone |
| Ratting | NPC kills | Change since last hour |
| Sovereignty | ADM | Owner, timers |
| Travel | Jumps | Route, bridges, wormholes, jump range |
| Standings (added on 2026-12-26) | What the active character thinks of the owner, as a colour without a number | Owner |
| Sov owner (added on 2026-12-30) | The colour of the owner, without a number. The key on the map has the names | Ticker of the alliance, and the logo on the left bar of the card |

**2. Detail follows zoom.**

| Level | Shows |
|---|---|
| Universe | Region names, systems as dots |
| Wide region | Constellation names, each with one total |
| Region | System names, each with one value |
| Close | A small card per system |

**Added on 2027-01-01.** Systems change from dot to value, and from value to card, all at the same zoom: when the last of them has room. Before, each changed by itself, and the few dots between
values looked as if they meant something. Systems that are much too close to a neighbour still change later: many in the geographic layout, and a few on maps of one region or warzone. Waiting for
them would hold back the whole map. With larger text, values need more room, so they all come later.

**Also added on 2027-01-01.** Closer than the level "Universe", the whole map shows the names of regions large and faint behind the systems. Before, only a small text above the map said which region was in view.
They keep their place among the systems and grow with the zoom. Names that followed the view were tried first, but it was distracting that they moved against the systems. Labels at the edges that point to the
neighbours were considered too, but they cover systems and move a lot. The names are a layer that can be turned off. Overlays and maps of one region or warzone do not have them.

**3. Each kind of mark has a fixed place.** Left bar: lens value. Top right: hostiles. Outline: the player's characters. Bottom edge: permanent features such
as Jove observatories. At most three small icons, then "+2".
Next to a system with its name outside, marks give way to the name: kills, gangs, flags and signs use the sides it is not on, and a camp
moves along its gate line past the name once there is room. The places depend only on where the name is, so nothing moves when a report comes in.

**Added on 2026-12-29.** Bottom right is for what belongs to the player: the flag of a bookmark, then a house for a home station and a clone for a jump clone, in one row and without gaps.
The last two have the colour of the characters. Names would not fit, so the details say whose they are.

**Added on 2026-12-26.** Square corners mean NPC stations at every level, from dot to card. Since 2026-12-29 the value stands in a circle or a square, not in a wider capsule. Cards
of systems without stations are rounder than before, and no card says how many stations there are: the details list them.

**4. Supporting rules.**

- Hostiles, the player's characters and the active route show in every lens and at every level.
- Leave out zeros and normal values. Fade old intel.
- The background shows one thing at a time, chosen by the player: sovereignty, standings, incursions, the extra value, or nothing. Its colours stay muted so
  that names and marks remain readable, and the exact number is one hover or tap away. Constellations use border lines, which work over any background.
- Selecting a system shows everything about it in the details panel.

## Constellations

They fill the gap between region and system: a region has a median of 12, with a median of 6 systems each. SMT only colours the gates between them, names them
in the system popup, and highlights one when sovereignty timers are on.

A simple outline was drawn around each of the 764 constellations. It enclosed another constellation's system for 23 of them in the schematic layout, and for 400
in the geographic one. So borders are drawn only in the schematic layout, built from each system's own area. The geographic layout has names and the highlight.

**Changed on 2026-12-26.** With all borders on, the map was cluttered, so they are off unless the player turns them on. The selected constellation keeps its
border. The areas now carry the background instead: in the schematic layout it fills the whole area of each system, with a line where the colour changes. The
geographic layout and overlays keep a patch around each system, because areas do not work in the first and would hide the game under the second. Settings files
from before this have borders turned off once, because they cannot say whether the player had chosen them.

The danger zone uses the areas in the same places, as a line around its systems with almost no colour inside, and thin lines along gates that join its
separate parts. It has to show over any background.

## Alternatives

- **Checkboxes for everything, as in SMT.** Most flexible, but leaves the player to work out which options clash.
- **Bigger systems or more spacing.** Shows less of the map at once, and we would be editing CCP's layout by hand.
- **Details only on hover.** Keeps the map clean, but does not work by touch and cannot compare systems.

## Consequences

- A lens hides things. The extra value and a second map panel are the answers for players who want two subjects at once.
- Zoom levels, fixed places and constellations shape the drawing code, so they come in phase 1. Each lens arrives with its data.
- The four lenses are a first guess. Check them against the combinations SMT players really use.
- Showing the extra value as a background colour has not been tried with our layouts.
- Only a sketch with made-up values exists. Test early on crowded regions such as Domain and Stain.
