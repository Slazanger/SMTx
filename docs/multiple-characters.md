# Using several characters at once: how it works today, and the options

Status: option 2 was chosen, see [decision 0014](decisions/0014-characters-by-their-own-facts.md). All six slices are built: 1, bridges by alliance; 2, the switch; 3, whose standings; 4, send to some; 5, own ship and alerts; and 6, own route options. "For all characters" is still a single click. The active character changes with the EVE window until the player pins one. Avoided systems, and whether routes are set in the game, are still shared. There is still a single capital jump plan for all characters, with one fatigue value; it uses the active character's ship. Local lists were removed on 30 December 2026. The rest of this document is unchanged since 26 December 2026. It was based on the code at commit d7c73dd, before slice 1, and describes what was missing then.

Examples use invented characters: **Ada**, a main in alliance North; **Bo**, a scout in alliance South; **Cy**, a hauler in a corporation without an alliance.

## The short version

- Positions, danger zones and routes are already kept for each character. Standings and the jump range follow the *active* character. Jump bridges and all route options are shared by all characters.
- **The jump bridges are wrong today for mixed alliances.** Since 22 September 2026, only the alliance that holds a system may use its bridge. SMTx plans routes over every bridge for every character.
- SMTx can work out by itself who may use which bridge, from public data and without a sign-in.
- Recommended: [option 2](#option-2-each-character-by-its-own-facts-recommended). Facts are looked up for each character. Choices stay shared, with a few that can differ for each character.

## Today

"Active" is the one character that `LiveData.Active` names (`LiveData.cs:90`).

| Area | Applies to | How the player can tell | When it goes wrong | Where |
|---|---|---|---|---|
| **Which character is active** | One. On Windows, whoever's EVE window was used last. Otherwise "Follow on the map" in the Characters panel, or a click on a decloak or attack notification. Without either, the online character seen most recently | The word "Active" in the Characters panel, and a filled mark on the map. Nothing in the main window's bar | The panel is closed. It cannot be fixed to one character without permanently turning off "Make the character active whose EVE window I use". Not remembered after a restart | `LiveData.cs:368-382`, `CharactersViewModel.cs:71`, `AlertService.cs:122` |
| **Map follows** | Active | "Follow character" on the map | Two maps cannot follow two characters. Overlays can | `AppServices.cs` |
| **Positions** | Each | Names on the map | – | `LiveData.cs:456` |
| **Danger zone** | Each: on or off, 0 to 10 jumps. Off by default | Characters panel | The map draws all zones as one area, and does not say whose they are | `LiveSettings.cs:51`, `LiveData.cs:462` |
| **Alert range** | Each rule has one range, for all online characters or for those whose names the player enters | The alert names the nearest character | Cy triggers alerts just as Ada does, even when docked. Different ranges need a separate copy of the rule for each character | `AlertRule.cs:52`, `AlertEngine.cs:95` |
| **Distances of intel and kills** | The nearest online character | "Jumps: 3 (Ada)" | The list cannot be limited to one character. Distances only count gates | `LiveData.cs:117` |
| **Jump range** | One ship and one skill level for all. Can start from the active character if the player wants | "Show from my character's location", without naming the character | Ada flies a dreadnought and Cy a jump freighter: the range is wrong for one of them after each switch | `TravelSettings.cs:32`, `JumpService.cs:148` |
| **Capital jump plan** | One for all, with one fatigue value | It does not say whose plan it is | Planning for two pilots | `JumpService.cs:17` |
| **Destination, stops** | Each has their own. "Set destination" applies to the active one, "for all characters" to everybody online, and an overlay to its own character. Forgotten when the app closes | The Route panel says "Start: … (Ada)". The menu item does not name anybody | The player does not know who is active, and sends the wrong one. "All" sends Cy into a war zone too: there is no way to choose just two | `RouteService.cs:92-101`, `SystemActions.cs:87-96` |
| **Waypoints in the game** | Each character whose route changed, if they are signed in and the permission was granted, 0.7 seconds after the change | "Set in the game for Ada". With "all", only the last result stays visible | See above. Characters who are not signed in are skipped without any message | `GameRoutes.cs:113-199` |
| **Route options**: mode, bridges, wormholes, ship size, Zarzakh, avoiding danger, avoided systems | Shared | – | Cy wants highsec only, Bo the shortest route. SMT stores the first few separately for each character | `TravelSettings.cs:21`, [decision 0012](decisions/0012-routes-and-the-game.md) |
| **Jump bridges** | One shared list. It comes from a pasted list, SMT, or a search that combines what every signed-in character can *see* | Nothing says who found a bridge or who may use it | Bo and Cy get routes over North's bridges, and those routes are set in the game. The only way to avoid this is to turn bridges off for everybody | `RouteService.cs:64,357`, `GameRoutes.cs:66-104`, `BridgeSearch.cs:19` |
| **Standings**: map, details, regions, kills, sovereignty, local list | Active, if signed in | A hint at the value: "What your active character thinks". Panels do not say whose standings they show | The colours of the whole map change when the player clicks into Bo's window. An active character known only from logs has no standings, even if others are signed in. Nothing shows that characters disagree | `SignInService.cs:351-373`, `LiveSituation.cs:66` |
| **Friends in a local list** | Active, and all own characters by name | "12 friends are not listed", without saying whose | Ada's list, if viewed while Bo is active, is judged by South's standings | `ScanService.cs:96-99` |
| **Intel** | Shared. A report does not record whose client received it. Standings do not affect it | The channel's name | Two alliances' channels are merged into one stream | `IntelReport.cs:10`, `LogEntries.cs:18` |
| **Overlay** | One that follows the active character, and one for each character. The appearance is shared | Name in its title | It also draws every bridge. It does not show standings | `OverlayViewModel.cs:129`, `OverlaySettings.cs:30` |
| **Fleet** | One: a character who is fleet boss takes priority over the active one | Cannot tell whose fleet it is | Two characters are in two different fleets | `SignInService.cs:367-370` |
| **Signatures** | Shared, by system. A pasted list goes to the selected system or, if none is selected, to the active character's system | "Ada is in …" if that is a different system | Nothing serious | `ScanService.cs:78`, `SignaturesViewModel.cs:127` |
| **Bookmarks, hub upgrades, Thera and Turnur, beacons, notes on pilots** | Shared | – | Beacons usually belong to one alliance too. The others are fine as they are | `Bookmarks.cs`, `HubBook.cs`, `TravelSettings.cs:24` |
| **Permissions at sign-in** | Shared checkboxes, used at the next sign-in | Cannot tell which of them a character granted | "Why does Bo get no waypoints?" has no answer | `SignInService.cs:128` |
| **Settings** | `AppSettings.Characters`, by name: only the danger zone | – | There is room for more | `AppSettings.cs:53` |

**Characters known only from logs** have a position, danger zone, alerts, overlay and a planned route. They have no standings, waypoints, bridge search or fleet. Their character ID is known from the name of the log file (`LogEntries.cs:8`), except in very old logs.

### In old SMT

- Each character keeps their own route mode, use of bridges, Thera, Turnur and Zarzakh, danger zone, and four alert switches (`LocalCharacter.cs:45-65`, `:367-474`).
- The list of bridges is shared, and nothing checks who may use them. However, bridges can be turned off for each character (`LocalCharacter.cs:394`, `:860`). **SMTx lost this.**
- The standings, fleet and route shown are those of the active character, who is picked from a list that is always visible (`MainWindow.Characters.cs:113`).
- "For all" goes to everybody who is online and signed in (`RegionControl.xaml.cs:4153`).

## What EVE allows

Checked on 26 December 2026 against [CCP's specification of ESI](https://esi.evetech.net/meta/openapi.json?compatibility_date=2026-12-01) and CCP's patch notes.

| Question | Answer |
|---|---|
| Who may use a jump bridge? | Only pilots of the alliance that holds sovereignty in the system where the **jump starts**. An access list can shut some of them out, but can no longer let others in. [Patch notes 24.01](https://www.eveonline.com/news/view/patch-notes-version-24-01), entry 2026-09-22.1. The same entry bans capital ships, except Rorquals and both kinds of freighter |
| Is there a list of an alliance's bridges in ESI? | No. The structure search finds the ones a character can see (`esi-search.search_structures.v1`, `esi-universe.read_structures.v1`). Anyone on the access list can look a bridge up, but since September that no longer means they are allowed to use it |
| Who holds a system? | `/sovereignty/systems`, public, every 5 minutes. **SMTx reads it already** |
| Which alliance is a character in? | `POST /characters/affiliation`, public, up to 1000 at once, cached for an hour. **No sign-in needed**, so it also works for characters known only from logs |
| Can the access lists be read? | Only by a manager or administrator of the list (`esi-access.read_lists.v1`), so not by ordinary pilots |
| Standings towards others | Contacts of the character, corporation and alliance, with one permission each, all of which are already requested. The specification does not mention any corporation role being needed for them |
| Are requests for every character too expensive? | No. Limits apply [to each application and character](https://developers.eveonline.com/docs/services/esi/rate-limiting/), and contacts are cached for 5 minutes |
| Waypoints | One request for each character and waypoint (`esi-ui.write_waypoint.v1`). A single request cannot cover several characters |
| Ship, skills, fatigue | `/ship`, `/skills` and `/fatigue`, one new permission each. Jump ranges could be filled in automatically, but every character would have to sign in again |

**Not verified:** any of this with a real character; whether the search still finds bridges that a character sees but may not use; how ESI responds to a waypoint at a structure that the character may not see; whether a
bridge pair can belong to two alliances (each direction is judged separately below, so it would not matter); the capacitor cost of a jump, which routes do not take into account.

## Options

All three need the same rule for bridges: **a character may use a bridge from a system if their alliance holds that system.** They differ in which characters the rest of the app works for.

### Option 1: Everything follows one active character

A switch in the main window's bar shows the active character's portrait and name. The character can be pinned, so that clicking into another EVE window does not change it. Every panel, range, colour and route belongs to that character. Settings stay shared.

### Option 2: Each character by its own facts (recommended)

The switch of option 1, and two rules:

- **Facts** are kept up to date for each character: location, alliance, bridges they may use, standings.
- **Choices** are shared, but a few can differ for each character: danger zone (as today), alerts on or off, ship and skill for jumps, route mode, bridges and wormholes. A setting that differs says so, and has "same as everybody" to switch back.

Lists and alerts work for all characters and name the one they refer to. The map's background shows one point of view at a time: the active character's, with their name.

### Option 3: Groups

The player puts characters into groups such as "North", "South" and "Haulers". Settings, bridge lists, standings, intel channels and alert rules belong to a group. The app shows one group, or all.

### Compared

| | 1: Active only | 2: Own facts | 3: Groups |
|---|---|---|---|
| Switching | Switch and pin | The same | Switch group, then character within it |
| Alert range | One for all, as today | Shared rules. Cy can be excluded with one checkbox | For each group |
| Jump range | Shared ship and skill | Ada: dreadnought. Cy: jump freighter. The range changes with the character | For each group, so wrong for mixed groups |
| Destination | "Set destination for Ada" | The same, plus "for…" with a checkbox for each character, showing for whom it cannot be set in the game | Also "For North" |
| Bridges | Right for the active one. Other characters' routes have to be right too, because they are set in the game | North's bridges for Ada, South's for Bo, none for Cy. The map marks the bridges that the active character cannot use | A list for each group. Wrong as soon as a new member from another alliance joins the group |
| Route options | Shared | Shared, unless a character differs | For each group |
| Map standings | Ada's. They stay while Ada is pinned | Ada's, by name, and "Bo: bad" in the details where they disagree | The group's, which has to choose when its members disagree |
| Local list | Judged by the active character | Judged by the player's own character who is in the list, because a local list includes them | Judged by the group |
| Intel | Shared | Shared, and later "heard by Bo" | Channels for each group |
| Overlay | As today | Each with its own bridges and range | As today |
| Fleet, signatures, bookmarks | As today | As today, but saying whose fleet it is | Bookmarks could belong to a group |
| Characters known only from logs | No standings. Bridges work | The same | The same |
| **Ada, Bo and Cy open at once** | Fine for one at a time. What matters to Bo is only visible after switching | Works without any setup, apart from Cy's ship and alerts | Works after setting up three groups, which here hold one character each |
| Drawbacks | Does not solve ranges and choices | Every place that shows a value must say whose it is | A new concept to explain, and the most to set up. Alliances change, and groups go out of date |
| Existing settings | Nothing changes. One new setting for the pin | Only optional additions to `Characters`. Existing settings files work as they are, and nobody has to sign in again | Channels, rules, travel and bridges move into a first group. Existing settings must be converted |
| Size | Small: 2 slices | Medium: 6 slices, each useful alone | Large: touches almost every setting and panel |

## Recommendation

**Option 2.** Most differences between characters are not preferences but facts that EVE publishes, so the player should not have to enter them. This option keeps what works today, includes option 1, and does not rule out groups later.

What it would settle:

- Bridge access is worked out for each direction and each character, and is not saved, because it changes with sovereignty. The list itself stays shared. "Off" remains the player's own switch, which applies to all characters.
- If a character's alliance or a system's owner is not known, the route uses the bridge as today, and says that this is uncertain.
- Differing standings are never averaged. A merged map would hide exactly the case that matters: somebody who is a friend to Ada and an enemy to Bo.
- Shared route options in [decision 0012](decisions/0012-routes-and-the-game.md) would need a new decision, because its reason, "left out until players miss it", would no longer hold.

### Order of slices

Each one works end to end and has tests.

1. **Bridges by alliance** (medium). The alliances of the player's characters come from ESI, including for characters known only from logs. Routes, waypoints, map, overlay and details follow the rule and say why a bridge is not used. This comes first because routes are wrong today.
2. **The switch** (small). Active character and pin in the main window, remembered after a restart, and the name in "Set destination for Ada". This also gives macOS and Linux an easy way to switch.
3. **Whose standings** (medium). Contacts for every signed-in character, a note on every panel of whose standings it shows, disagreements in the details, and a local list judged by the character who is in it.
4. **Send to some** (small). Choose which characters get a destination, with the result shown for each one.
5. **Own ship and alerts** (medium). Ship and skill for jumps, and "no alerts for this one".
6. **Own route options** (medium). Mode, bridges and wormholes for one character. Last, because slice 1 may take away most of the need.

## Questions for the maintainer

1. **Which model: 1, 2 or 3?** This has to be decided first. The other questions only matter afterwards.
2. Should the active character keep changing with the EVE window, with a pin to stop it (proposed), or stay until the player switches it?
3. Should "for all characters" stay as one click next to choosing some? It can send a hauler into danger.
4. What else should be able to differ for each character? The proposal includes danger zone, alerts, jump ship and skill, and route options. Avoided systems stay shared.
5. Are intel channels of different alliances a problem in practice? If so, "heard by" should be done sooner.
6. Would filling in ship, skills and fatigue automatically be worth another sign-in for every character? Proposed: not now.

## Found along the way, not part of this

- **Danger zone alerts can name the wrong character.** The alert fires because of Bo's zone, but names whoever is nearest, even with their zone off (`AlertEngine.cs:101`, `:111`). Fixed: it names the nearest character whose zone the event is in.
- **"For all" includes the active character even when they are offline** (`RouteService.cs:211`).
- **After "for all", only the last character's result is visible** (`GameRoutes.cs:200`). Solved by slice 4.
- **Routes do not know that most capital ships may no longer use jump bridges**, also since September 2026. There is no setting for the ship the player flies through gates.
