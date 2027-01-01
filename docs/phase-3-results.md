# Phase 3 results

Measured on 23 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, 60 Hz screen.

## Limits of ESI

`LongSessionTests` runs the whole app for two simulated hours with five signed-in characters that are online, always on the move and have no logs, and with every live panel open. The made-up servers
say how long their answers stay valid, using the times that the real ones gave in December 2026.

| | Used | Allowed |
|---|---|---|
| Location and online state, for each character in 15 minutes | 394 tokens | 1200 |
| All requests to ESI together, in 15 minutes | 1061 | no single limit |
| Requests to zKillboard in two hours, with no new kills | 256 | 15 a second |

A character with logs is checked every 30 seconds instead of every five, and an offline one every ten minutes. Data that is not shown anywhere is not requested.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL. "After" has every new layer on and new values on all systems each second, far more often than real data changes.

| | Before: frames/s, slowest 5% | After: frames/s, slowest 5% | Longest rebuild after |
|---|---|---|---|
| Pan, whole map | 60, 17.2 ms | 59, 17.2 ms | 41 ms |
| Pan, region | 60, 17.0 ms | 59, 17.1 ms | 13 ms |
| Pan, close | 60, 17.1 ms | 59, 17.0 ms | 12 ms |
| Zoom from the whole map to close and back | 60, 18.0 ms | 59, 17.3 ms | 14 ms |
| The same, geographic | 60, 17.4 ms | 59, 17.3 ms | 12 ms |
| Switching layout four times a second | 58, 27.2 ms | 56, 30.0 ms | 33 ms |

The missing frame is lost when all values change: their texts are drawn into a new image, which takes 11 to 41 ms and costs one to three frames. With real data, that happens when a kill arrives or an hour ends.
Drawing that image on another thread would avoid this. It has not been done.

## Seen in the real app

The Release app on Windows, with live data from ESI, zKillboard and EVE's website and the made-up logs of `fake-session`: whole map and Delve with owners, ADM, timers and incursions; the panels for kills,
sovereignty, conflicts and characters; bookmarks; and the last hour playing.

## With real characters

Nobody has signed in yet, because only the player can do that. To finish this phase:

1. At https://developers.eveonline.com, the application must have the callback `http://localhost:8763/callback/` and these scopes: `esi-location.read_location.v1`, `esi-location.read_online.v1`,
   `esi-characters.read_contacts.v1`, `esi-corporations.read_contacts.v1`, `esi-alliances.read_contacts.v1`.
2. Build SMTx with the client ID ([decision 0011](decisions/0011-sign-in.md)). Otherwise the panel asks for it. In SMTx, open Characters and sign in two or more characters.
3. Fly for an hour or more. Each character should stay in the right system, and "Signed-in characters" and "EVE data (ESI)" at the bottom should stay green.
4. Choose the background "Standings" and compare a region with SMT.
5. Restart SMTx. The characters should still be signed in.

## Comparison with SMT

It found five faults, all fixed and each covered by a test: kills were skipped after an outage of ten minutes, a dead zKillboard looked like a quiet map, the map waited forever once zKillboard was turned off, kills were
missing after turning it off and on, and one wrong number hid up to a thousand names. A sixth was only a risk: ESI may keep an old time on an unchanged answer, which would have made a character appear offline. This can no longer happen.

Remaining differences:

- One value at a time on each system. SMT draws several circles on top of each other.
- The owner's ticker is shown when zoomed in, with the value "ADM". SMT writes it below every system.
- Personal contacts also count for standings, and take priority over those of the corporation and the alliance.
- Kills made only by NPCs are not shown.
- A fight that starts later is pale on the map; SMT shows it like the others.

## Not checked

- A real sign-in, a real location, real standings, and a real session of hours.
- The macOS keychain, and `secret-tool` on Linux with a real keyring. Both have code; the Linux one was tested with a stand-in.
- The app's window on macOS and Linux. All tests pass on Ubuntu 22.04.
- Whether the rules for camps and gangs are accurate: they were only compared with made-up kills.
- The new texts in seven languages have not been read by native speakers.
