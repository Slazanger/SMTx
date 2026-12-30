# Phase 6 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, a screen of 3840 x 2160 at 150%.

Pasting local lists and d-scans, and what zKillboard knows about their pilots, was removed on 30 December 2026. What is said about them below is history.

## What there is now

- **Paste from the game**: one button (panels "Signatures" and "Local and d-scan", or by searching) tells by itself whether a list of signatures, a local list, a directional scan or a list of hub upgrades was copied.
- **Pilots of a pasted local list**: grouped by corporation and alliance. Threat, style, usual ships, busy hours, likely cyno and likely fleet commander from zKillboard, only after a click.
- **Fleet**: members on the map and in a list, for the boss of a fleet.
- **Storms and hub upgrades**: as the ground and the subject of a map, in panels, and in the details of a system.
- **Window**: always on top, minimise and close to the tray.
- **Share and import**: a file with saved views, alert rules, intel channels and bookmarks, and moving over from SMT.
- **Left over from earlier phases**: saved views of the map, a legend, about how many nodes a fight over sovereignty still needs, one owner alone on the map, the average standing of a region in the overview, and more commands
  in the search box.

## For characters who are signed in already

The fleet needs the permission `esi-fleets.read_fleet.v1`. The EVE application has to have it, and characters have to sign in again. Until then everything else works as before, and the fleet panel says what is missing.

## Local lists: what comes from SLH

[SLH](https://github.com/Slazanger/SLH) is the maintainer's own app for this. Its rules were taken over: how the threat is counted and its two limits, the styles of fighting, the rule for a likely cyno, a commander guessed from
the Monitor, busy hours, notes and tags, sorting, hiding friends, the links to zKillboard, EVE Who and Dotlan, 1.5 seconds between requests, and keeping answers for a week.

| | SLH | Here | Why |
|---|---|---|---|
| zKillboard | Asked by itself for the whole list | Only after a click, 50 pilots at most | The plan promises it, and zKillboard asks for few requests |
| Pasting again | Added to the list | Replaces it | The list is always the system of now |
| Joining and leaving | Read from the chat log | Not read | Left out so far: pasting again gives the whole list |
| Pilots of the own militia | Hidden with friends | Shown | Open: say if you miss it |
| ISK destroyed | Read as a whole number, so large sums became 0 | Read as it is sent | Bug |
| Directional scan | Took the type's ID for its name | The right columns | Bug |

## Moving over from SMT

The app reads SMT's files only when the player asks, shows what it found, and adds what the player leaves ticked. The file with the characters is never opened, because it has the sign-ins. That costs the danger zones and decloak
alerts of single characters, which are in the same file. Custom layouts and drawings (`InfoObjects.txt`) are left out too: layouts come from CCP here, and there is nothing to draw with.

It was tested with made-up files in the form of SMT 1.50, and tried once with the maintainer's real folder, with the characters file left closed. Preferences, alerts, overlay, colours and intel words came over without a problem, and
SMT's files stayed as they were. That folder had no jump bridges, beacons, hub upgrades or signatures, so those were only tried with made-up files.

The overlay takes SMT's opacities even if the player never changed them there (0.2 and 0.5), which makes it fainter than usual here.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL, one run each with nothing else running: no slower, within what differs from run to run.

| | Before: frames/s, slowest 5% | After |
|---|---|---|
| Pan, whole map | 59, 17.2 ms | 59, 17.8 ms |
| Pan, region | 59, 17.0 ms | 59, 17.9 ms |
| Pan, close | 59, 17.0 ms | 59, 17.5 ms |
| Zoom from the whole map to close and back | 54, 33.0 ms | 59, 18.5 ms |
| The same, geographic | 59, 17.4 ms | 59, 17.4 ms |
| Switching layout four times a second | 56, 31.2 ms | 56, 30.9 ms |

The longest single rebuild was 53 ms, against 40 in phase 5. It happens once, at the start of the first case.

## Seen in the real app

The Release app on Windows, with live data: the panels for hubs, fleet, sharing, signatures, conflicts and sovereignty side by side, real storms on the map and in the list, the made-up session of `fake-session`
on the map, and minimising and closing to the tray. Filled with made-up data, the panels were drawn by tests at the width of a phone, and so were the legend and the overview of regions with standings. That the legend and the saved
views open with a click is tested, not seen.

## Found by comparing it with SMT

Fixed, each with a test unless noted: a file with pasted signatures, hub upgrades or notes on pilots that another program held at the start was written over with the next change; importing set the jump ship to a dreadnought, because SMT never
changes that setting, brought back "Status" as an ignored word, and kept alert rules of an earlier import; the usual channel "Int" stayed beside the channels of SMT; a list of signatures from SMT took back types that were known;
hub lists without states were not recognised on the clipboard; one odd entry in EVE-Scout's list hid all storms; empty places in a saved file stopped the app from starting; and stopping a search in the moment it ended could fail
(without a test). The import now says that alerts for the danger zone need a zone.

Left as it is: SMT can alert only for reports without a system. Here a rule for reports is on or off, so that is lost in the import. The fleet of a character who is the boss is shown before that of the active one.

## Not checked

- A real sign-in and a real fleet. Both were tested with made-up servers.
- Lists copied from a running EVE client. The forms are those that SMT and SLH read, and CCP's words for the types in every language.
- Jump bridges, beacons, hub upgrades and signatures from a real SMT folder, and a setup file that somebody else sent.
- By hand: "Quit" in the menu of the tray, always on top in a real window, and the file windows for saving and opening.
- macOS and a Linux desktop. The tests also ran on Linux.

## Open

- A second start while the first is hidden in the tray opens a second app with the same settings, and the last one to close wins. SMT does the same. To be solved with the installer in phase 7.
- ESI has the upgrades of sovereignty hubs, but only for station managers of the corporation that owns them.
