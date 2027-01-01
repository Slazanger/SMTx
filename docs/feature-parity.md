# Feature parity with SMT

Taken from SMT 1.50. Phases are those in [PLAN.md](PLAN.md). Status: `-` not started, `wip`, `done`, `dropped` (say why).

| Feature | Phase | Status |
|---|---|---|
| **Maps** | | |
| Region map with pan, zoom and system search (the universe map, zoomed in) | 1 | done |
| One region on its own, with the systems beyond its gates beside it, per map panel | 1 | done: CCP's layout instead of SMT's. Neighbours are the systems one gate away and the ends of jump bridges, placed by the app. The 158 systems further out that SMT also shows in 27 regions are left out ([decision 0015](decisions/0015-a-region-on-its-own.md)) |
| Universe map | 1 | done |
| Switch between schematic and geographic layouts, per map panel (new) | 1 | done for the whole map. A region on its own is always schematic |
| Names of regions behind the systems when zoomed in (new) | 1 | done for the whole map, not in overlays. They can be turned off |
| Exits to neighbouring regions | 1 | done: labels at the gate on the whole map, the neighbour's systems on the map of one region |
| Zoom levels, with a fixed place for each kind of mark (new) | 1 | done for the marks that exist |
| Lenses: intel (2), ratting and sovereignty (3), travel (4), saved custom lenses, extra value as text or background colour (new) | 2-6 | done: the lenses, the background, and views that the player saves under a name. The extra value is the background or the second line of a card; it cannot be chosen freely as text |
| Constellation layer: names, borders, highlight, search and totals (new) | 1, totals 3 | done: the totals are those of the chosen lens. All borders at once are an option, off by default |
| Yasna Zakh map | 1 | done: a region like the others |
| Regions overview | 1 | done: a click selects a region, a double-click opens its map; an option brings back opening with one click. Gates to neighbours light up under the pointer and from the selected region, and the active route is marked where it crosses a border by stargate. New here: one subject at a time on the boxes (standings, sovereignty, NPC kills, player kills, jumps, intel, incursions, insurgencies or storms), a bar that compares counts with those of the other regions, a focus on what is one to three connections away, zoom, search, and details in four tabs |
| Security colouring, true security, simple view | 1 | done: the simple view (high, low, null) is the default, and true security does not darken it as in SMT |
| Static markers: stations, ice belts, Jove observatories, points of interest, Triglavian and EDENCOM systems | 1 | done: systems with stations are square at every zoom level, others round. The details list their names and services (new) |
| System details: everything about the selected system, in a panel with tabs for an overview, navigation, activity and details (SMT has a popup) | 1, grows with each phase | done for phase 1 |
| Marker for blue A0 stars | 1 | done: from CCP's export, which gives the same systems as SMT's list |
| Map legend | 6 | done: a button on each map explains its lens, its background, and the markers and colours in use |
| Right-click menu: copy name, in-game link, Dotlan, zKillboard, show in universe | 1 | done: also selects the system. It says where the system is and how far, and has the rest of what can be done with it in submenus |
| Custom colour schemes | 1 | done: several of the player's own. The map goes with the theme of the app unless the player picks a scheme |
| **Characters and intel** | | |
| Characters and location from Local chat logs | 2 | done. Online means an open EVE window on Windows, and a log written in the last hour elsewhere. A game log from before a character is chosen names nobody and is left alone |
| Follow the active character; switch with the focused EVE window | 2 | done on Windows. A drop-down at the top of the main window shows who it is and changes it, on every system. Pinning, and whether the EVE window decides, are in the options under Characters. Switching with the window is open on macOS (needs the screen recording permission) and Linux (Wayland does not allow it). On from the start, unlike SMT |
| Intel channels, clear, ignore and alert filters | 2 | done: "clear" also ends older reports, and questions such as "status" show in the feed but do not alert |
| Intel on the map with fresh, stale and historic ages | 2 | done: with the number of hostiles |
| Danger zone per character | 2 | done. Alerts can also be off for a character. The schematic layout has a line around all zones |
| Alert sound, volume and window flash | 2 | done on Windows. Three sounds of its own. Sound is untested on macOS and Linux, and flashing is open there |
| Game log panel; decloak and combat notifications | 2 | done: one alert for each fight, for damage taken only. Decloaking is only recognised in English, as in SMT. The panel sorts events into categories, filters and searches them, groups repeated ones and can wait while the player reads. Market, travel and routine messages are only recognised in English |
| Clear old EVE logs | 2 | done: asks first, with a choice of age |
| **Live data** | | |
| EVE sign-in, several characters, portraits | 3 | wip: a window has a list of the characters that can be searched and filtered, and a page for each with tabs for an overview, the map and alerts, navigation and permissions. Another page compares all of them, and one is for signing in. Sign-in, the EVE client and following on the map each have a state of their own. Built and tested against a made-up sign-in server, not yet with a real character. The build adds the client ID ([decision 0011](decisions/0011-sign-in.md)) |
| Location and online status from ESI | 3 | wip: built, works beside the logs, not yet tried with a real character. Logs count first because they are quicker |
| Kills, pods, NPC kills and jumps on the map | 3 | done: as lenses, with totals for each constellation. One value at a time ([decision 0004](decisions/0004-map-information-density.md)) |
| NPC kill change | 3 | done: from ESI's own hours instead of Dotlan, so it needs the app to have run for an hour |
| Sovereignty owner, standings, ADM, vulnerability timers | 3 | done, standings not yet tried with a real character. They and the owners can be the background or the colour of the systems, and the key on the map names the owners for both. With owners as the colour of the systems, the cards show their logos. They are read for every signed-in character: the active one counts, panels say whose they are, and the details and the list of owners name those who disagree. A local list is judged by the own character on it. The full list of owners is in the sovereignty panel. The panel has three tabs: an overview of the region, its owners with their share of all its systems (those without a known owner count too), and the timers. Owners have their logos from EVE's image server, and the main colour of theirs on the map and in every list, except that the four empires keep fixed colours. Alliances that never sent in a logo have a made-up colour. A blank place that systems of one owner surround has their colour too, and on dark schemes the colours are stronger. A key on the map names the owners in view and can be folded. Selecting an owner in the panel or in the key highlights their systems where the map shows owners, with a bright outline and the others fainter, one button makes the map show that, and another leaves only one owner on the map. The regions overview shows the average standing where it is not near zero, in high security too, unless another subject is chosen; the alliance counts before its corporation, where SMT adds both. Names and tickers of alliances have the colour of the active character's standing wherever they are shown, in shades that can be read as text; neutral ones keep the usual colour. The standing follows the names as a number. An option turns off both. Owners that are factions have "[NPC]" after their names, and an option leaves them off the map, so that only alliances show |
| Sovereignty campaigns | 3 | done: with about how many nodes each side still needs, worked out from the score as in SMT. They can be sorted, and filtered by region, structure, defender and time |
| Faction warfare and incursions | 3 | done. SMT's two warzone maps are "Frontlines" in the list of regions, laid out as on EVE's website, with a switch between the wars ([decision 0025](decisions/0025-frontlines.md)). Every other map can show the war too. The advantage of each side is missing, because ESI does not have it. The conflicts panel has five tabs: an overview with what is near, incursions, insurgencies, storms and faction warfare. It lists the most contested systems, and one button makes the map show what the open tab is about |
| zKillboard feed, panel and map markers | 3 | done: with the same rows and three views as the nearby feed. Each kill has the overview icon of what was lost, structures and fighters included, and the ticker of the alliance that lost it (new). Losses to computer players are left out, because they say nothing about danger from players. SMT shows them |
| Server status and EVE time | 3 | done: with each source's own state beside it |
| **Navigation** | | |
| Gate routes with waypoints and three modes | 4 | done: the same ways as SMT, except through Thera. Options are shared by all characters, and one can have their own, which are kept while the shared ones are in use |
| Set destination and waypoints in game, one or all characters | 4 | done, tested with made-up servers only. The route panel can also send to some characters, and says for each what came of it (new) |
| Copy a route as text | 4 | done, for jumps too |
| Ansiblex network: find, import, export, disable | 4 | done: exports to the clipboard. Bridges that are off stay off after a restart. SMT's search letter by letter is left out. Unlike in SMT, each character only travels over the bridges of its own alliance ([decision 0014](decisions/0014-characters-by-their-own-facts.md)) |
| Thera, Turnur and Zarzakh connections | 4 | done: with the size of the ship. Zarzakh is off by default, because its gates lock |
| Jump range display by ship class, in both layouts | 4 | done: marks on the systems, no circles. A character can have a ship and a skill of their own (new) |
| Capital jump planner: waypoints, avoid list, alternate mids | 4 | done: a start, an end and a ship give the way. Any stop between can be another one, again and again: the jumps before it stay, and the rest is planned again. The panel shows the way as a timeline with the wait before each jump and the fatigue after it, and the map numbers the stops. The other systems for the stop in question are marked on the map, and can be taken from its menu. Waypoints are gone to in the order of their list, and one from the map is added where the detour is shortest. The way can be copied as text to share, with the ship, the distances, the waits and the isotopes, and opened in Dotlan with the same stops. One avoid list with gate routes |
| Cyno beacons | 4 | done |
| **Overlay** | | |
| Always-on-top overlay with opacity | 5 | done: not tried beside EVE, on macOS, or on a Linux desktop. Wayland decides itself what lies on top |
| Click-through with global hotkey (Ctrl+Alt+Shift+T) | 5 | done: no keys on macOS and Wayland, where the panel and the menu do it |
| Hunter and gatherer modes | 5 | done: intel ages, character names and jump bridges follow the main map instead of settings of their own |
| One overlay per character | 5 | done: beside the one that follows the active character |
| **Remaining panels** | | |
| Signatures from the clipboard | 6 | done: in every language of the game, saved at once. Those missing from a new list are marked, and go with one click. A type that was wrong is corrected. Not tried with a list from a running client |
| Fleet members on the map | 6 | done: names, with the ship if wanted, or the number of members, and a panel with the list. It says why there is no list: no permission, no fleet, or not its boss, whom alone ESI tells. Needs one more permission, so characters have to sign in again. Tested with made-up servers only |
| Metaliminal storms | 6 | done: from EVE-Scout's public service, asked once an hour, instead of reading a web page. Shown as the ground of a map, in the conflicts panel, where they can be sorted and filtered, and in the details. The service only says how long a storm has been where it is, so nothing says when it moves on |
| Infrastructure hub upgrades | 6 | done: a subject of the map that counts those online, a panel to paste, write and copy lists in SMT's form, and the details. ESI has them only for a corporation's own station managers, so they still come from the player |
| **App** | | |
| Dockable panels, saved layout, reset | 1 | done |
| Every language of CCP's export: English, German, Spanish, French, Japanese, Korean, Russian, Simplified Chinese (SMT has two) | 1, then with each feature | done. The app's own texts still need checking by native speakers |
| Preferences | 1 on, with each feature | done: a window with a tab for each subject, opened from the menu, the find box or the button in a panel. Alerts, EVE logs and sharing are only there. What belongs to a character is in the window of the characters. The options of a route stay in its panel |
| Text size; turn off route and jump bridge animations | 1, animations 4 | done: the dots on jump bridges are off by default, so that the map can rest |
| Full screen | 1 | done |
| Always on top, minimise and close to tray | 6 | done: for the main window. Closing to the tray no longer needs minimising to it. In the tray everything goes on and overlays stay open; "Quit" in both menus ends the app. A desktop without a tray (plain GNOME) says so. Looked at on Windows only |
| Import settings from SMT | 6 | done: window, map, reports, alerts, overlay, colours that were changed, channels and words, jump bridges, beacons, hub upgrades and new signatures. The player sees what there is and chooses. Not taken: sign-ins and what is saved for each character, because SMT keeps both in one file, which is never opened; custom layouts and drawings, which have no place here |
| Update check | 7 | done: looks at the start and once a day, unless turned off. Offers only newer versions (SMT offers any other one, older too), and can download and install them after a click each. Tried with a folder on Windows, not with GitHub |
| In-app universe map editing | - | dropped: layouts come from CCP, with corrections in `data/authored` (question 5 in the plan) |

