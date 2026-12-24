# Phase 5 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, two screens of 3840 x 2160 at 150%.

## What an overlay is

A window without a frame that stays above the game. It has a small map cut out of the whole one (`MapExtract`), drawn by the same renderer as the main map. There is one that follows the active character, and one for each
character, all open at the same time if the player wants. The panel "Overlay" opens them and sets how they look. The first can also be opened from the View menu and by searching.

- **Hunter**: the region of the character with the systems just beyond it, or only what is within some jumps. NPC kills and their change, intel, camps, gangs, route.
- **Gatherer**: the systems within some jumps, one row for each jump, with the number of jumps in each.
- **Pointing at a system** says its security, region, NPC kills, the last intel in the words of the channel, and its jump bridges and wormholes.
- **Route strip**: a dot for each jump. A danger is a red diamond, a camp at another gate of the system a ring, and a stop has a line below it. The first danger is also said in words.
- **Click-through**: from the overlay, the panel, the View menu, by searching, or with Ctrl+Alt+Shift+T. It applies to all overlays and is off after every start. While it is on, each overlay says how to turn it off: with the keys if
  they work, otherwise with the menu. If another program has the keys, such as a running SMT, the app says so.

## Where it works

| | Windows | macOS | Linux, X11 | Linux, Wayland |
|---|---|---|---|---|
| Above the game | Yes | Built, not tried | Built, not tried beside a game | Up to the desktop. The panel says so |
| Click-through | Yes | Built, not tried | Yes, by an automatic test | Built the same way, not tried |
| Keys | Yes | No: macOS asks the player to allow watching the keyboard. The panel says so | Yes, by an automatic test | No. The panel says so |

A game that has the screen to itself (exclusive full screen) covers every overlay. EVE has to run in a window or in "fixed window" mode. This was not tried with EVE.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL. The last column is `speed-with-overlays`: two overlays above the map, whose intel changes four times a second.

| | Before: frames/s, slowest 5%, longest rebuild | After | After, with two overlays |
|---|---|---|---|
| Pan, whole map | 59, 17.4 ms, 41 ms | 59, 17.3 ms, 40 ms | 59, 17.1 ms, 39 ms |
| Pan, region | 59, 17.5 ms, 12 ms | 59, 17.2 ms, 12 ms | 59, 17.0 ms, 12 ms |
| Pan, close | 59, 17.6 ms, 11 ms | 59, 17.3 ms, 11 ms | 59, 17.0 ms, 11 ms |
| Zoom from the whole map to close and back | 59, 17.8 ms, 13 ms | 59, 17.5 ms, 14 ms | 59, 17.3 ms, 13 ms |
| The same, geographic | 59, 17.8 ms, 12 ms | 59, 17.4 ms, 11 ms | 59, 17.3 ms, 12 ms |
| Switching layout four times a second | 56, 31.0 ms, 35 ms | 56, 31.6 ms, 34 ms | 56, 30.8 ms, 34 ms |

Cutting out a map takes 5 to 30 ms, only when the character comes to another region (hunter) or system (gatherer). The app with two overlays and a line of intel every few seconds used about 9% of one processor core and 316 MB,
measured once for 10 seconds. The dots do not run along the route on an overlay, so that it rests.

## Seen in the real app

The Release app on Windows, with live data and the made-up logs of `fake-session`: both modes, both characters at once, intel, NPC kills, "Set destination" from the menu of the overlay, the strip with a danger, moving and resizing,
the same place after a restart, and an overlay whose saved place was on a screen that does not exist. With click-through on, Windows said that a click at the overlay belongs to the window behind it, and after the keys to the overlay again.

## Different from SMT

| | SMT | Here | Why |
|---|---|---|---|
| Usual opacity | Background 0.2, content 0.5 | 0.35 and 0.9 | Names are readable above a bright scene. Both can be changed from 0.05 to 1 |
| Windows | One, or one for each character by a setting | Any of them, side by side | No setting to find first |
| After a start | Closed | Those that were open open again | |
| Route | Hunter only | Both modes | A miner has a way home too |
| Ages of intel, names of characters, jump bridges | Settings of their own | Those of the main map | One place for each. Can be added if somebody misses them |
| NPC kills | Size of a circle around the system, which keeps the colour of its security | Number and colour in the system. Security is said when pointing at it, and shown if NPC kills are turned off | As on the main map |
| What can be hidden | Also the name and place of the character, the names of systems and the route | The strip, NPC kills and their change | Left out until somebody asks |
| Click-through | Hides the row of buttons | Hides the buttons, and keeps the title and how to come back | Nobody should be stuck |
| Quiet or broken | Looks the same | A line says if logs or data are missing, or if the past is shown | |
| Unknown place, such as a wormhole | Empty, and stays empty in some cases | Says so, and comes back with the next jump | |

## Found by comparing it with SMT

Fixed, each with a test: "no known danger" was said with a camp at another gate ahead, and while zKillboard did not answer; the rows of gatherer mode had the wrong shape after switching in a wide window; a planned route that starts
elsewhere looked like the way ahead; jump bridges out of the region were missing; the menu could change its system while it was open; and a window that did not take clicks again when asked is now made again. Pointing at a system
said nothing before.

## Not checked

- Beside a running EVE client, and above it in full screen.
- macOS at all. Linux only with automatic tests in WSL, without a look at the overlay.
- Screens with different scaling, and unplugging a screen while an overlay is on it. The rules for it have tests.

