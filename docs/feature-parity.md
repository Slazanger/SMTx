# Feature parity with SMT

Based on SMT 1.50. The phases are those in [PLAN.md](PLAN.md). Status: `-` not started, `wip`, `done`, `dropped` (say why).

| Feature | Phase | Status |
|---|---|---|
| **Maps** | | |
| Region map with pan, zoom and system search (the universe map, zoomed in) | 1 | done |
| One region on its own, with the neighbouring systems beyond its gates, per map panel | 1 | done: CCP's layout instead of SMT's. The neighbours are the systems one gate away and the far ends of jump bridges, positioned by the app. The 158 systems further out that SMT also shows, across 27 regions, are left out ([decision 0015](decisions/0015-a-region-on-its-own.md)) |
| Universe map | 1 | done |
| Switch between schematic and geographic layouts, per map panel (new) | 1 | done for the whole map. A region on its own is always schematic |
| Region names behind the systems when zoomed in (new) | 1 | done for the whole map, not in overlays. They can be turned off |
| Exits to neighbouring regions | 1 | done: labels at the gate on the whole map, and the neighbour's systems on the map of one region |
| Zoom levels, with a fixed position for each kind of mark (new) | 1 | done for the existing marks |
| Values: intel (2), ratting and sovereignty (3), travel (4), saved views, extra value as text or background colour (new) | 2-6 | done: the values, the background, and views that the player saves under a name. The extra value is the background or the second line of a card; it cannot be chosen freely as text |
| Constellation layer: names, borders, highlight, search and totals (new) | 1, totals 3 | done: the totals are for the chosen value. Showing all borders at once is an option, off by default |
| Yasna Zakh map | 1 | done: a region like the others |
| Regions overview | 1 | done: a click selects a region, a double-click opens its map; an option restores opening with one click. Gates to neighbours light up for the region under the pointer and the selected region, and the active route is marked where it crosses a border by stargate. New here: a choice of one subject to show on the boxes (standings, sovereignty, NPC kills, player kills, jumps, intel, incursions, insurgencies or storms), a bar that compares counts with those of the other regions, a focus mode for regions one to three connections away, zoom, search, and details in four tabs |
| Security colouring, true security, simple view | 1 | done: the simple view (high, low, null) is the default, and unlike in SMT, true security does not darken it |
| Static markers: stations, ice belts, Jove observatories, points of interest, Triglavian and EDENCOM systems | 1 | done: systems with stations are square at every zoom level, others are round. The details list the stations' names and services (new) |
| System details: everything about the selected system, in a panel with tabs for an overview, navigation, activity and details (SMT has a popup) | 1, grows with each phase | done for phase 1 |
| Marker for blue A0 stars | 1 | done: from CCP's export, which gives the same systems as SMT's list |
| Map legend | 6 | done: a button on each map explains its value, its background, and the markers and colours in use |
| Right-click menu: copy name, in-game link, Dotlan, zKillboard, show in universe | 1 | done: also selects the system. It shows where the system is and how far away, with the other actions in submenus |
| Custom colour schemes | 1 | done: the player can make several. The map follows the app's theme unless the player picks a scheme |
| **Characters and intel** | | |
| Characters and location from Local chat logs | 2 | done. Online means an open EVE window on Windows, and a log written in the last hour elsewhere. A game log started before a character is chosen does not name anybody and is ignored |
| Follow the active character; switch with the focused EVE window | 2 | done on Windows. A drop-down at the top of the main window shows the active character and changes it, on every platform. Pinning, and whether the EVE window decides, are in the options under Characters. Switching with the window is not available yet on macOS (needs the screen recording permission) or Linux (Wayland does not allow it). On by default, unlike in SMT |
| Intel channels, clear, ignore and alert filters | 2 | done: "clear" also ends older reports, and questions such as "status" appear in the feed but do not trigger alerts |
| Intel on the map with fresh, stale and historic ages | 2 | done: with the number of hostiles |
| Danger zone per character | 2 | done. Alerts can also be turned off for a character. The schematic layout has a line around all zones |
| Alert sound, volume and window flash | 2 | done on Windows. The app has three sounds of its own. Sound is untested on macOS and Linux, and flashing is not available there yet |
| Game log panel; decloak and combat notifications | 2 | done: one alert for each fight, for damage taken only. Decloaking is only recognised in English, as in SMT. The panel sorts events into categories, filters and searches them, groups repeated ones and can pause while the player reads. Market, travel and routine messages are only recognised in English |
| Clear old EVE logs | 2 | done: asks first, and lets the player choose the age |
| **Live data** | | |
| EVE sign-in, several characters, portraits | 3 | wip: a window has a list of characters that can be searched and filtered, and a page for each one with tabs for an overview, the map and alerts, navigation and permissions. There is also a page that compares all characters and one for signing in. Sign-in, the EVE client and following on the map each show their own state. Built and tested against a made-up sign-in server, not yet with a real character. The build adds the client ID ([decision 0011](decisions/0011-sign-in.md)) |
| Location and online status from ESI | 3 | wip: built, works alongside the logs, not yet tried with a real character. Logs take priority because they are quicker |
| Kills, pods, NPC kills and jumps on the map | 3 | done: as values, with totals for each constellation. The map shows one value at a time ([decision 0004](decisions/0004-map-information-density.md)) |
| NPC kill change | 3 | done: from ESI's own hourly data instead of Dotlan, so the app must have been running for an hour |
| Sovereignty owner, standings, ADM, vulnerability timers | 3 | done, standings not yet tried with a real character. Standings and owners can be the background or the colour of the systems, and the key on the map names the owners in both cases. When owners set the colour of the systems, the cards show their logos. Standings are read for every signed-in character: the active character's are used, panels say whose they are, and the details and the list of owners name the characters whose standings differ. A local list is judged by the player's own character on it. The full list of owners is in the sovereignty panel. The panel has three tabs: an overview of the region, its owners with their share of all its systems (those without a known owner count too), and the timers. Owners are shown with their logos from EVE's image server, and with the main colour of the logo on the map and in every list, except that the four empires keep fixed colours. Alliances that never submitted a logo get a made-up colour. A gap surrounded by one owner's systems is filled with their colour too, and the colours are stronger on dark schemes. A key on the map names the owners in view and can be collapsed. If the map shows owners, selecting one in the panel or in the key highlights their systems with a bright outline and dims the others. One button makes the map show owners, and another leaves only one owner on the map. The regions overview shows the average standing where it is not near zero, in highsec too, unless another subject is chosen; the alliance takes priority over its corporation, where SMT adds both. Wherever alliance names and tickers are shown, they have the colour of the active character's standing, in shades that are readable as text; neutral ones keep the usual colour. The standing follows the name as a number. An option turns off both. Owners that are factions have "[NPC]" after their names, and an option leaves them off the map, so that only alliances show |
| Sovereignty campaigns | 3 | done: with an estimate of how many nodes each side still needs, worked out from the score as in SMT. They can be sorted, and filtered by region, structure, defender and time |
| Faction warfare and incursions | 3 | done. SMT's two warzone maps are "Frontlines" in the list of regions, laid out as on EVE's website, with a switch between the wars ([decision 0025](decisions/0025-frontlines.md)). Every other map can show the war too. The advantage of each side is missing, because ESI does not have it. The conflicts panel has five tabs: an overview of nearby conflicts, incursions, insurgencies, storms and faction warfare. It lists the most contested systems, and one button makes the map show the subject of the open tab |
| zKillboard feed, panel and map markers | 3 | done: with the same rows and three views as the nearby feed. Each kill has the overview icon of what was lost, structures and fighters included, and the ticker of the alliance that lost it (new). Losses to NPCs are left out, because they say nothing about danger from players. SMT shows them |
| Server status and EVE time | 3 | done: with the state of each data source beside it |
| **Navigation** | | |
| Gate routes with waypoints and three modes | 4 | done: the same routes as SMT, except through Thera. Options are shared by all characters, but each character can have their own, which are kept while the shared ones are in use |
| Set destination and waypoints in game, one or all characters | 4 | done, tested with made-up servers only. The route panel can also send a route to some characters only, and shows the result for each (new) |
| Copy a route as text | 4 | done, for jumps too |
| Ansiblex network: find, import, export, disable | 4 | done: exports to the clipboard. Bridges that are turned off stay off after a restart. SMT's letter-by-letter search is left out. Unlike in SMT, each character only travels over the bridges of its own alliance ([decision 0014](decisions/0014-characters-by-their-own-facts.md)) |
| Thera, Turnur and Zarzakh connections | 4 | done: takes the ship size into account. Zarzakh is off by default, because its gates lock |
| Jump range display by ship class, in both layouts | 4 | done: marks on the systems, no circles. A character can have a ship and a skill of their own (new) |
| Capital jump planner: waypoints, avoid list, alternate mids | 4 | done: the route is planned from a start, a destination and a ship. Any midpoint can be replaced, as often as wanted: the jumps before it stay, and the rest is replanned. The panel shows the route as a timeline with the wait before each jump and the fatigue after it, and the map numbers the stops. The alternatives for the chosen midpoint are marked on the map, and can be picked from its menu. Waypoints are visited in the order of their list, and one added from the map is inserted where the detour is shortest. The route can be copied as text to share, with the ship, the distances, the waits and the isotopes, and opened in Dotlan with the same stops. The avoid list is shared with gate routes |
| Cyno beacons | 4 | done |
| **Overlay** | | |
| Always-on-top overlay with opacity | 5 | done: not tried beside EVE, on macOS, or on a Linux desktop. Wayland controls which windows stay on top |
| Click-through with global hotkey (Ctrl+Alt+Shift+T) | 5 | done: no hotkey on macOS and Wayland, where the panel and the menu are used instead |
| Hunter and gatherer modes | 5 | done: intel ages, character names and jump bridges follow the main map instead of settings of their own |
| One overlay per character | 5 | done: in addition to the one that follows the active character |
| **Remaining panels** | | |
| Signatures from the clipboard | 6 | done: in every language of the game, saved at once. Signatures missing from a new list are marked, and can be removed with one click. A wrong type is corrected. Not tried with a list from a running client |
| Fleet members on the map | 6 | done: names, with the ship if wanted, or the number of members, and a panel with the list. It says why there is no list: no permission, no fleet, or not the fleet boss, the only one to whom ESI shows the members. Needs one more permission, so characters have to sign in again. Tested with made-up servers only |
| Metaliminal storms | 6 | done: from EVE-Scout's public service, requested once an hour, instead of reading a web page. Shown as a map background, in the conflicts panel, where they can be sorted and filtered, and in the details. The service only reports how long a storm has been in its current system, so there is no way to tell when it will move |
| Infrastructure hub upgrades | 6 | done: a map value that counts the upgrades online, a panel to paste, edit and copy lists in SMT's format, and the details. ESI only shows them to a corporation's own station managers, so the player still has to enter them |
| **App** | | |
| Dockable panels, saved layout, reset | 1 | done |
| Every language of CCP's export: English, German, Spanish, French, Japanese, Korean, Russian, Simplified Chinese (SMT has two) | 1, then with each feature | done. The app's own translations still need checking by native speakers |
| Preferences | 1 on, with each feature | done: a window with a tab for each subject, opened from the menu, the find box or the button in a panel. Alerts, EVE logs and sharing are only found there. Settings for a single character are in the Characters window. Route options stay in the route panel |
| Text size; turn off route and jump bridge animations | 1, animations 4 | done: the dots on jump bridges are off by default, so that the map is not redrawn constantly |
| Full screen | 1 | done |
| Always on top, minimise and close to tray | 6 | done: for the main window. Closing to the tray no longer needs minimising to it. In the tray, everything keeps running and overlays stay open; "Quit" in either menu closes the app. A desktop without a tray (plain GNOME) says so. Looked at on Windows only |
| Import settings from SMT | 6 | done: window, map, reports, alerts, overlay, colours that were changed, channels and words, jump bridges, beacons, hub upgrades and new signatures. The player sees what was found and chooses what to import. Not imported: sign-ins and the settings of each character, because SMT keeps both in one file, which is never opened; and custom layouts and drawings, which have no equivalent here |
| Update check | 7 | done: checks at startup and once a day, unless turned off. Only offers newer versions (SMT offers any different version, even an older one). Downloading and installing each take one click. Tried with a folder on Windows, not with GitHub |
| In-app universe map editing | - | dropped: layouts come from CCP, with corrections in `data/authored` (question 5 in the plan) |

