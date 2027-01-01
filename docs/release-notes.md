SMTx is a live map and intel companion for EVE Online, for Windows, Linux and Android. A version for macOS will follow. It is the successor of SMT, rebuilt from the ground up.

**This is a beta.** It was tested mostly on Windows, and the Android app only on an emulator. Please read [what is not certain yet](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md#known-limits) and
[report problems](https://github.com/Slazanger/SMTx/issues/new/choose).

**Windows will warn you**, because these files are not signed yet. See the [install guide](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md) for more Info.

| System | Download |
|---|---|
| Windows 10 and 11 | `SMTx-…-win-x64-setup….exe`, or the portable zip |
| Linux | `SMTx-…-linux-x64….AppImage` |
| Android 9 and newer | `SMTx-…-android-arm64.apk` |

**v0.0.1-beta.7**

- New: the jump planner shows how many isotopes a route takes. Choose your levels of Jump Fuel Conservation and Jump Freighters, and which jump freighter you fly, under the ship.
- New: open a jump route in Dotlan from the jump planner.
- New: maps with "Sov owner" can show player-owned sov only, without NPC factions. Turn on "Only show player-owned sov on the map" under Options > Sovereignty.
- New: when you zoom in, the map shows the names of regions large and faint behind the systems. Turn off "Large region names" in the options of the map to hide them.
- Improvement: when you zoom in, all systems on the map change from dots to values at the same time. In the geographic layout, systems that are very close together still change later.

**v0.0.1-beta.6**

- New: maps of the two faction warfare warzones, using the layout from the Official EVE's FW website. Pick "Frontlines" in the list of regions.
- New: the names and tickers of alliances have the colour of your active character's standing towards them: red, orange, light blue or blue. The standing follows the name, such as [−10.0]. Turn off "Colour alliance text based on standings" under Options > Appearance to have plain names.
- New: the systems on the map can have the colour of their sov owner. Pick "Sov owner" as the value. The key on the map lists the owners, and their logos show when you zoom in.
- New: owners that are NPC factions, such as Caldari State, have "[NPC]" after their names.
- New: characters shows their home station, implants and jump clones. This needs new permissions, so sign in again to see them.
- New: set where the panels of each workspace are under Options > Workspaces. Drag panels to other groups or to an edge in a small picture of the window.
- New: the workspace "Faction Warfare", with a map of each warzone.
- Changed: Explore, Hunt, Intel, Travel and Strategic have other panels and map layers. Those that you changed stay as they are.
- New: choose what each map of a workspace opens with: the universe, a region or a warzone of faction warfare. It is under Options > Workspaces too.
- New: the map can show the home stations and jump clones of your characters. Turn them on in the options of the map.
- New: kills in the lists have the overview icon of the ship that was lost.
- New: the kills panel has a column with the ticker of the alliance that lost the ship (if there is room for it).
- Improvement: click an owner in the key on the map to highlight their systems. The key is now at the top left.
- Improvement: systems of one owner form areas without gaps on the map, in stronger colours on dark colour schemes.
- Improvement: the connections between systems are brighter on dark colour schemes, and thicker when you zoom in.
- Improvement: characters and their status are easier to read.
- Improvement: the texts use the words that EVE and its players use, in all eight languages.
- Changed: the panel "Local and d-scan" was removed. Signatures and hub upgrades can still be pasted from the game.
- Changed: NPC factions have the main colour of their logo on the map. The four empires keep their own colours.
- Changed: system cards on the map show ship and pod kills as one total, so that the text fits.
- Fixed: structures, deployables and fighters were listed as an unknown ship in the kills.
- Fixed: Alparena was not shown as a frontline system when the Caldari held it.

**v0.0.1-beta.5**

- Improvement: kills, gangs, camps etc. shouldn't overlap the system names.
- Improvement: larger system icons; better readability for systems with NPC stations.
- New: the system panel shows the NPC stations by name with their services.
- Changed: the default theme is now Ash.
- Changed: adjusted the background of the map.
- Fixed: changing the theme could freeze the web version.
- Fixed: the map did not always keep the colour scheme you picked.
- Fixed: the longest system names no longer overlap system edges.

**v0.0.1-beta.4**

- New: an app for Android phones and tablets. The [install guide](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md#android) says how to install it.

**v0.0.1-beta.3**

Initial test release
