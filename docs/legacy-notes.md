# Notes on SMT's behaviour

Based on SMT at commit `8eebc98` (version 1.50), which the line numbers refer to. All of this comes from reading the code, not from running it.

## Bugs not to copy

| Where | What happens |
|---|---|
| `EveManager.cs:827` | Pochven has region ID 10000008, which is Scalding Pass. It should be 10000070 (the data import at `:960` uses that). zKillboard region links from the Pochven map open Scalding Pass. |
| `EveManager.cs:2624` | The default alert filter is an empty string, commented "alert on nothing". Every line contains an empty string, so on a first run with "Warning Sound on Alert" on, every intel line alerts. |
| `EveManager.cs:3349` | When an Ansiblex is moved to a new destination, importing it again updates its structure ID but keeps the old destination. |
| `EveManager.cs:3646` | A word matches a system if either is a prefix of the other, from three characters up. "the" matches Thera. |
| `MainWindow.Debug.cs:47`, `:67` | Deletes every text file over a day old from the default folder, without asking and even if another folder was chosen. |
| `MainWindow.Characters.cs:149` | The active character is read from the window title. SMT cuts off six characters and compares the rest with the names exactly, so any other title format fails silently. |
| `EveManager.cs:4072`, `:4098` | Systems that are missing from a new response keep their old kills and jumps. Quiet systems are left out of the response, so they never go quiet in SMT. |
| `EveManager.cs:4050`, `:4251`, `:4299` | Incursions that have ended, and owners, ADM and timers that no longer exist, are never cleared. |
| `RegionControl.xaml.cs:1614` | "Vulnerable soon" is also shown after the window has ended. The setting for the number of minutes is not used. |
| `EveManager.cs:2209` | A new sign-in has no standings or portrait until its token expires. Standings are loaded once and never again. A denied sign-in says "Character Added". |
| `LocalCharacter.cs:759` | One failed token refresh holds everything up for 20 seconds. |
| `ZKillRedisQ.cs:211`, `:230` | A kill that cannot be read is requested again and again. If the feed is turned off, it is on again after a restart. While it is paused, old kills are never removed. |
| `LocalCharacter.cs:883` | The number of jumps is one too high, because the starting system is counted. |
| `JumpBridge.cs:37` | Bridges that were turned off are back on after a restart. |
| Sovereignty windows | Start and end times are compared with local time, although ESI gives them in UTC. |

## Log files

- EVE keeps its logs open, and Windows does not refresh the directory entry in the meantime, so `FileSystemWatcher` and directory listings
  miss lines. SMT asks each file for its length every 250 ms (`EveManager.cs:2686`). `LogTail.cs` and its tests are worth porting closely.
- Chat logs are UTF-16, game logs UTF-8. The header names the listening character. A game log that starts before a character is chosen has no character name in it and no ID in its file name.
- Location comes from "Channel changed to Local" lines in the Local log. This was chosen over ESI because ESI's location endpoint had
  long outages. On start, SMT searches back through the log for the newest such line.
- That text is in English. Other client languages need checking.
- Folder: `Documents/EVE/logs` on Windows. Linux players run EVE under Wine or Proton, so the folder is inside that prefix and its location varies.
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

- Costs: "shortest" charges 1 per system. "Prefer low" charges 1000 to enter high security; "safest" charges 1000 to enter anything else.
- High security means true security above 0.45, not 0.5.
- Thera exits all link to each other as a single jump. So do Zarzakh gates. Turnur links only to and from Turnur.
- SMT ignores the size of wormholes, and keeps closed ones until the next response.
- ESI cannot clear a route in the game. SMT sets a route to the character's current location instead, which has the same effect.
- Capital jumps cannot land in high security, Pochven or Zarzakh. The avoid list applies to intermediate systems.
- A light year is 9,460,000,000,000,000 metres in the game, not 9,460,730,472,580,800. An astronomical unit has its real length, 149,597,870,700 metres. SMTx uses the same.
- Alternative midpoints are the systems within range of both the previous stop and the next one, so a stop between two long jumps may have none.
- Jump ranges in light years with Jump Drive Calibration 5: supers and titans 6, dreads, carriers and FAX 7, command carriers 7.5,
  black ops 8, jump freighters and Rorquals 10. SMT uses 90% of that for calibration 4. Check these against current game data.
- `decimal` was used for coordinates because metres lose precision in `double`. `Navigation.cs` already uses `double` in light years for
  the range table.

## Data and services

- Region layouts are SMT's own SVG files (`EVEData/data/SourceMaps/raw`). They started from Dotlan's maps in October 2022 and have
  been edited by hand since. The universe view is different:
  it shows the real 3D positions from above. SMTx uses CCP's data for both ([decision 0002](decisions/0002-data-sources.md)).