## New, not in SMT


| Feature | Phase | Status |
|---|---|---|
| Quick command box: one shortcut to find a system, change lens or set a destination. Commands arrive with their features | 1 on | done: finds places, opens panels, changes lens, background, layout and text size, pastes, and sets the selected system as destination or waypoint |
| Data status: whether logs, ESI, zKillboard and EVE-Scout are working, and how old their data is | 2, grows with each source | done for the logs, ESI, zKillboard and insurgencies |
| First-run setup: find the log folder, choose intel channels, and test that a message arrives | 2 | done |
| Spoken alerts, such as "three hostiles, two jumps" | 2 | done on Windows, in languages that have a voice installed. Untested on macOS and Linux |
| Alert rules: what happened, how near to which characters, what to do (sound, notification), and how long before repeating | 2 | done |
| Structured intel: pilots, ships, gates, counts, "clear" and "no visual", following a report across several messages | 2 | done |
| Nearby feed: intel and kills near the player's characters in one list, with sorting and filters | 2, kills 3 | done: as lines in columns, in full, or grouped by system, which is remembered. Also filters by kind of event and by time |
| Gate camps: marked from recent kills at one gate, noting smartbombs and bubbles | 3 | done, and called a guess. Listed with the gangs in a panel of their own. The rule below has not been tuned beside a real camp |
| Roaming gangs: the same pilots across several kills, drawn as a path | 3 | done, and called a guess |
| Bookmarks: the player's own colour and note on a system, with optional alerts | 3 | done |
| Rewind: replay the last hour of intel and kills on the map | 3 | done. Characters and hourly data stay as they are now |
| Insurgencies: corruption and suppression per system | 3 | done: from an undocumented address of EVE's website, so it can stop working |
| Danger on routes: camps, gangs and busy systems along the way, and a safer route beside the shortest | 4 | done |
| Capital jump waits and fatigue on arrival | 4 | done |
| Isotopes that a jump route takes | 4 | done: for the ship, Jump Fuel Conservation and Jump Freighters. Jump Drive Economizers are not counted |
| Avoid whole regions and constellations, as well as systems | 4 | done |
| Route strip on the overlay: the route as a row of dots, coloured by danger ahead | 5 | done |
| Paste a local list (pilots by corporation and alliance) or a d-scan (ship summary) | 6 | dropped: it was built, and removed on 30 December 2026 because the maintainer no longer wants it |
| Pilot details for a pasted local list: danger, usual ships, likely cyno. Only when asked, because it needs many zKillboard requests | 6 | dropped, with the lists |
| Clones, implants and home station of each signed-in character, in a tab of their page. Implants are icons that say their name, as in the game | after 7 | done: compared with the game for a real character, on Windows only. Needs two more permissions at EVE (and the one to read structures), so characters have to sign in again. Structures have a name only if the character may see them. Asked for only while the window of the characters is open |
| Home stations and jump clones on the map: a house and a clone beside the systems, each turned on in the options of the map, and whose they are in the details | after 7 | done, and off until turned on. Needs the same permissions. A clone in a structure that the character may not see is nowhere on the map. Tested with made-up servers, and looked at in pictures of made-up data on Windows only |
| App log: what the app did and what went wrong, in the options and in a file, to read or to copy into a report. Sign-ins and names are left out | after 7 | done. Looked at on Windows only |
| Workspaces: a drop-down with presets of panels, lens, ground and layers for exploring, hunting, intel, sovereignty and travel, beside the player's own | after 7 | done: a change on the screen makes what is shown Custom ([decision 0017](decisions/0017-workspaces.md)). The options change what is in each workspace, bring one of the app back to how it came, with as many maps as wanted, add workspaces with names, set where the panels are in a picture of the window, and choose what each map opens with ([decision 0018](decisions/0018-workspaces-of-the-player.md)). Danger zones stay with the character, and following and the place of the map stay as they are |
| Workspaces in the title bar: Explore, Hunt, Intel, Travel, Strategic and Faction Warfare as tabs, and saving, naming and bringing back without the options | after 7 | done ([decision 0019](decisions/0019-workspaces-in-the-title-bar.md)). Only looked at in pictures of made-up data on Windows |
| Six themes for the app, the map with or without them, brightness of systems and gates, three densities, less motion and a strong keyboard frame, on one page of the options | after 7 | done: a theme changes everything that is open at once ([decision 0020](decisions/0020-themes.md)). Touch sizes were not tried on a touch screen |
| Share a setup: export and import lenses, alert rules, intel channels and bookmarks as a file. Never includes sign-ins | 6 | done: saved views, alert rules without those for single characters, intel channels and words, and bookmarks, which are off at first. What comes in is checked, shown, and added to what the player has |

Starting point for a gate camp, to be tuned with real kills: two kills at one gate within 30 minutes, or one kill by four or more pilots within 15.

Considered and left out: preferring jump stops where the player can dock.
