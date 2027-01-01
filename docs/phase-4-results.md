# Phase 4 results

Measured on 23 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, 60 Hz screen.

## Routes compared with SMT

`smt-routes.txt` holds the results from SMT's own `EVEData.dll` for 84 gate routes (three modes, with and without jump bridges, Thera, Turnur and Zarzakh) and 70 capital routes. The tests find
the same routes, except in these cases:

| | SMT | Here | Why |
|---|---|---|---|
| Through Thera | One jump | Two jumps, with Thera in between | It takes two in the game |
| Zarzakh | Always usable if turned on for the character; no warning either way | Off, with a warning | Anyone who enters is locked to the same gate for six hours |
| Number of jumps | One too many, because it counts the start | The jumps | |
| Unreachable stop | Skipped, or the whole route is empty | The route ends before it and the panel says which stop is unreachable | |
| Pochven and Zarzakh in jump ranges | Partly shown | Never | No ship can jump there |

Danger and avoided areas are new, so there is nothing to compare them with.

## Game rules that were checked

- Jump ranges and what counts for fatigue: the attributes of the ships in CCP's data. The range grows by a fifth of the ship's base range for each level, so level 4 is 90% of level 5, as in SMT.
- Waits and fatigue: a tenth of the fatigue, or one minute plus one more for each light year, up to 30 minutes; fatigue is at most five hours. The example from the EVE University wiki is used as a test.
- Jump bridges reach 5 light years.
- Since 22 September 2026 a jump bridge can only be used by pilots of the alliance that holds the system where the jump starts. Routes have followed this rule for each character since December 2026: the alliance and the owners come from ESI, without a sign-in. An access list that shuts out part of the alliance cannot be read.
- **Not settled:** whether an Ansiblex still causes jump fatigue since the changes of September 2026. Gate routes do not mention it.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL. "After" also has a route of 30 jumps with moving dots, 60 jump bridges, wormholes, beacons, a jump range and a jump plan.

| | Before: frames/s, slowest 5% | After: frames/s, slowest 5% | Longest rebuild, before and after |
|---|---|---|---|
| Pan, whole map | 59, 17.1 ms | 59, 17.2 ms | 42 and 41 ms |
| Pan, region | 59, 17.0 ms | 59, 17.1 ms | 14 and 12 ms |
| Pan, close | 59, 17.0 ms | 59, 17.0 ms | 12 and 11 ms |
| Zoom from the whole map to close and back | 59, 17.2 ms | 59, 17.2 ms | 15 and 14 ms |
| The same, geographic | 59, 17.2 ms | 59, 17.1 ms | 13 and 12 ms |
| Switching layout four times a second | 56, 31.7 ms | 56, 31.3 ms | 35 and 35 ms |

A map with a route and moving dots is redrawn constantly and takes about 10% of one processor core. Without them it idles at about 1%. That is why the dots on jump bridges, which are always there, are off by default.

## Seen in the real app

The Release app on Windows, with live data from ESI, zKillboard and EVE-Scout and the made-up logs of `fake-session`: a route of 38 jumps that uses a jump bridge, with reported hostiles on the way, the pins, the list
of wormholes, a jump range, a jump plan of 18 jumps, and the jump bridge information in a system's details.

This found a fault that the tests had missed: the three new panels showed a class name instead of their content, and so did the bookmarks from phase 3. Both are fixed, and a test now opens every panel.

## Comparison with SMT

It found these faults, all fixed: a system chosen to replace another ended up in the wrong part of a jump plan, the plan was not on the map, clearing a route left it in the game, one refused waypoint or structure
stopped everything after it, and turning a bridge off left the old route in the game.

Remaining differences:

- Route options (mode, bridges, wormholes) were the same for all characters, while SMT keeps them separately for each. Since [decision 0014](decisions/0014-characters-by-their-own-facts.md), a character can have their own.
- The jump range follows the active character. SMT can tie it to any character.
- The search for jump bridges sends one query. SMT can repeat it for every letter, which finds more if EVE cuts a long answer short but takes many requests. Pasting a list fills the gap.
- Bridges are exported to the clipboard, not to a file.
- Each stop of a jump plan offers all the alternative systems, shortest route first. The map marks them for one stop at a time, not for all stops as in SMT ([decision 0004](decisions/0004-map-information-density.md)).
- Changing a stop leaves the jumps before it as they are. SMT replans those too. A chosen stop can be changed again or handed back to the planner; in SMT it is a waypoint that has to be deleted.
- The stops of a jump plan have numbered pins in the colour of jump ranges. Where a route by gate has a stop in the same system, only that pin shows.
- A jump plan has a start, an end and ordered waypoints, as in SMT. A waypoint added from the map goes where the detour is shortest. Reordering the waypoints keeps the player's chosen stops only between two waypoints that are still next to each other.
- Routes are forgotten when the app closes, as in SMT.
- A jump range is shown by marking systems, never as a circle ([decision 0002](decisions/0002-data-sources.md)).

## With real characters

Nothing was set in a real game, because only the player can do that:

1. At https://developers.eveonline.com, add these scopes to the application: `esi-ui.write_waypoint.v1`, `esi-search.search_structures.v1`, `esi-universe.read_structures.v1`.
2. In SMTx, open Characters, tick the two new permissions and sign in each character again.
3. Set a destination and a waypoint on the map. The game's route should change within a second or two. Clear it. The game's route should be gone.
4. Do the same for all characters at once.
5. Under Panels > Bridges and wormholes, search for jump bridges with a character that has access to them, and compare the list with the alliance's own.
6. Plan a jump and compare the wait and the fatigue with what the game says.

## Not checked

- Whether the game agrees with the app about who may use a bridge. With live data, this was only seen for characters without an alliance; the rest was tested with made-up servers.
- Everything in the list above: waypoints and the bridge search were tested against made-up servers only.
- The app's window on macOS and Linux. All tests pass on Ubuntu 22.04 in WSL. Four are skipped there, because they are for Windows or macOS.
- Whether the route costs for dangers are right. They are guesses: a camp counts as 30 jumps, a gang or reported hostiles as 15.
- The new texts in seven languages have not been read by native speakers.
