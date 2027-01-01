# 0004: Values, zoom levels and fixed places for map information

Status: Accepted
Date: 2026-12-23

## Context

SMT can show more about a system than fits on it, and most of it competes for the same small symbol (`RegionControl.xaml.cs`):

- The ADM colour replaces the security colour.
- NPC kills, pod kills, ship kills and jumps share one circle, so only one shows. A large circle spreads over its neighbours.
- Jove observatories are hidden while ADM or timers are on.
- Zooming enlarges everything but adds no detail.

## Decision

**1. Values.** The player picks a value, such as "Ratting", which decides the colour and the one number on each system. One optional extra value can be added, as text or as
the background colour around each system. Values are set per map panel, and players can save their own.

| Value | Number | Also shown |
|---|---|---|
| Intel | Recent kills | Age of reports, danger zone |
| Ratting | NPC kills | Change since last hour |
| Sovereignty | ADM | Owner, timers |
| Travel | Jumps | Route, bridges, wormholes, jump range |
| Standings (added on 2026-12-26) | The active character's standing towards the owner, as a colour without a number | Owner |
| Sov owner (added on 2026-12-30) | The owner's colour, without a number. The key on the map lists the names | The alliance's ticker, and its logo on the left bar of the card |

**2. Detail follows zoom.**

| Level | Shows |
|---|---|
| Universe | Region names, systems as dots |
| Wide region | Constellation names, each with one total |
| Region | System names, each with one value |
| Close | A small card per system |

**Added on 2027-01-01.** All systems change from dot to value, and from value to card, at the same zoom: once there is room for every one of them. Previously each changed on its own, and the few dots left among
the values looked as if they meant something. Systems that are much too close to a neighbour still change later: many in the geographic layout, and a few on maps of one region or warzone. Waiting for
them would hold back the whole map. With larger text, values need more room, so they all appear later.

**Also added on 2027-01-01.** When zoomed in closer than the "Universe" level, the whole map shows region names in large, faint text behind the systems. Previously, only a small text above the map said which region was in view.
The names stay in place among the systems and grow with the zoom. Names that followed the view were tried first, but their movement relative to the systems was distracting. Labels at the edges pointing to
neighbouring regions were also considered, but they cover systems and move a lot. The names are a layer that can be turned off. Overlays and maps of one region or warzone do not have them.

**3. Each kind of mark has a fixed place.** Left bar: the value. Top right: hostiles. Outline: the player's characters. Bottom edge: permanent features such
as Jove observatories. At most three small icons, then "+2".
Next to a system with its name outside, marks make room for the name: kills, gangs, flags and signs use the other sides, and a camp
moves along its gate line past the name once there is room. Their places depend only on where the name is, so nothing moves when a report comes in.

**Added on 2026-12-29.** The bottom right is for things that belong to the player: a flag for a bookmark, then a house for a home station and a clone for a jump clone, in one row without gaps.
The last two use the characters' colours. Names would not fit, so the details say whose they are.

**Added on 2026-12-26.** Square corners mean NPC stations at every level, from dot to card. Since 2026-12-29 the value is shown in a circle or a square instead of a wider capsule. Cards
for systems without stations are rounder than before, and cards no longer say how many stations there are: the details list them.

**4. Supporting rules.**

- Hostiles, the player's characters and the active route show with every value and at every level.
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
border. The areas are now used for the background instead: in the schematic layout it fills each system's whole area, with a line where the colour changes. The
geographic layout and overlays keep a patch around each system, because areas do not work in the former and would hide the game under the latter. In older settings files,
borders are turned off once, because there is no way to tell whether the player had chosen them.

The danger zone uses the areas in the same layouts, as a line around its systems with almost no colour inside, and thin lines along gates that join its
separate parts. It has to be visible over any background.

## Alternatives

- **Checkboxes for everything, as in SMT.** Most flexible, but leaves the player to work out which options clash.
- **Bigger systems or more spacing.** Shows less of the map at once, and we would be editing CCP's layout by hand.
- **Details only on hover.** Keeps the map clean, but does not work by touch and cannot compare systems.

## Consequences

- Choosing one value hides others. The extra value and a second map panel are the answers for players who want two at once.
- Zoom levels, fixed places and constellations shape the drawing code, so they come in phase 1. Each value arrives with its data.
- The four values are a first guess. Check them against the combinations SMT players really use.
- Showing the extra value as a background colour has not been tried with our layouts.
- Only a sketch with made-up values exists. Test early on crowded regions such as Domain and Stain.
