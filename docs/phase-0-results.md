# Phase 0 results

Answers to the three questions in [phase 0](PLAN.md#0-foundations-and-risky-questions). The code is in [`experiments/`](../experiments/README.md).
Measured on 23 December 2026, on one Windows 11 computer. **Untested** means exactly that: nothing has been inferred from the Windows result.

| | Windows | macOS | Linux | Browser |
|---|---|---|---|---|
| Map speed | Yes on a Radeon RX 7900 XTX. Falls just short on integrated graphics | Untested | Untested | [Yes](phase-8-results.md#speed-in-a-browser), in Edge |
| Overlay | Yes, above an ordinary window. Untested above EVE | Untested | Untested on X11 and Wayland | Not applicable |
| Log rules | Reading method confirmed with invented logs | Untested | Reading method confirmed with invented logs. Untested with EVE under Proton | Not applicable |

All steps below need the .NET SDK version in `global.json` and the .NET 10 runtime, and start from the top folder of the repo.

## 1. Map speed

**Answer so far:** the cached mesh holds 60 frames a second while zooming on a fast graphics card, even when it is rebuilt for every frame. So the map can
always be sharp, without tricks such as swapping between pre-rendered sizes.

An invented map of the same size as EVE's (5,202 systems, 6,874 gates), with every name shown, zooming from the whole map to 40 times and back in four seconds.
2400 x 1350 pixels, 60 Hz screen. "Work" is the time to draw one frame, including the wait for the graphics card.

| | RX 7900 XTX | Integrated (Ryzen 9 7900) | No graphics card |
|---|---|---|---|
| Nothing drawn, for comparison | 60 fps | 60 fps | not run |
| Panning | 60 fps, 1.6 ms | 60 fps, 2.8 ms | 7 fps |
| Zooming, never refreshed | 60 fps, 1.6 ms | 56 fps, 3.0 ms | 4 fps |
| Zooming, refreshed in steps of 15% | 60 fps, 1.6 ms | 60 fps, 1.8 ms | 27 fps |
| Zooming, refreshed every frame | 60 fps, 2.0 ms | 58 fps, 2.3 ms | 28 fps |
| The same with a map ten times the size | 52 fps, 12.3 ms | 26 fps, 15.5 ms | 1 fps |

- **Rebuilding is cheap:** 0.6 to 0.8 ms for the whole map, as long as the arrays are reused and only positions change.
- **Not rebuilding is not an option.** Lines and names grow with the zoom and turn into a blur.
- **Integrated graphics are borderline.** Some frames took two screen refreshes (slowest 5%: 27 ms). An earlier run of the same test was worse, at 54 to 58 fps
  and 40 fps when refreshed every frame. The drawing itself takes under 3 ms, so it is probably not the cause. The screen was plugged into the other card, so
  each frame had to be copied across, which may be the cause. That has not been checked. This is also one of the smallest integrated chips.
- **The test is harder than the real map,** which only shows names once zoomed in ([decision 0004](decisions/0004-map-information-density.md)). This matters most
  without a graphics card, where drawing 5,202 names on the whole map is most of the cost.

**To close the gaps** (35 seconds each; close other programs, then paste the table it prints here):

macOS, Linux and other Windows computers. On Linux, repeat with `-- --wayland`. For integrated graphics, use a laptop, or plug the screen into the
motherboard.

```
dotnet run -c Release --project experiments/map-speed/MapSpeed.Desktop
```

Browser. Measured in phase 8 with the app itself instead of this test, in Edge only. For other browsers, open the address that the second command prints. The table appears in the page.

```
dotnet workload install wasm-tools-net10
dotnet run -c Release --project experiments/map-speed/MapSpeed.Browser
```

## 2. Overlay

**Answer so far:** on Windows, yes. Avalonia provides the see-through window that stays on top. Letting clicks through needs one Windows call.

An automatic check, looking at real screen pixels above a window of another process, passed all of these:

- The empty part of the overlay shows the window behind unchanged, and the half-transparent part blends with it.
- A real mouse click on the overlay reaches the window behind, and the overlay does not take the focus.
- The overlay stays on top when the window behind is clicked, and when that window fills the screen without a border.

EVE itself was not running. Its "Fixed Window" mode should behave like the borderless window, but that is untested, and so is its "Full Screen" mode.

| System | How the test does it | State |
|---|---|---|
| Windows | `WS_EX_TRANSPARENT` and `WS_EX_LAYERED` | Works |
| macOS | `ignoresMouseEvents`, a higher window level, and permission to sit over full-screen apps | Written, never run |
| Linux, X11 | An empty input area on the window (XFixes) | Written, never run |
| Linux, Wayland, through XWayland (Avalonia's default) | The same as X11. Depends on the desktop | Written, never run |
| Linux, Wayland, native | No known way to stay on top or let clicks through. Avalonia's documentation does not mention either for its [early Wayland support](https://docs.avaloniaui.net/docs/platform-specific-guides/linux) | The test only reports what the system gives it |

**To close the gaps:** run it, follow the four steps shown in the blue window, and note which ones fail along with the lines printed in the terminal.
On Linux, do this on an X11 session, then on GNOME and KDE with Wayland, then once more with `-- --wayland`.

```
dotnet run -c Release --project experiments/overlay/OverlayTest
```

Above EVE, on every system: start the game, then run this. Click the red box and check that the game gets the click. Try each display mode in EVE's settings.
Press Ctrl+C in the terminal to stop.

```
dotnet run -c Release --project experiments/overlay/OverlayTest -- --overlay-only
```

## 3. Logs

**Answer so far:** SMT's method of reading logs works on Windows and Linux. What the macOS client and EVE under Proton actually write is untested.

A second program kept invented logs open and appended to them, as EVE does:

| | Windows (NTFS) | Linux (ext4, in WSL) |
|---|---|---|
| New text seen through an open file handle | Yes | Yes |
| Seen in a folder listing | **No** | Yes |
| Seen by `FileSystemWatcher` | **No** | Yes |
| UTF-16 and UTF-8 told apart, half-written lines held back, newest system found | Yes | Yes |

So checking the length of the open file works everywhere, and is the only one of the three methods that works on Windows.

| Rule from SMT | macOS client | EVE under Proton |
|---|---|---|
| Folder | Players report `~/Documents/EVE` ([2025](https://forums.eveonline.com/t/where-are-pi-templates-stored-on-macos/499591), [wiki](https://wiki.eveuniversity.org/EVE_logs)) | `steamapps/compatdata/8500/pfx/drive_c/users/steamuser/My Documents/EVE/logs` in the Steam library ([wiki, 2022](https://wiki.eveuniversity.org/EVE_logs)) |
| Folder name | SMT looks for `Logs`, but the wiki says `logs`. That matters on a case-sensitive disk, so ignore case when matching | The same |
| UTF-16 chat logs, UTF-8 game logs, header, file names, UTC times | Untested | Untested |
| "Channel changed to Local" | Untested. English only on every system: no sample from another client language was found | The same |

macOS may ask the player for permission before an app can read Documents. The app needs to explain this and handle a refusal.

**To close the gaps:** with EVE running and a character logged in, run this, then jump through a gate or type in a channel while it watches for a minute.
It only reads the logs, and prints only counts: no names, systems or messages. If it finds no folder, add the path to the end of the command.

```
dotnet run -c Release --project experiments/log-reading/LogCheck -- check
```

The rules hold if every file has the expected name, encoding, listener and header, new lines were seen, and the delay is a few seconds. If Local logs exist but none contains
the English line, open one to see what the client writes instead.

## Also found

- **Linux needs `libICE` and `libSM`.** Avalonia's X11 support fails at startup without them, even with session management turned off. Normal desktops have them;
  the bare Ubuntu in WSL does not. So no window has been opened on Linux yet, neither the app nor these tests. Phase 7 packages must list both.
- **SkiaSharp must be the same version that Avalonia uses.** A newer one started on Windows but crashed on Linux. A test in `SMTx.Desktop.Tests` now covers it.
- **xUnit stays on version 3.2** until `Avalonia.Headless.XUnit` accepts version 4.
