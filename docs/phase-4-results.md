# Phase 4 results

Measured on 23 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, 60 Hz screen.

## Routes compared with SMT

`smt-routes.txt` holds what SMT's own `EVEData.dll` answered for 84 gate routes (three modes, with and without jump bridges, Thera, Turnur and Zarzakh) and 70 capital routes. The tests find
the same ways, except for these reasons:

| | SMT | Here | Why |
|---|---|---|---|
| Through Thera | One jump | Two jumps, with Thera on the way | It is two in the game |
| Zarzakh | Always a way if turned on for the character; on or off without a word | Off, with a warning | Whoever enters is locked to the same gate for six hours |
| Number of jumps | One too many, because it counts the start | The jumps | |
| Unreachable stop | Skipped, or the whole route is empty | The way ends before it and the panel says which stop | |
| Pochven and Zarzakh in jump ranges | Partly shown | Never | No ship can jump there |

Danger and avoided areas are new, so there is nothing to compare them with.

## Rules of the game that were checked

- Jump ranges and what counts for fatigue: the attributes of the ships in CCP's data. The range grows by a fifth of the ship's own range for each level, so level 4 is 90% of level 5, as in SMT.
- Waits and fatigue: a tenth of the fatigue or one minute and one more for each light year, at most 30 minutes; fatigue at most five hours. The example of the EVE University wiki is a test.
- Jump bridges reach 5 light years.
- Since 22 September 2026 a jump bridge is only for pilots of the alliance that holds the system the jump starts in. Routes follow that for each character since December 2026: the alliance and the holders come from ESI, without a sign-in. An access list that shuts out some of the alliance cannot be read.
- **Not settled:** whether an Ansiblex tires pilots since the changes of September 2026. Routes by gate say nothing about it.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL. "After" also has a route of 30 jumps with running dots, 60 jump bridges, wormholes, beacons, a jump range and a jump plan.

| | Before: frames/s, slowest 5% | After: frames/s, slowest 5% | Longest rebuild, before and after |
|---|---|---|---|
| Pan, whole map | 59, 17.1 ms | 59, 17.2 ms | 42 and 41 ms |
| Pan, region | 59, 17.0 ms | 59, 17.1 ms | 14 and 12 ms |
| Pan, close | 59, 17.0 ms | 59, 17.0 ms | 12 and 11 ms |
| Zoom from the whole map to close and back | 59, 17.2 ms | 59, 17.2 ms | 15 and 14 ms |
| The same, geographic | 59, 17.2 ms | 59, 17.1 ms | 13 and 12 ms |
| Switching layout four times a second | 56, 31.7 ms | 56, 31.3 ms | 35 and 35 ms |

A map with a route and running dots is drawn all the time and takes about 10% of one processor core. Without them it rests at about 1%. That is why the dots on jump bridges, which are always there, are off by default.

## Seen in the real app

The Release app on Windows, with live data from ESI, zKillboard and EVE-Scout and the made-up logs of `fake-session`: a route of 38 jumps over a jump bridge with reported hostiles on the way, the pins, the list
of wormholes, a jump range, a jump plan of 18 jumps, and what the details of a system say about its bridge.

This found a fault that the tests had missed: the three new panels showed the name of a class instead of their content, and so did the bookmarks of phase 3. Both are fixed, and a test opens every panel now.

## Comparison with SMT

It found these faults, all fixed: a system chosen instead of another landed in the wrong part of a jump plan, the plan was not on the map, clearing a route left it in the game, one refused waypoint or structure
stopped everything after it, and turning a bridge off left the old way in the game.

Differences that stay:

- Route options (mode, bridges, wormholes) were the same for all characters. SMT keeps them for each. Since [decision 0014](decisions/0014-characters-by-their-own-facts.md) a character can have their own.
- The jump range follows the active character. SMT can tie it to any one.
- The search for jump bridges asks once. SMT can repeat it with every letter, which finds more if EVE cuts a long answer short, and takes many requests. A pasted list fills the gap.
- Bridges are exported to the clipboard and not to a file.
- All other systems are offered for each stop of a jump plan, those with the shortest way first. The map marks them for one stop at a time, and not for all as in SMT ([decision 0004](decisions/0004-map-information-density.md)).
- Another stop leaves the jumps before it as they are. SMT plans those again too. A stop that was chosen can be another one, or be left to the planner again; in SMT it is a waypoint to delete.
- The stops of a jump plan have numbered pins in the colour of jump ranges. Where a route by gate has a stop in the same system, only that pin shows.
- A jump plan has a start, an end and waypoints in an order, as in SMT. A waypoint added from the map goes where the detour is shortest. Another order of the waypoints keeps the stops that the player chose only between two that still follow each other.
- Routes are forgotten when the app closes, as in SMT.
- A jump range marks systems and is never a circle ([decision 0002](decisions/0002-data-sources.md)).

## With real characters

Nothing was set in a real game, because that needs the player:

1. At https://developers.eveonline.com, add these scopes to the application: `esi-ui.write_waypoint.v1`, `esi-search.search_structures.v1`, `esi-universe.read_structures.v1`.
2. In SMTx, open Characters, tick the two new permissions and sign in each character again.
3. Set a destination and a waypoint on the map. The game's route should change within a second or two. Clear it. The game's route should be gone.
4. Do the same for all characters at once.
5. Under Panels > Bridges and wormholes, search for jump bridges with a character that may see them, and compare the list with the alliance's.
6. Plan a jump and compare the wait and the fatigue with what the game says.

## Not checked

- Whether the game agrees with the app about who may use a bridge. It was only seen with live data for characters without an alliance, and tested with made-up servers for the rest.
- Everything in the list above: waypoints and the bridge search were tested against made-up servers only.
- The app's window on macOS and Linux. All tests pass on Ubuntu 22.04 in WSL. Four are skipped there, because they are for Windows or macOS.
- Whether the prices of dangers fit. They are guesses: a camp counts as 30 jumps, a gang or reported hostiles as 15.
- The new texts in seven languages have not been read by native speakers.
