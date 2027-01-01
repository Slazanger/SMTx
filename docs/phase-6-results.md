# Phase 6 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, a screen of 3840 x 2160 at 150%.

Pasting local lists and d-scans, and looking up their pilots on zKillboard, was removed on 30 December 2026. The parts about them below are kept as history.

## What there is now

- **Paste from the game**: one button (panels "Signatures" and "Local and d-scan", or by searching) detects whether a list of signatures, a local list, a directional scan or a list of hub upgrades was copied.
- **Pilots of a pasted local list**: grouped by corporation and alliance. Threat, style, usual ships, active hours, likely cyno and likely fleet commander come from zKillboard, only after a click.
- **Fleet**: members on the map and in a list, for the fleet boss.
- **Storms and hub upgrades**: as the background and the value of a map, in panels, and in the details of a system.
- **Window**: always on top, minimise and close to the tray.
- **Share and import**: a file with saved views, alert rules, intel channels and bookmarks, and moving over from SMT.
- **Left over from earlier phases**: saved views of the map, a legend, the approximate number of command nodes still needed in a sov campaign, showing a single owner on the map, a region's average standing in the overview, and more commands
  in the search box.

## For characters who are signed in already

The fleet needs the permission `esi-fleets.read_fleet.v1`. The EVE application must include it, and characters have to sign in again. Until then everything else works as before, and the fleet panel says what is missing.

## Local lists: what comes from SLH

[SLH](https://github.com/Slazanger/SLH) is the maintainer's own app for this. Its rules were adopted: how threat is calculated and its two limits, the styles of fighting, the rule for a likely cyno, guessing the commander from
the Monitor, active hours, notes and tags, sorting, hiding friends, the links to zKillboard, EVE Who and Dotlan, 1.5 seconds between requests, and keeping answers for a week.

| | SLH | Here | Why |
|---|---|---|---|
| zKillboard | Queried automatically for the whole list | Only after a click, 50 pilots at most | The plan promises it, and zKillboard asks clients to limit requests |
| Pasting again | Adds to the list | Replaces it | The list always matches the current system |
| Pilots joining and leaving | Read from the chat log | Not read | Left out so far: pasting again gives the whole list |
| Pilots in your own militia | Hidden with friends | Shown | Open: say if you miss it |
| ISK destroyed | Read as a whole number, so large sums became 0 | Read as sent | Bug |
| Directional scan | Mistook the type's ID for its name | Reads the right columns | Bug |

## Moving over from SMT

The app reads SMT's files only when the player asks, shows what it found, and adds whatever the player leaves ticked. The file with the characters is never opened, because it contains the sign-ins. As a result, danger zones and decloak
alerts for individual characters, which are in the same file, are lost. Custom layouts and drawings (`InfoObjects.txt`) are left out too: layouts come from CCP here, and there is nothing to draw with.

It was tested with made-up files in SMT 1.50's format, and tried once with the maintainer's real folder, without opening the characters file. Preferences, alerts, overlay, colours and intel words came over without a problem, and
SMT's files stayed as they were. That folder had no jump bridges, beacons, hub upgrades or signatures, so those were only tried with made-up files.

The overlay takes SMT's opacities even if the player never changed them there (0.2 and 0.5), which makes it fainter than the default here.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL, one run each with nothing else running: no slower, allowing for the usual variation between runs.

| | Before: frames/s, slowest 5% | After |
|---|---|---|
| Pan, whole map | 59, 17.2 ms | 59, 17.8 ms |
| Pan, region | 59, 17.0 ms | 59, 17.9 ms |
| Pan, close | 59, 17.0 ms | 59, 17.5 ms |
| Zoom from the whole map to close and back | 54, 33.0 ms | 59, 18.5 ms |
| The same, geographic | 59, 17.4 ms | 59, 17.4 ms |
| Switching layout four times a second | 56, 31.2 ms | 56, 30.9 ms |

The longest single rebuild was 53 ms, compared with 40 in phase 5. It happens once, at the start of the first case.

## Seen in the real app

The Release app on Windows, with live data: the panels for hubs, fleet, sharing, signatures, conflicts and sovereignty side by side, real storms on the map and in the list, the made-up session of `fake-session`
on the map, and minimising and closing to the tray. Tests drew the panels, filled with made-up data, at the width of a phone, along with the legend and the overview of regions with standings. Opening the legend and the saved
views with a click was tested, but not seen.

## Found by comparing it with SMT

Fixed, each with a test unless noted: a file with pasted signatures, hub upgrades or notes on pilots that was locked by another program at startup was overwritten by the next change; importing set the jump ship to a dreadnought, because SMT never
changes that setting, brought back "Status" as an ignored word, and kept alert rules from an earlier import; the default channel "Int" stayed alongside SMT's channels; a list of signatures from SMT removed types that were already known;
hub lists without states were not recognised on the clipboard; one odd entry in EVE-Scout's list hid all storms; empty values in a saved file stopped the app from starting; and stopping a search at the moment it ended could fail
(no test for this one). The import now says that alerts for the danger zone need a zone.

Left as it is: SMT can alert for only those reports that name no system. Here a rule for reports is on or off, so that setting is lost in the import. The fleet of a character who is the fleet boss takes priority over the active character's fleet.

## Not checked

- A real sign-in and a real fleet. Both were tested with made-up servers.
- Lists copied from a running EVE client. The formats are those that SMT and SLH read, with CCP's names for the types in every language.
- Jump bridges, beacons, hub upgrades and signatures from a real SMT folder, and a setup file that somebody else sent.
- By hand: "Quit" in the tray menu, always on top in a real window, and the file dialogs for saving and opening.
- macOS and a Linux desktop. The tests also ran on Linux.

## Open

- Starting the app again while it is hidden in the tray opens a second copy with the same settings, and the last one to close wins. SMT does the same. To be solved with the installer in phase 7.
- ESI provides the upgrades of Sovereignty Hubs, but only to station managers of the corporation that owns them.
