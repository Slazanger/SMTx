# Phase 5 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md): Windows 11, two screens of 3840 x 2160 at 150%.

## What an overlay is

A window without a frame that stays above the game. It shows a small section of the whole map (`MapExtract`), drawn by the same renderer as the main map. One overlay follows the active character, and each character can have
their own. All of them can be open at the same time. The panel "Overlay" opens them and sets how they look. The one for the active character can also be opened from the View menu and by searching.

- **Hunter**: the character's region with the systems just beyond it, or only the systems within a set number of jumps. NPC kills and their change, intel, camps, gangs, route.
- **Gatherer**: the systems within a set number of jumps, one row for each jump, with the number of jumps in each.
- **Pointing at a system** shows its security, region, NPC kills, the latest intel as written in the channel, and its jump bridges and wormholes.
- **Route strip**: a dot for each jump. A danger is a red diamond, a camp at another gate of the system a ring, and a stop has a line below it. The first danger is also described in words.
- **Click-through**: from the overlay, the panel, the View menu, by searching, or with Ctrl+Alt+Shift+T. It applies to all overlays and is always off when the app starts. While it is on, each overlay says how to turn it off: with the keyboard shortcut if
  it works, otherwise with the menu. If another program is using the shortcut, such as a running copy of SMT, the app says so.

## Where it works

| | Windows | macOS | Linux, X11 | Linux, Wayland |
|---|---|---|---|---|
| Above the game | Yes | Built, not tried | Built, not tried beside a game | Depends on the desktop. The panel says so |
| Click-through | Yes | Built, not tried | Yes, by an automatic test | Built the same way, not tried |
| Keyboard shortcut | Yes | No: macOS asks the player for permission to monitor the keyboard. The panel says so | Yes, by an automatic test | No. The panel says so |

A game in exclusive full screen covers every overlay. EVE has to run in a window or in "fixed window" mode. This was not tried with EVE.

## Speed of the map

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, OpenGL. The last column is `speed-with-overlays`: two overlays above the map, with intel changing four times a second.

| | Before: frames/s, slowest 5%, longest rebuild | After | After, with two overlays |
|---|---|---|---|
| Pan, whole map | 59, 17.4 ms, 41 ms | 59, 17.3 ms, 40 ms | 59, 17.1 ms, 39 ms |
| Pan, region | 59, 17.5 ms, 12 ms | 59, 17.2 ms, 12 ms | 59, 17.0 ms, 12 ms |
| Pan, close | 59, 17.6 ms, 11 ms | 59, 17.3 ms, 11 ms | 59, 17.0 ms, 11 ms |
| Zoom from the whole map to close and back | 59, 17.8 ms, 13 ms | 59, 17.5 ms, 14 ms | 59, 17.3 ms, 13 ms |
| The same, geographic | 59, 17.8 ms, 12 ms | 59, 17.4 ms, 11 ms | 59, 17.3 ms, 12 ms |
| Switching layout four times a second | 56, 31.0 ms, 35 ms | 56, 31.6 ms, 34 ms | 56, 30.8 ms, 34 ms |

Extracting a section of the map takes 5 to 30 ms, and only happens when the character enters another region (hunter) or system (gatherer). The app with two overlays and a line of intel every few seconds used about 9% of one processor core and 316 MB,
measured once for 10 seconds. On an overlay, the dots do not move along the route, so that it does not have to be redrawn constantly.

## Seen in the real app

The Release app on Windows, with live data and the made-up logs of `fake-session`: both modes, both characters at once, intel, NPC kills, "Set destination" from the menu of the overlay, the strip with a danger, moving and resizing,
reopening in the same place after a restart, and an overlay whose saved place was on a screen that does not exist. With click-through on, Windows reported that a click on the overlay belongs to the window behind it, and after pressing the shortcut, to the overlay again.

## Different from SMT

| | SMT | Here | Why |
|---|---|---|---|
| Default opacity | Background 0.2, content 0.5 | 0.35 and 0.9 | Names are readable above a bright scene. Both can be set from 0.05 to 1 |
| Windows | One, or one for each character by a setting | Any of them, side by side | No setting to find first |
| After a start | Closed | Overlays that were open are reopened | |
| Route | Hunter only | Both modes | Miners need a route home too |
| Ages of intel, names of characters, jump bridges | Separate settings | Same as the main map | One place for each setting. Can be added if somebody misses them |
| NPC kills | Size of a circle around the system, which keeps the colour of its security | Number and colour in the system. Security is shown when pointing at it, or in the system if NPC kills are turned off | As on the main map |
| What can be hidden | Also the character's name and location, the names of systems and the route | The strip, NPC kills and their change | Left out until somebody asks |
| Click-through | Hides the row of buttons | Hides the buttons, but keeps the title and how to turn it off | Nobody should get stuck |
| Quiet or broken | Both look the same | A line says if logs or data are missing, or if past data is being shown | |
| Unknown location, such as a wormhole | Empty, and stays empty in some cases | Says so, and the map returns after the next jump | |

## Found by comparing it with SMT

Fixed, each with a test: "no known danger" was shown when there was a camp at another gate ahead, and while zKillboard was not responding; the rows of gatherer mode had the wrong shape after switching in a wide window; a planned route that starts
elsewhere looked like the current route; jump bridges leading out of the region were missing; the menu could switch to another system while it was open; and a window that did not accept clicks again when asked is now recreated. Pointing at a system
showed nothing before.

## Not checked

- Beside a running EVE client, and above it in full screen.
- macOS at all. Linux only with automatic tests in WSL, without looking at the overlay.
- Screens with different scaling, and unplugging a screen while an overlay is on it. The rules for this have tests.

