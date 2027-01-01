# Phase 2 results

Measured on 23 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, 60 Hz screen.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL, with 60 reports, four characters and a danger zone, and one report appearing
and disappearing four times a second. `speed-without-intel` runs the same test on an empty map.

| | Frames/s | Slowest 5% of frames | Rebuilding, typical / slowest 5% | Without intel |
|---|---|---|---|---|
| Pan: whole map, region or close | 60 | 17.5 ms | 0.00 / 0.13 ms | none |
| Zoom from the whole map to close and back | 60 | 17.4 ms | 1.9 / 3.0 ms | 2.0 / 3.1 ms |
| The same, geographic | 60 | 17.5 ms | 0.7 / 2.0 ms | 0.7 / 1.7 ms |
| Switching layout four times a second | 60 | 24.1 ms | 8.1 ms for each switch | 8.8 ms |

A new report only rebuilds the intel marks, which takes about 0.1 ms. Drawing takes 0.02 to 0.06 ms, or 0.02 to 0.03 ms without intel.

## Reading logs

- With a real folder, the first check took about 90 ms, and following 59 files took 0.3 to 1 ms per check, four times a second. The folders are listed only when they
  change, and every 30 seconds to be safe. Listing them every second had cost 50 to 90 ms and 25 MB each time.
- The parser was compared with SMT's rule on 14,100 different messages from real intel channels. They agree on most of them. The differences that were examined were mostly words that SMT mistakes for systems.
  None of those messages are in this repository.

While following a folder where nothing new was written, the whole app used 47 and 63 ms of processor time over five seconds, and 280 MB of memory.

## Readability

If every system had a report at once, a neighbouring system's badge would touch 4% of the names in the region view on Windows, and 11% with the wider font of Ubuntu. A system's own badge never covers its name. Now that the value is shown in a circle or a square, the figures are still below 5% and 12.5%.
Shipping one font would give the same result on every operating system.

## Made-up sessions

`dotnet run --project tools/SMTx.MapCheck -- fake-session <new folder>` writes the logs of two invented characters. Choose that folder under "EVE logs and channels". It shows the whole path from a line in a
log to the map, the feed and an alert, without EVE, on every operating system.

## Beside SMT

The test that ends this phase: a real session with SMT and SMTx reporting the same intel. It has not been done, because it needs EVE.

1. Start SMT and SMTx. In SMTx, open Panels > EVE logs and channels. It must say "EVE logs: reading" and name the right folder.
2. Give both the same channel filters. Under "Test", a message from the channel must appear.
3. Fly for half an hour or more. Compare the intel lists and the marks on the map, and jump between systems with two characters.

Expected differences: SMTx removes older marks after "clear", does not mark questions, and does not mistake ordinary words for systems.
Write down any message that only one of them understood.

## Chosen differences from SMT

- Reports about the same system within five seconds play the sound once. For this, all reports that name no system count as the same place. The time can be set for each rule.
- A rule for the danger zone also alerts when a report's distance is unknown, for example while the character is in a wormhole. It can be switched off in the rule.
- A report without a known system plays the sound but does not flash the window, as SMT does. Flashing can be switched on in the rule.
- A character found in the Local logs of the last 26 hours is listed as offline at its last known location. SMT leaves out sessions from before downtime.
- The details panel lists the reports about the selected system. SMT highlights them in its list while the mouse is over a system.
- Characters cannot be removed from the list by hand.

The comparison with SMT's source also found six faults, all now fixed and most covered by a test: hostiles reported right after "clear" by the same player were lost, channels with a character such as ":" in
the name were not read, filters did not look at the sender, short forms failed while no character had a location on the map, combat was marked on the map only if a rule alerted, and a log that failed to open twice was read again as if it were new.

## Not checked

- A live EVE client: window titles, following the focused window, and the delay until an alert.
- macOS and Linux desktops: finding the folder was only tested with made-up folders. Sound and speech were never played there. Without a list of windows, a character counts as online if the client wrote
  something in the last hour, and the map does not follow the focused window.
- Messages shown above EVE itself. Exclusive full screen will hide them.
- Speech in languages other than English: this computer only has English voices, so the sound played instead.
- Decloak alerts on clients in other languages: only the English texts are known.
- The app's new texts in seven languages have not been read by native speakers.
