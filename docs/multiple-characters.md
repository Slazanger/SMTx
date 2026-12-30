# Several characters at once: how it works today, and options

Status: option 2 is chosen, see [decision 0014](decisions/0014-characters-by-their-own-facts.md). Slices 1, bridges by alliance, 2, the switch, 3, whose standings, 4, send to some, 5, own ship and alerts, and 6, own route options, are built. "For all characters" stays as one click. The active character changes with the EVE window until the player pins one. Avoided systems, and whether routes go into the game, stay shared. The plan for capital jumps is still one for all, with one fatigue; it uses the ship of the active character. Local lists were removed on 30 December 2026. The rest is as written on 26 December 2026 from the code at commit d7c73dd, before slice 1, and says what was missing then.

Examples use invented characters: **Ada**, a main in alliance North; **Bo**, a scout in alliance South; **Cy**, a hauler in a corporation without an alliance.

## The short version

- Positions, danger zones and routes are already kept for each character. Standings and the jump range follow the *active* character. Jump bridges and all route options are shared by everybody.
- **The jump bridges are wrong today for mixed alliances.** Since 22 September 2026 only the alliance that holds the system may use its bridge. SMTx plans every bridge for every character.
- SMTx can work out who may use which bridge by itself, from public data and without a sign-in.
- Recommended: [option 2](#option-2-each-character-by-its-own-facts-recommended). What is a fact about a character is found out for each. What is a choice stays shared, with a few exceptions for each character.

## Today

"Active" is the one character that `LiveData.Active` names (`LiveData.cs:90`).

| Area | Works for | How the player can tell | Goes wrong when | Where |
|---|---|---|---|---|
| **Which character is active** | One. On Windows, whoever's EVE window was used last. Otherwise "Follow on the map" in the Characters panel, or a click on a decloak or attack notification. Without either, the online one seen last | The word "Active" in the Characters panel, and a filled mark on the map. Nothing in the main window's bar | The panel is closed. It cannot be fixed to one character without turning off "Make the character active whose EVE window I use" for good. Not remembered over a restart | `LiveData.cs:368-382`, `CharactersViewModel.cs:71`, `AlertService.cs:122` |
| **Map follows** | Active | "Follow character" on the map | Two maps cannot follow two characters. Overlays can | `MainWindowViewModel.cs:88` |
| **Positions** | Each | Names on the map | – | `LiveData.cs:456` |
| **Danger zone** | Each: on or off, 0 to 10 jumps. Off at first | Characters panel | The map draws all zones as one area, and does not say whose | `LiveSettings.cs:51`, `LiveData.cs:462` |
| **Alert range** | Each rule has one range, for all online characters or for those whose names the player types in | The alert names the nearest character | A docked Cy raises alerts like Ada does. Different ranges need a copy of the rule for each | `AlertRule.cs:52`, `AlertEngine.cs:95` |
| **Distances of intel and kills** | The nearest online character | "Jumps: 3 (Ada)" | The list cannot be limited to one character. By gates only | `LiveData.cs:117` |
| **Jump range** | One ship and one skill level for all. Starts at the active character if the player wants | "Show it from where my character is", without a name | Ada flies a dreadnought and Cy a jump freighter: the range is wrong for one of them after each switch | `TravelSettings.cs:32`, `JumpService.cs:148` |
| **Capital jump plan** | One for all, with one fatigue | It does not say whose | Planning for two pilots | `JumpService.cs:17` |
| **Destination, stops** | Each has their own. "Set destination" is for the active one, "for all characters" for everybody online, an overlay for its character. Forgotten when the app closes | The Route panel says "Start: … (Ada)". The menu item says no name | The player does not know who is active, and sends the wrong one. "All" sends Cy into a war zone too: there is no "these two" | `RouteService.cs:92-101`, `SystemActions.cs:87-96` |
| **Waypoints in the game** | Each changed character who is signed in and allowed it, 0.7 seconds after a change | "Set in the game for Ada". With "all", only the last answer stays | See above. Who is not signed in is left out without a word | `GameRoutes.cs:113-199` |
| **Route options**: mode, bridges, wormholes, ship size, Zarzakh, around danger, avoided | Shared | – | Cy wants high security only, Bo the shortest way. SMT keeps the first ones for each | `TravelSettings.cs:21`, [decision 0012](decisions/0012-routes-and-the-game.md) |
| **Jump bridges** | One shared list. From a pasted list, SMT, or a search that puts together what every signed-in character can *see* | Nothing says who found one or who may use one | Bo and Cy get routes over North's bridges, and those go into the game. The only way out is to turn bridges off for everybody | `RouteService.cs:64,357`, `GameRoutes.cs:66-104`, `BridgeSearch.cs:19` |
| **Standings**: map, details, regions, kills, sovereignty, local list | Active, if signed in | A hint at the lens: "What your active character thinks". Panels do not say whose | The colours of the whole map turn over when the player clicks into Bo's window. A log-only active character has none, even if others are signed in. Nothing shows that characters disagree | `SignInService.cs:351-373`, `Situation.cs:66` |
| **Friends in a local list** | Active, and all own characters by name | "12 friends are not listed", without saying whose | Ada's list, looked at while Bo is active, is judged by South | `ScanService.cs:96-99` |
| **Intel** | Shared. A report does not keep whose client heard it. Standings do not change it | The channel's name | Channels of two alliances are one stream | `IntelReport.cs:10`, `LogEntries.cs:18` |
| **Overlay** | One that follows the active character, and one for each character. The look is shared | Name in its title | It draws every bridge as well. No standings on it | `OverlayViewModel.cs:129`, `OverlaySettings.cs:30` |
| **Fleet** | One: of a character who is boss, before the active one | Not whose it is | Two characters in two fleets | `SignInService.cs:367-370` |
| **Signatures** | Shared, by system. A pasted list goes to the selected system, or else to where the active character is | "Ada is in …" if that is elsewhere | Nothing serious | `ScanService.cs:78`, `SignaturesViewModel.cs:127` |
| **Bookmarks, hub upgrades, Thera and Turnur, beacons, notes on pilots** | Shared | – | Beacons are usually one alliance's too. The others are right as they are | `Bookmarks.cs`, `HubBook.cs`, `TravelSettings.cs:24` |
| **Permissions at sign-in** | Shared ticks, used at the next sign-in | Not which of them a character gave | "Why does Bo get no waypoints?" has no answer | `SignInService.cs:128` |
| **Settings** | `AppSettings.Characters`, by name: only the danger zone | – | Room for more is there | `AppSettings.cs:53` |

**Log-only characters** have a position, danger zone, alerts, overlay and a planned route. They have no standings, waypoints, bridge search or fleet. Their number is known from the name of the log file (`LogEntries.cs:8`), except in very old logs.

### In old SMT

- Each character keeps their own route mode, use of bridges, Thera, Turnur and Zarzakh, danger zone, and four alert switches (`LocalCharacter.cs:45-65`, `:367-474`).
- The list of bridges is shared, and nobody checks who may use one. But each character can have bridges off (`LocalCharacter.cs:394`, `:860`). **SMTx lost this.**
- Standings, fleet and route shown are those of the active character. It is picked in a list that is always in view (`MainWindow.Characters.cs:113`).
- "For all" goes to everybody who is online and signed in (`RegionControl.xaml.cs:4153`).

## What EVE allows

Checked on 26 December 2026 against [CCP's specification of ESI](https://esi.evetech.net/meta/openapi.json?compatibility_date=2026-12-01) and CCP's patch notes.

| Question | Answer |
|---|---|
| Who may use a jump bridge? | Only pilots of the alliance that holds sovereignty in the system where the **jump starts**. An access list can shut out some of them, but no longer let others in. [Patch notes 24.01](https://www.eveonline.com/news/view/patch-notes-version-24-01), entry 2026-09-22.1. The same entry shuts out capital ships, except Rorquals and freighters of both kinds |
| Is there a list of an alliance's bridges in ESI? | No. The search for structures finds those a character can see (`esi-search.search_structures.v1`, `esi-universe.read_structures.v1`). Whoever is on the access list can look one up, which since September is not the same as being allowed to jump |
| Who holds a system? | `/sovereignty/systems`, public, every 5 minutes. **SMTx reads it already** |
| Which alliance is a character in? | `POST /characters/affiliation`, public, up to 1000 at once, cached for an hour. **No sign-in needed**, so log-only characters work too |
| Can the access lists be read? | Only by a manager or administrator of the list (`esi-access.read_lists.v1`), so not by ordinary pilots |
| Standings of others | Contacts of the character, corporation and alliance, one permission each, all asked for today. The specification names no role in the corporation for them |
| Does asking for every character cost too much? | No. Limits count [for each application and character](https://developers.eveonline.com/docs/services/esi/rate-limiting/), and contacts are cached for 5 minutes |
| Waypoints | One request for each character and waypoint (`esi-ui.write_waypoint.v1`). No request for several characters |
| Ship, skills, fatigue | `/ship`, `/skills` and `/fatigue`, one new permission each. Jump ranges could fill themselves in, but everybody would have to sign in again |

**Not verified:** any of this with a real character; whether the search still finds bridges that a character sees but may not use; what ESI answers to a waypoint at a structure the character may not see; whether a
bridge pair can belong to two alliances (each direction is judged by itself below, so it would not matter); the cost in capacitor of a jump, which routes do not count.

## Options

All three need the same rule for bridges: **a bridge may be used from a system if the character's alliance holds that system.** They differ in who the rest of the app works for.

### Option 1: Everything follows one active character

A switch in the main window's bar shows who is active, by portrait and name. It can be pinned, so that clicking into another EVE window does not change it. Every panel, range, colour and route belongs to that character. Settings stay shared.

### Option 2: Each character by its own facts (recommended)

The switch of option 1, and two rules:

- **Facts** are found out for each character, all the time: place, alliance, bridges they may use, standings.
- **Choices** are shared, and a character can differ in a few: danger zone (as today), alerts on or off, ship and skill for jumps, route mode, bridges and wormholes. A setting that differs says so, with "same as everybody" to go back.

Lists and alerts work for all characters and name the one they speak of. The map's ground shows one view at a time: that of the active character, by name.

### Option 3: Groups

The player puts characters into groups such as "North", "South" and "Haulers". Settings, bridge lists, standings, intel channels and alert rules belong to a group. The app shows one group, or all.

### Compared

| | 1: Active only | 2: Own facts | 3: Groups |
|---|---|---|---|
| Switching | Switch and pin | The same | Switch of group, then of character in it |
| Alert range | One for all, as today | Shared rules. Cy can be left out with one tick | For each group |
| Jump range | Shared ship and skill | Ada: dreadnought. Cy: jump freighter. The range changes with them | For each group, so wrong for mixed ones |
| Destination | "Set destination for Ada" | The same, and "for…" with a tick for each character, showing who cannot get it in the game | "For North" as well |
| Bridges | Right for the active one. Other routes have to be right too, because they go into the game | North's bridges for Ada, South's for Bo, none for Cy. The map marks those the active one cannot use | A list for each group. A new member of a group brings the wrong ones |
| Route options | Shared | Shared, unless a character differs | For each group |
| Map standings | Ada's. With the pin they stay | Ada's, by name, and "Bo: bad" in the details where they disagree | Of the group, which has to choose when its members disagree |
| Local list | Judged by the active one | Judged by the own character who is in the list, because a local list includes them | By the group |
| Intel | Shared | Shared, and later "heard by Bo" | Channels for each group |
| Overlay | As today | Each one with its own bridges and range | As today |
| Fleet, signatures, bookmarks | As today | As today, saying whose fleet it is | Bookmarks could belong to a group |
| Log-only characters | No standings. Bridges work | The same | The same |
| **Ada, Bo and Cy open at once** | Fine for one at a time. Bo's own needs show only after a switch | Works without setting anything up, apart from Cy's ship and alerts | Works after setting up three groups, which here hold one character each |
| Costs | Leaves ranges and choices unsolved | Every place that shows a value must say whose it is | A new idea to explain, and the most to set up. Alliances change, and groups go stale |
| Existing settings | Nothing changes. One new setting for the pin | Only optional additions to `Characters`. A settings file of today works as it is, and nobody has to sign in again | Channels, rules, travel and bridges move into a first group. Needs a conversion |
| Size | Small: 2 slices | Medium: 6 slices, each useful alone | Large: touches almost every setting and panel |

## Recommendation

**Option 2.** Most of what differs between characters is not a preference but a fact that EVE publishes, so the player should not have to enter it. It keeps what works today, contains option 1, and does not rule out groups later.

What it would settle:

- Bridge access is worked out for each direction and each character, and not saved: it changes with sovereignty. The list itself stays shared. "Off" stays as the player's own switch for everybody.
- If the alliance or the holder of a system is not known, the route uses the bridge as today, and says that it is not sure.
- Different standings are never averaged. A merged map would hide just the case that matters: somebody who is a friend to Ada and an enemy to Bo.
- Shared route options in [decision 0012](decisions/0012-routes-and-the-game.md) would need a new decision, because its reason, "left out until players miss it", would no longer hold.

### Order of slices

Each one works end to end and has tests.

1. **Bridges by alliance** (medium). Own alliances from ESI, also for log-only characters. Routes, waypoints, map, overlay and details follow the rule and say why a bridge is not used. First because routes are wrong today.
2. **The switch** (small). Active character and pin in the main window, remembered over a restart, and the name in "Set destination for Ada". Also gives macOS and Linux an easy way to switch.
3. **Whose standings** (medium). Contacts for every signed-in character, whose view it is on every panel, disagreements in the details, and a local list judged by who is in it.
4. **Send to some** (small). Choose who gets a destination, with the result for each one.
5. **Own ship and alerts** (medium). Ship and skill for jumps, and "no alerts for this one".
6. **Own route options** (medium). Mode, bridges and wormholes for one character. Last, because slice 1 may take away most of the need.

## Questions for the maintainer

1. **Which model: 1, 2 or 3?** The first decision. The others only matter after it.
2. Should the active character keep changing with the EVE window, with a pin to stop it (proposed), or stay until the player switches it?
3. Should "for all characters" stay as one click next to choosing some? It can send a hauler into danger.
4. What else should differ for a character? The proposal has danger zone, alerts, jump ship and skill, and route options. Avoided systems stay shared.
5. Are intel channels of different alliances a problem in practice? If so, "heard by" moves up from later.
6. Would it be worth another sign-in for every character to fill in ship, skills and fatigue by themselves? Proposed: not now.

## Found on the way, not part of this

- **Danger zone alerts can name the wrong character.** The alert fires because of Bo's zone, but names whoever is nearest, even with their zone off (`AlertEngine.cs:101`, `:111`). Fixed: it names the nearest one whose zone it is in.
- **"For all" includes the active character even when they are offline** (`RouteService.cs:211`).
- **After "for all", only the last character's result can be read** (`GameRoutes.cs:200`). Solved by slice 4.
- **Routes do not know that most capital ships may no longer use jump bridges**, also since September 2026. No setting says what the player flies through gates.
