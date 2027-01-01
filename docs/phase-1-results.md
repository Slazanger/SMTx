# Phase 1 results

Measured on 23 December 2026 on one Windows 11 computer, with the real map (5,255 systems, 67 regions).

## Drawing

`dotnet run -c Release --project tools/SMTx.MapCheck -- speed`, 2400 x 1350 pixels, 60 Hz screen, OpenGL. The app's own map control, moving for four seconds in each case.
Times are the processor time per frame. They do not include waiting for the graphics card, so they cannot be compared with "Work" in
[phase 0](phase-0-results.md#1-map-speed).

| | Frames/s | Slowest 5% of frames | Rebuilding, typical / slowest 5% | Drawing |
|---|---|---|---|---|
| Pan: whole map, region or close | 60 | 18.2 ms | none | 0.02 ms |
| Zoom from the whole map to close and back | 60 | 18.1 ms | 2.2 / 3.5 ms | 0.04 ms |
| The same, geographic | 60 | 17.8 ms | 0.9 / 1.9 ms | 0.03 ms |
| Switching layout four times a second | 57 | 26.5 ms | 9.3 ms for each switch | 0.02 ms |

Before exits, constellation borders and markers were added, rebuilding took 0.9 / 2.2 ms while zooming in the schematic layout and 8.3 ms for a switch.

In two runs, the idle app used 0 and 31 ms of processor time over five seconds. Reading the map took about 0.1 s and placing everything in both layouts about 0.4 s, away from the UI thread. This is
repeated when the text size, language or a marker setting changes, and the old map stays in use meanwhile.

## The app

Release build on the same computer: the window appears after about 1 s and the map after 2 to 3 s, and the app uses 300 to 460 MB of memory. Eight languages added 124 KB to the map file.

## Readability

Each region opened at its default size in the schematic layout, with a 1280 x 800 map at normal text size. A test in `SMTx.Map.Tests` covers this.

- 62 of 67 regions show every name in English.
- Domain leaves out 11 of 189 names, Vale of the Silent 6 of 118, Stain 1 of 132, Sinq Laison 2 of 107 and Metropolis 2 of 158. Domain leaves out
  14 in Japanese and 12 in Korean. All of them appear by 1.6 times zoom (twice, for one name in Japanese), and when hovering over the system.
- Now that the value is shown in a circle or a square, Domain leaves out 7 names in English and Vale of the Silent 5, or 15 and 6 with Ubuntu's font. The other numbers here are from before that change.
- These numbers are for the Windows font. The map uses each operating system's own font, and some are wider. Domain, the most crowded region, then leaves out 13 of 189 on
  macOS (30 in Japanese) and 25 on Ubuntu. Even with text 20% wider, no other region leaves out more than 12%, and all names appear by twice the scale.
  Shipping one font would give the same result on every operating system.
- No visible name covers another name or another system, in either layout. Names can still lie across gate lines.
- The geographic layout is much denser. Domain opens there with constellation names, and system names appear when zooming in.

## Not checked

macOS and Linux windows, integrated graphics, more than one screen, very large text on a screen at 200% (the map's image is then made less
sharp to stay within what graphics cards accept; only its size is tested), touch, and a screen reader. The app's own texts in the seven languages other than English have not been
read by a native speaker. The tests also run on macOS and Ubuntu, but do not open a window on a screen there.