## New, not in SMT


| Feature | Phase | Status |
|---|---|---|
| Quick command box: one shortcut to find a system, change the value or set a destination. Commands are added along with their features | 1 on | done: finds places, opens panels, changes value, background, layout and text size, pastes, and sets the selected system as destination or waypoint |
| Data status: whether logs, ESI, zKillboard and EVE-Scout are working, and how old their data is | 2, grows with each source | done for the logs, ESI, zKillboard and insurgencies |
| First-run setup: find the log folder, choose intel channels, and test that a message arrives | 2 | done |
| Spoken alerts, such as "three hostiles, two jumps" | 2 | done on Windows, in languages that have a voice installed. Untested on macOS and Linux |
| Alert rules: what happened, how close to which characters, what to do (sound, notification), and how long to wait before repeating | 2 | done |
| Structured intel: pilots, ships, gates, counts, "clear" and "no visual", following a report across several messages | 2 | done |
| Nearby feed: intel and kills near the player's characters in one list, with sorting and filters | 2, kills 3 | done: as rows with columns, in full, or grouped by system, and the choice is remembered. It can also be filtered by kind of event and by time |
| Gatecamps: detected from recent kills at one gate, noting smartbombs and bubbles | 3 | done, and labelled as a guess. Listed with the gangs in a panel of their own. The rule below has not been tuned against a real camp |
| Roaming gangs: the same pilots across several kills, drawn as a path | 3 | done, and labelled as a guess |
| Bookmarks: the player's own colour and note on a system, with optional alerts | 3 | done |
| Rewind: replay the last hour of intel and kills on the map | 3 | done. Characters and hourly data still show the present |
| Insurgencies: corruption and suppression per system | 3 | done: from an undocumented address of EVE's website, so it can stop working |
| Danger on routes: camps, gangs and busy systems along the way, and a safer route beside the shortest | 4 | done |
| Capital jump waits and fatigue on arrival | 4 | done |
| Isotopes needed for a jump route | 4 | done: for the ship, Jump Fuel Conservation and Jump Freighters. Jump Drive Economizers are not counted |
| Avoid whole regions and constellations, as well as systems | 4 | done |
| Route strip on the overlay: the route as a row of dots, coloured by danger ahead | 5 | done |
| Paste a local list (pilots by corporation and alliance) or a d-scan (ship summary) | 6 | dropped: it was built, and removed on 30 December 2026 because the maintainer no longer wants it |
| Pilot details for a pasted local list: danger, usual ships, likely cyno. Only when asked, because it needs many zKillboard requests | 6 | dropped, with the lists |
| Clones, implants and home station of each signed-in character, in a tab of their page. Implants are icons that show their name, as in the game | after 7 | done: compared with the game for a real character, on Windows only. Needs two more permissions at EVE (and the one to read structures), so characters have to sign in again. Structures only have a name if the character may see them. The data is only requested while the Characters window is open |
| Home stations and jump clones on the map: a house and a clone icon beside the systems, each turned on in the map options, with the details showing whose they are | after 7 | done, and off by default. Needs the same permissions. A clone in a structure that the character may not see does not appear on the map. Tested with made-up servers, and only checked in pictures of made-up data on Windows |
| App log: what the app did and what went wrong, in the options and in a file, to read or to copy into a report. Sign-ins and names are left out | after 7 | done. Looked at on Windows only |
| Workspaces: a drop-down with presets of panels, value, background and layers for exploring, hunting, intel, sovereignty and travel, alongside the player's own | after 7 | done: changing anything on the screen turns the current workspace into Custom ([decision 0017](decisions/0017-workspaces.md)). In the options, the player can change the contents of each workspace, with as many maps as wanted, reset a built-in one, add named workspaces, arrange the panels in a picture of the window, and choose what each map opens with ([decision 0018](decisions/0018-workspaces-of-the-player.md)). Danger zones stay with the character, and switching does not affect following or the map position |
| Workspaces in the title bar: Explore, Hunt, Intel, Travel, Strategic and Faction Warfare as tabs, with saving, naming and resetting possible without opening the options | after 7 | done ([decision 0019](decisions/0019-workspaces-in-the-title-bar.md)). Only checked in pictures of made-up data on Windows |
| Six themes for the app, which the map can follow or not, brightness of systems and gates, three densities, reduced motion and a thicker keyboard focus outline, on one page of the options | after 7 | done: a theme immediately changes everything that is open ([decision 0020](decisions/0020-themes.md)). Touch sizes were not tried on a touch screen |
| Share a setup: export and import saved views, alert rules, intel channels and bookmarks as a file. Never includes sign-ins | 6 | done: saved views, alert rules except those for single characters, intel channels and words, and bookmarks, which are not selected by default. Imported content is checked, shown, and added to the player's existing setup |

Initial rule for a gatecamp, to be tuned with real kills: two kills at one gate within 30 minutes, or one kill by four or more pilots within 15.

Considered and left out: preferring jump stops where the player can dock.
