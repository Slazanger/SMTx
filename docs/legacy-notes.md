# Notes on SMT's behaviour

Read from SMT at commit `8eebc98` (version 1.50). Line numbers refer to that commit. Traced by reading, not by running it.

## Bugs not to copy

| Where | What happens |
|---|---|
| `EveManager.cs:827` | Pochven has region ID 10000008, which is Scalding Pass. It should be 10000070 (the data import at `:960` uses that). zKillboard region links from the Pochven map open Scalding Pass. |
| `EveManager.cs:2624` | The default alert filter is an empty string, commented "alert on nothing". Every line contains an empty string, so on a first run with "Warning Sound on Alert" on, every intel line alerts. |
| `EveManager.cs:3349` | When an Ansiblex is moved to a new destination, importing it again updates its structure ID but keeps the old destination. |
| `EveManager.cs:3646` | A word matches a system if either is a prefix of the other, from three characters up. "the" matches Thera. |
| `MainWindow.Debug.cs:47`, `:67` | Deletes every text file over a day old from the default folder, without asking and even if another folder was chosen. |
| `MainWindow.Characters.cs:149` | The active character is read from the window title. It compares names exactly after cutting six characters, so any other title format fails silently. |
| `EveManager.cs:4072`, `:4098` | Systems that are missing from a new answer keep their old kills and jumps. Quiet systems are missing, so they never get quiet. |
| `EveManager.cs:4050`, `:4251`, `:4299` | Incursions that ended, and owners, ADM and timers that were lost, are never cleared. |
| `RegionControl.xaml.cs:1614` | "Vulnerable soon" also shows after the window has ended. The setting for the minutes is not used. |
| `EveManager.cs:2209` | A new sign-in has no standings or portrait until its token expires. Standings are loaded once and never again. A denied sign-in says "Character Added". |
| `LocalCharacter.cs:759` | One failed refresh of a token holds up everything for 20 seconds. |
| `ZKillRedisQ.cs:211`, `:230` | A kill that cannot be read is asked for again and again. Turned off, the feed runs again after a restart. Paused, old kills never leave. |
| `LocalCharacter.cs:883` | The number of jumps is one too high, because the start is counted. |
| `JumpBridge.cs:37` | Bridges that were turned off are on again after a restart. |
| Sovereignty windows | Start and end are compared in local time, though ESI gives UTC. |

## Log files

- EVE holds its logs open, and Windows does not refresh the directory entry while it does. `FileSystemWatcher` and directory listings
  miss lines. SMT asks each file for its length every 250 ms (`EveManager.cs:2686`). `LogTail.cs` and its tests are worth porting closely.
- Chat logs are UTF-16, game logs UTF-8. The header names the listening character. A game log from before a character is chosen has no name in it and no ID in its file name.
- Location comes from "Channel changed to Local" lines in the Local log. This was chosen over ESI because ESI's location endpoint had
  long outages. On start, SMT searches back through the log for the newest such line.
- That text is English. Other client languages need checking.
- Folder: `Documents/EVE/logs` on Windows. Linux players run EVE under Wine or Proton, so the folder sits inside that prefix and varies.
  Always let the user choose it.

## Intel

- Channels are matched by part of the log file name. Default: `Int`.
- The same text within 5 seconds is one report, because several clients log the same channel.
- "Channel MOTD:" lines and lines matching an ignore filter (default `Status`) are dropped.
- Clear words (default `Clr`, `Clear`) mark a report as clear. Clear reports never alert.
- Names dragged into chat on localised clients end in `*`. Strip it before matching.
- Ages: fresh for 30 s, then stale for 120 s, then historic for 600 s. These are consecutive, not totals.
- Danger zone: systems within a number of jumps of a character (default 5), only while that character is online. Online status comes from ESI,
  so a character who is not signed in always counts as online. SMTx uses open EVE windows and recent logs instead.

## Game log alerts

- Decloak alerts match three English phrases (`EveManager.cs:3804`): Mobile Observatory pulse, proximity, Dazh Liminality Locus.
- Lines contain markup, removed with `<.*?>`.

## Routing

- Costs: shortest is 1 per system. "Prefer low" charges 1000 to enter high security; "safest" charges 1000 to enter anything else.
- High security means true security above 0.45, not 0.5.
- Thera exits all link to each other as a single jump. So do Zarzakh gates. Turnur links only to and from Turnur.
- SMT ignores the size of a wormhole, and keeps those that have closed until the next answer.
- ESI cannot clear a route in the game. SMT sets one to where the character is, which comes to the same.
- Capital jumps cannot land in high security, Pochven or Zarzakh. The avoid list applies to intermediate systems.
- A light year is 9,460,000,000,000,000 metres in the game, not 9,460,730,472,580,800. An astronomical unit is the real one, 149,597,870,700 metres. SMTx uses the same.
- Alternate mids are the systems in reach of both the stop before and the one after, so a stop between two long jumps can have none.
- Jump ranges in light years with Jump Drive Calibration 5: supers and titans 6, dreads, carriers and FAX 7, command carriers 7.5,
  black ops 8, jump freighters and Rorquals 10. SMT uses 90% of that for calibration 4. Check these against current game data.
- `decimal` was used for coordinates because metres lose precision in `double`. `Navigation.cs` already uses `double` in light years for
  the range table.

