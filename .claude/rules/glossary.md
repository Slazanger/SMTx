---
paths:
  - "**/*.resx"
  - "**/*.axaml"
  - "**/*.md"
  - "src/SMTx.App/**/*.cs"
  - "src/SMTx.Map/**/*.cs"
---

# Project glossary: one word for each concept

Where two words could be used, this says which, and what it means here. Names for things in EVE itself are in `eve-terms.md`. When a concept is new or unclear, choose its word here first.
The names in code may differ; they are given where that helps.

## People

| Write | Means | Not |
|---|---|---|
| you, player | the person using the app. "players" also for the number online | user |
| character | one of your own | pilot, toon, account |
| pilot | anybody else's character in the game | character, player |
| active character | the character that the map, routes and overlay are for | current, selected, main |
| pinned | stays active, whichever EVE client is in front | locked |
| followed | the map moves with it | tracked |
| member | a pilot in your fleet | |

## Signing in

| Write | Means | Not |
|---|---|---|
| sign in, sign out; sign-in (noun) | giving SMTx access through EVE's page | log in, authenticate, authorise |
| log in | entering the game itself | sign in |
| permission | what a character allows at sign-in; an ESI scope | scope, right |
| EVE client | the running game | EVE window, game client |

## Map

| Write | Means | Not |
|---|---|---|
| system | a solar system | star, node |
| universe | the map of all regions | world, whole map |
| region map | a map of one region | |
| warzone | the systems that two militias fight for | front |
| Frontlines | the maps of the two warzones. A frontline, in lower case, is a system next to the enemy | warzone map |
| schematic, geographic | the two layouts of the map | 2D, real |
| connection | any link between systems: gate, jump bridge or wormhole | edge, line |
| value | the number on each system (`ValueKind`) | lens, subject |
| background | the colour behind the systems (`BackgroundKind`) | ground |
| view | a saved value and background (`SavedView`) | workspace |
| layer | something on the map that can be turned on or off | |
| marker | a sign on a system for a permanent fact, such as an ice belt | icon |
| overlay | the small window above the game. Never something drawn on the map | |

## App

| Write | Means | Not |
|---|---|---|
| options | what the player can change, and the page for it | settings, preferences |
| settings | only the saved file and what is in it | |
| panel | a part of the window that can be moved | tab, tool |
| workspace | panels, values, backgrounds and layers together | layout, arrangement, setup |
| layout | the places of the panels; for a map, schematic or geographic | |
| shared setup | the file that "Share and import" creates | settings, profile |
| theme | the colours of the app | |
| colour scheme | the colours of the map | theme |
| data source | where data comes from: EVE logs, ESI, zKillboard, EVE-Scout | feed, provider |
| up to date, out of date, unavailable | the states of a data source | live, stale, offline |

## Intel and danger

| Write | Means | Not |
|---|---|---|
| intel | everything reported in intel channels | |
| report | one intel message about a system | sighting |
| hostiles | pilots that a report names or counts | enemies, reds |
| clear | a report that a system has no hostiles | safe |
| alert | what SMTx does to get your attention | alarm, notification |
| rule | what decides when you get an alert | filter |
| danger zone | the jumps around a character in which reports count | alert range |
| gang | pilots who get kills together while moving around; an estimate based on kills | fleet |
| gatecamp | pilots who get kills at one gate; an estimate based on kills | gang |
| fleet | the fleet in the game | gang |
| kill | a ship or pod destroyed, whoever lost it | |
| loss | the same, from the side of whoever lost it | |

Say "possible" with every gang and gatecamp: kills only suggest them.

## Travel

| Write | Means | Not |
|---|---|---|
| jump | going to another system: by gate, bridge, wormhole or jump drive | hop |
| route | the systems from start to destination | path, way |
| jump route | a route by jump drive | jump plan |
| destination | the end of a route | target |
| waypoint | a system that you add to a route | stop |
| midpoint | a system between two jumps of a jump route | waypoint, stop |
| jump range | how far a jump drive can jump, in ly | reach, radius |
| radius | a distance counted in jumps | range |
| avoid | keep routes from going through a system | exclude, block |
| avoid list | the systems that you avoid, shared by all characters | avoid settings |
| location | where a character is | place, position |

## Sovereignty

| Write | Means | Not |
|---|---|---|
| owner | the alliance or faction that has a system | holder |
| hold | what an owner does: "systems held" | own |
| defender | the owner, in a sov campaign | |
| timer | when something becomes vulnerable or a campaign starts | |

## Actions

| Write | Means | Not |
|---|---|---|
| remove | take one thing out of a list | delete |
| clear | empty a list, a route or a selection | reset |
| delete | destroy a file, or something you made, for good | remove |
| reset | go back to the defaults | restore, clear |
| hide | not show; it is still there | leave out |
| turn on, turn off | an option | enable, disable |