- The systems from other regions on SMT's region maps were chosen by hand: 699 are one gate away and 158 are further out. Another 7 that are one gate away are missing.
- The NPC kill change figure comes from an undocumented Dotlan endpoint, called with a fake browser User-Agent (`EveManager.cs:3964`).
  ESI publishes hourly kill totals, so keeping the previous sample gives the same kind of figure without Dotlan.
- Storm locations are scraped from a web page by element position (`Storm.cs:20`). Any redesign of that page breaks it.
  EVE-Scout's API publishes the same kind of data.
- Hand-kept files list systems by name. Arzad (30002960) is now Starkman in CCP's data, so SMT's entry no longer matches.
- Refresh tokens are saved in plain XML (`Characters_NN.dat`).
- Settings live in `%APPDATA%\SMT`: jump bridges, cyno beacons, intel channels and the filter lists are worth importing. Refresh
  tokens belong to SMT's client ID, so players must sign in again if SMTx has its own client ID.

## Live data

- SMT queries ESI every 20 minutes and keeps kills from zKillboard for 30 minutes (can be set from 5 to 120).
- Standings are those of the active character's corporation and alliance. The character's own alliance counts as +10. SMTx also shows where the standings of other signed-in characters differ.
- ADM goes from green at 1 through yellow at 3.5 to red at 6. "Soon" means that a system becomes vulnerable within 30 minutes.
- ESI's `/sovereignty/map` and `/sovereignty/structures`, which SMT uses, no longer exist. `/sovereignty/systems` provides the data of both.

## Overlay

- By default, hunter shows the whole region with its neighbours, and gatherer shows the systems within 5 jumps (can be set from 1 to 10), with one row for each jump. Only gates count as jumps.
- Click-through applies to every overlay and is always off when SMT starts. The shortcut is registered when the first overlay opens and released when the last one closes.
- Bugs not to copy:
  - After a wormhole or another unknown location, an overlay stays empty until the character reaches a different region or system.
  - An overlay opened while click-through is on hides its buttons but still receives the clicks.
  - If another program is already using the shortcut, the player is not told.
  - Clearing intel does not clear its rings, and old intel stays in the hints. "A" reported after "A B" removes the ring of B.
  - Shapes are reused for other systems but keep the menu of the old one, so "set destination" can pick the wrong system.
  - The shared window loads its position for one character and saves it for another. The position is only saved when the window closes.
  - The position is not checked against the available screens.

## Signatures

- SMT marks every known signature for deletion when something else was pasted, or only anomalies. A type can only be filled in, never corrected.
- SMT recognises cosmic signatures by name in three languages. SMTx filters out anomalies by name in all eight languages, and accepts everything else that has a signature ID.

## Settings files of SMT

- `Characters_03.dat` holds refresh tokens as well as the danger zones and decloak alerts, so SMTx never opens it. Players have to set up those zones and alerts again.
- `MapConfig_05.dat` can contain a nonsensical `ZkillExpireTimeMinutes`, because its setter checks a different field. An opacity of 0 means 1.
- `FlashWindow` and the sound for reports each have their own area. With both off, `PlayIntelSoundOnUnknown` still alerts for reports without a system. SMTx does not carry this over, because a rule is either on or off.
- `JumpShipType` is never used, so it always says `Dread`. SMTx does not import it. "Status" is always one of the ignored words, unless the player removes it.
- Jump bridges that are turned off are saved as if they were on. Every file has a `.bak` with its previous version.

## Fleet

- SMT requests the members if the character is the fleet commander. ESI requires the fleet boss, who can be anybody in the fleet. A boss who is not the commander therefore sees nothing, and a commander who is not the boss gets errors.
- SMT shows the fleet of the active character. SMTx prefers a fleet in which one of the player's characters is the boss, because only the boss can see the members.
- If the character stops being the commander, SMT leaves the last list on the map permanently.

## Storms and hub upgrades

- SMT's storms stop at the region's border, and are read from a web page only once, when the app starts.
- SMT treats every line that begins with a digit as an upgrade, so systems whose names begin with one (1DH-SX) lose their upgrades. SMTx looks for system names first.
- If SMT does not recognise a system name, the upgrades below it are silently dropped. An upgrade without a state counts as offline.

## Clipboard formats

- Signatures: six tab-separated columns from the probe scanner. Only cosmic signatures are kept. Signatures missing from a new paste are
  selected for deletion, not deleted.
- Jump bridges: in-game links `<url=showinfo:35841//ID>From » To - ...</url>`, or SMT's export `ID From --> To`.
- System link for in-game chat: `<url=showinfo:5//ID>Name</url>`.