## Data and services

- Region layouts are SMT's own SVG files (`EVEData/data/SourceMaps/raw`). They started from Dotlan's maps in October 2022 and have
  been edited by hand since. The universe view is different:
  it shows the real 3D positions from above. SMTx uses CCP's data for both ([decision 0002](decisions/0002-data-sources.md)).
- The systems from other regions on SMT's region maps are chosen by hand: 699 one gate away, 158 further out, and 7 that are one gate away are missing.
- The NPC kill change figure comes from an undocumented Dotlan endpoint, called with a fake browser User-Agent (`EveManager.cs:3964`).
  ESI publishes hourly kill totals, so storing the previous sample gives the same kind of figure without Dotlan.
- Storm locations are scraped from a web page by element position (`Storm.cs:20`). Any redesign of that page breaks it.
  EVE-Scout's API publishes the same kind of data.
- Hand-kept files list systems by name. Arzad (30002960) is now Starkman in CCP's data, so SMT's entry no longer matches.
- Refresh tokens are saved in plain XML (`Characters_NN.dat`).
- Settings live in `%APPDATA%\SMT`: jump bridges, cyno beacons, intel channels and the filter lists are worth importing. Refresh
  tokens belong to SMT's client ID, so players must sign in again if SMTx has its own.

## Live data

- SMT asks ESI every 20 minutes and keeps zKillboard's kills for 30 minutes (5 to 120).
- Standings are those of the active character's corporation and alliance. Its own alliance counts as +10. SMTx also says where other signed-in characters disagree.
- ADM goes from green at 1 over yellow at 3.5 to red at 6. A system is "soon" vulnerable within 30 minutes.
- ESI's `/sovereignty/map` and `/sovereignty/structures`, which SMT uses, no longer exist. `/sovereignty/systems` has both.

## Overlay

- Hunter shows the whole region with its neighbours by default, gatherer the systems within 5 jumps (1 to 10) in one row for each jump. Jumps count gates only.
- Click-through applies to every overlay and is off at each start. The keys are taken with the first overlay and given back with the last.
- Bugs not to copy:
  - An overlay stays empty after a wormhole or another unknown place, until the character comes to a different region or system.
  - An overlay that is opened while click-through is on hides its buttons but still takes the clicks.
  - If another program has the keys, nobody is told.
  - Clearing intel does not clear its rings, and old intel stays in the hints. "A" reported after "A B" removes the ring of B.
  - Shapes are used again for other systems and keep the menu of the old one, so a destination can be the wrong system.
  - The shared window loads its place for one character and saves it for another. The place is only saved when the window closes.
  - The place is not checked against the screens there are.

## Signatures and pilots

- SMT marks every known signature for deletion when something else was pasted, or only anomalies. A type can only be filled in, never corrected.
- SMT knows cosmic signatures by their name in three languages. SMTx leaves out anomalies by name in all eight, and takes everything else with a signature's ID.
- The rules for pilots (threat score, style, cyno and commander guesses) are from [SLH](https://github.com/Slazanger/SLH), Slazanger's tool for local lists. SLH reads the worth
  of destroyed ships as a whole number; zKillboard sends decimals, so there it always counts as 0. SMTx reads it as it is, which adds two points at most.
- SLH asks zKillboard about everybody by itself, takes over joins and leaves from the chat log, and hides pilots of the same faction's militia. SMTx does none of these.
- A directional scan has four columns: type ID, name, type, distance. SLH reads the ID as the name.

## Settings files of SMT

- `Characters_03.dat` holds refresh tokens beside the danger zones and decloak alerts, so SMTx never opens it. A player sets those up again.
- `MapConfig_05.dat` can have a `ZkillExpireTimeMinutes` that makes no sense, because its setter checks another field. Opacities of 0 mean 1.
- `FlashWindow` and the sound for reports each have an area of their own. With neither, `PlayIntelSoundOnUnknown` still alerts for reports without a system; here that is lost, because a rule is on or off.
- `JumpShipType` is never used, so it always says `Dread`. SMTx does not take it. "Status" is always among the ignored words, unless the player takes it out.
- Jump bridges that are turned off are saved as if they were on. Every file has a `.bak` from the time before.

## Fleet

- SMT asks for the members if the character is the fleet commander. ESI wants the boss, who can be anybody, so a boss without the command sees nothing and a commander who is not boss gets errors.
- SMT shows the fleet of the active character. SMTx prefers one where a character of the player is the boss, because only the boss sees members.
- After losing the command, SMT keeps the last list on the map for good.

## Storms and hub upgrades

- SMT's storms stop at the border of a region, and are only read once, at the start, from a web page.
- A line that begins with a digit is an upgrade to SMT, so the systems whose names do (1DH-SX) lose theirs. SMTx looks for system names first.
- Upgrades below a name that SMT does not know are dropped without a word. An upgrade without a state counts as offline.

## Clipboard formats

- Signatures: six tab-separated columns from the probe scanner. Only cosmic signatures are kept. Signatures missing from a new paste are
  selected for deletion, not deleted.
- Jump bridges: in-game links `<url=showinfo:35841//ID>From » To - ...</url>`, or SMT's export `ID From --> To`.
- System link for in-game chat: `<url=showinfo:5//ID>Name</url>`.
