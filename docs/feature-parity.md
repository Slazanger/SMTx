# Feature parity with SMT

Taken from SMT 1.50. Phases are those in [PLAN.md](PLAN.md). Status: `-` not started, `wip`, `done`, `dropped` (say why).

| Feature | Phase | Status |
|---|---|---|
| **Maps** | | |
| Region map with pan, zoom and system search (the universe map, zoomed in) | 1 | done |
| Universe map | 1 | done |
| Switch between schematic and geographic layouts, per map panel (new) | 1 | done |
| Exits to neighbouring regions | 1 | done: labels at the gate instead of the neighbour's systems |
| Zoom levels, with a fixed place for each kind of mark (new) | 1 | done for the marks that exist |
| Lenses: intel (2), ratting and sovereignty (3), travel (4), saved custom lenses, extra value as text or background colour (new) | 2-4 | - |
| Constellation layer: names, borders, highlight, search and totals (new) | 1, totals 3 | done, without totals |
| Yasna Zakh map | 1 | done: a region like the others |
| Regions overview | 1 | done: one click opens a region |
| Security colouring, true security, simple view | 1 | done |
| Static markers: stations, ice belts, Jove observatories, points of interest, Triglavian and EDENCOM systems | 1 | done |
| System details: everything about the selected system, in a panel (SMT has a popup) | 1, grows with each phase | done for phase 1 |
| Marker for blue A0 stars | 1 | done: from CCP's export, which gives the same systems as SMT's list |
| Map legend | - | open: the preferences show every marker with its meaning |
| Right-click menu: copy name, in-game link, Dotlan, zKillboard, show in universe | 1 | done: also selects the system |
| Custom colour schemes | 1 | done: several of the player's own |
| **Characters and intel** | | |
| Characters and location from Local chat logs | 2 | done. Online means an open EVE window on Windows, and a log written in the last hour elsewhere |
| Follow the active character; switch with the focused EVE window | 2 | done on Windows. Switching with the window is open on macOS (needs the screen recording permission) and Linux (Wayland does not allow it). On from the start, unlike SMT |
| Intel channels, clear, ignore and alert filters | 2 | done: "clear" also ends older reports, and questions such as "status" show in the feed but do not alert |
| Intel on the map with fresh, stale and historic ages | 2 | done: with the number of hostiles |
| Danger zone per character | 2 | done |
| Alert sound, volume and window flash | 2 | done on Windows. Three sounds of its own. Sound is untested on macOS and Linux, and flashing is open there |
| Game log panel; decloak and combat notifications | 2 | done: one alert for each fight, for damage taken only. Decloaking is only recognised in English, as in SMT |
| Clear old EVE logs | 2 | done: asks first, with a choice of age |
| **Live data** | | |
| EVE sign-in, several characters, portraits | 3 | - |
| Location and online status from ESI | 3 | - |
| Kills, pods, NPC kills and jumps on the map | 3 | - |
| NPC kill change | 3 | - |
| Sovereignty owner, standings, ADM, vulnerability timers | 3 | - |
| Sovereignty campaigns | 3 | - |
| Faction warfare (a map filter, replacing SMT's two warzone maps) and incursions | 3 | - |
| zKillboard feed, panel and map markers | 3 | - |
| Server status and EVE time | 3 | done: with each source's own state beside it |
| **Navigation** | | |
| Gate routes with waypoints and three modes | 4 | - |
| Set destination and waypoints in game, one or all characters | 4 | - |
| Copy a route as text | 4 | - |
| Ansiblex network: find, import, export, disable | 4 | - |
| Thera, Turnur and Zarzakh connections | 4 | - |
| Jump range display by ship class, in both layouts | 4 | - |
| Capital jump planner: waypoints, avoid list, alternate mids | 4 | - |
| Cyno beacons | 4 | - |
| **Overlay** | | |
| Always-on-top overlay with opacity | 5 | - |
| Click-through with global hotkey (Ctrl+Alt+Shift+T) | 5 | - |
| Hunter and gatherer modes | 5 | - |
| One overlay per character | 5 | - |
| **Remaining panels** | | |
| Signatures from the clipboard | 6 | - |
| Fleet members on the map | 6 | - |
| Metaliminal storms | 6 | - |
| Infrastructure hub upgrades | 6 | - |
| **App** | | |
| Dockable panels, saved layout, reset | 1 | done |
| Every language of CCP's export: English, German, Spanish, French, Japanese, Korean, Russian, Simplified Chinese (SMT has two) | 1, then with each feature | done. The app's own texts still need checking by native speakers |
| Preferences | 1 on, with each feature | wip: map, reports and characters, colours, text size and language |
| Text size; turn off route and jump bridge animations | 1, animations 4 | wip: text size |
| Full screen | 1 | done |
| Always on top, minimise and close to tray | 6 | - |
| Import settings from SMT | 6 | - |
| Update check | 7 | - |
| In-app universe map editing | - | dropped: layouts come from CCP, with corrections in `data/authored` (question 5 in the plan) |

## New, not in SMT


| Feature | Phase | Status |
|---|---|---|
| Quick command box: one shortcut to find a system, change lens or set a destination. Commands arrive with their features | 1 on | wip: finds places, opens panels, layout and text size |
| Data status: whether logs, ESI, zKillboard and EVE-Scout are working, and how old their data is | 2, grows with each source | done for the logs, ESI, zKillboard and insurgencies |
| First-run setup: find the log folder, choose intel channels, and test that a message arrives | 2 | done |
| Spoken alerts, such as "three hostiles, two jumps" | 2 | done on Windows, in languages that have a voice installed. Untested on macOS and Linux |
| Alert rules: what happened, how near to which characters, what to do (sound, notification), and how long before repeating | 2 | done |
| Structured intel: pilots, ships, gates, counts, "clear" and "no visual", following a report across several messages | 2 | done |
| Nearby feed: intel and kills near the player's characters in one list, with sorting and filters | 2, kills 3 | done for intel |
| Gate camps: marked from recent kills at one gate, noting smartbombs and bubbles | 3 | - |
| Roaming gangs: the same pilots across several kills, drawn as a path | 3 | - |
| Bookmarks: the player's own colour and note on a system, with optional alerts | 3 | - |
| Rewind: replay the last hour of intel and kills on the map | 3 | - |
| Insurgencies: corruption and suppression per system | 3 | - |
| Danger on routes: camps, gangs and busy systems along the way, and a safer route beside the shortest | 4 | - |
| Capital jump waits and fatigue on arrival | 4 | - |
| Avoid whole regions and constellations, as well as systems | 4 | - |
| Route strip on the overlay: the route as a row of dots, coloured by danger ahead | 5 | - |
| Paste a local list (pilots by corporation and alliance) or a d-scan (ship summary) | 6 | - |
| Pilot details for a pasted local list: danger, usual ships, likely cyno. Only when asked, because it needs many zKillboard requests | 6 | - |
| Share a setup: export and import lenses, alert rules, intel channels and bookmarks as a file. Never includes sign-ins | 6 | - |

Starting point for a gate camp, to be tuned with real kills: two kills at one gate within 30 minutes, or one kill by four or more pilots within 15.

Considered and left out: preferring jump stops where the player can dock.
