SMTx is a live map and intel companion for EVE Online, for Windows, Linux and Android. A version for macOS will follow. It is the successor to SMT, rebuilt from the ground up.

**This is a beta.** It has mostly been tested on Windows, and the Android app only in an emulator. Read the [known limits](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md#known-limits) and
[report problems](https://github.com/Slazanger/SMTx/issues/new/choose).

**Windows will warn you**, because these files are not signed yet. See the [install guide](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md) for more information.

| System | Download |
|---|---|
| Windows 10 and 11 | `SMTx-…-win-x64-setup….exe`, or the portable zip |
| Linux | `SMTx-…-linux-x64….AppImage` |
| Android 9 and newer | `SMTx-…-android-arm64.apk` |

**v0.0.1-beta.7**

- New: the jump planner shows how many isotopes a route takes. Choose your Jump Fuel Conservation and Jump Freighters skill levels, and which jump freighter you fly, below the ship.
- New: open a jump route in Dotlan from the jump planner.
- New: maps with "Sov owner" can show player-owned sov only, without NPC factions. Turn on "Only show player-owned sov on the map" under Options > Sovereignty.
- New: when you zoom in, the map shows region names in large, faint text behind the systems. Turn off "Large region names" in the map options to hide them.
- Improvement: when you zoom in, all systems on the map change from dots to values at the same time. In the geographic layout, systems that are very close together still change later.
- Changed: settings from earlier versions are no longer used. The app starts with its defaults, without your bookmarks, alert rules, saved views and workspaces, and you need to sign in again. Setups exported from earlier versions cannot be imported. Your old settings file is kept as `settings.unreadable.json`.

**v0.0.1-beta.6**

- New: maps of the two faction warfare warzones, using the layout from EVE's official faction warfare website. Pick "Frontlines" in the list of regions.
- New: alliance names and tickers are coloured by your active character's standing towards them: red, orange, light blue or blue. The standing follows the name, such as [−10.0]. Turn off "Colour alliance text based on standings" under Options > Appearance for plain names.
- New: systems on the map can be shown in their sov owner's colour. Pick "Sov owner" as the value. The key on the map lists the owners, and their logos show when you zoom in.
- New: owners that are NPC factions, such as Caldari State, have "[NPC]" after their names.
- New: the Characters window shows each character's home station, implants and jump clones. This needs new permissions, so sign in again to see them.
- New: choose where each workspace's panels go, under Options > Workspaces. Drag panels to other groups or to an edge in a small picture of the window.
- New: the workspace "Faction Warfare", with a map of each warzone.
- Changed: Explore, Hunt, Intel, Travel and Strategic have different panels and map layers. Workspaces you have changed stay as they are.
- New: choose what each map of a workspace opens with: the universe, a region or a faction warfare warzone. This is also under Options > Workspaces.
- New: the map can show the home stations and jump clones of your characters. Turn them on in the map options.
- New: kill lists show the overview icon of the ship that was lost.
- New: the kills panel has a column with the ticker of the alliance that lost the ship (if there is room for it).
- Improvement: click an owner in the key on the map to highlight their systems. The key is now at the top left.
- Improvement: systems with the same owner form continuous areas on the map, with stronger colours in dark colour schemes.
- Improvement: the connections between systems are brighter in dark colour schemes, and thicker when you zoom in.
- Improvement: characters and their status are easier to read.
- Improvement: the app uses the same terms as EVE and its players, in all eight languages.
- Changed: the panel "Local and d-scan" was removed. Signatures and hub upgrades can still be pasted from the game.
- Changed: NPC factions are shown on the map in the main colour of their logo. The four empires keep their own colours.
- Changed: system cards on the map show ship and pod kills as one total, so that the text fits.
- Fixed: structures, deployables and fighters were listed as unknown ships in the kills panel.
- Fixed: Alparena was not shown as a frontline system when the Caldari held it.

**v0.0.1-beta.5**

- Improvement: kills, gangs, camps and other markers no longer overlap system names.
- Improvement: larger system icons; better readability for systems with NPC stations.
- New: the system panel shows the NPC stations by name with their services.
- Changed: the default theme is now Ash.
- Changed: adjusted the map background.
- Fixed: changing the theme could freeze the web version.
- Fixed: the map did not always keep the colour scheme you picked.
- Fixed: the longest system names no longer overlap system edges.

**v0.0.1-beta.4**

- New: an app for Android phones and tablets. See the [install guide](https://github.com/Slazanger/SMTx/blob/main/docs/installing.md#android) for how to install it.

**v0.0.1-beta.3**

Initial test release
