# 0001: Avalonia 12 on .NET 10, built in finished slices

Status: Proposed
Date: 2026-12-23

## Context

SMT is a Windows-only WPF app. SMTx must run on every platform and stay in C#. There have been two earlier attempts:

| | `SMTAvalonia` (2023 to 2025) | `SMTx_old` (Dec 2025 to Apr 2026) |
|---|---|---|
| Approach | New Avalonia front end on SMT's existing `EVEData` library | New code, with desktop, browser, Android and iOS from the start |
| Got to | Dockable panels, a hard-coded region view, a basic universe view | 3D star map, sign-in and token refresh, character details |
| Missing | Most panels were never connected to live data | Region maps, log reading, routing. Intel and route panels show mock data |
| Tests | None | None |

Both built the shell and the platforms first. Neither reached the thing people open SMT for: seeing where they are and what
is coming at them.

`SMTx_old` also ended up with a separate WebGL map for the browser beside the normal one, and two data formats (SQLite and JSON).

## Decision

1. **Avalonia 12**, targeting **.NET 10**.
2. **One Skia map renderer** used on every platform, drawing from a scene that knows nothing about Avalonia.
3. **Desktop first.** Windows, macOS and Linux are built and tested from the first commit. Mobile and browser come after the
   desktop app is useful, but shared code must always be able to run there.
4. **Finished slices.** Each phase ends with something a player can use with real data.
5. **Static map data is one read-only file format** on all platforms, produced by `DataGen`.
6. **New core library** instead of reusing `EVEData`. It is built around a global singleton, identifies systems by name and holds
   UI state. Rules and tests are ported; structure is not.

## Alternatives

- **.NET 11.** It is installed on the dev machine, and reaches end of support on the same day as .NET 10 (14 November 2028).
  Avalonia 12 recommends .NET 10 and requires it for Android and iOS, so .NET 11 gains little and risks the mobile goal.
- **.NET MAUI.** Microsoft does not support Linux with it, and EVE players do use Linux.
- **Uno Platform.** Covers the same platforms. Both earlier attempts and the maintainer's experience are in Avalonia, and the closest
  match to WPF matters here.
- **Web front end with a C# back end.** Good reach, but reading local log files and drawing an overlay over the game need a desktop app anyway.
- **Continuing `SMTx_old`.** Its sign-in flow, browser token handling and static data parser are worth reading when we reach those
  parts. Its 3D camera and view models are not a base to build on.

## Drawing test

A throwaway Avalonia 12.2.2 app, 23 December 2026: all 5,202 systems and 6,874 gates from SMT's data, panning constantly in a 2400 x 1350 pixel
window on Windows with a Radeon RX 7900 XTX and a 60 Hz screen. One run each of about 2.5 seconds, so treat small differences as noise.

| Method | Whole map, no names | Whole map, all names | Zoomed in, names |
|---|---|---|---|
| A control per item (as in `SMTAvalonia`) | 28 fps | 14 fps | 42 fps |
| One draw call per item (as in `SMTx_old`) | 34 fps | 16 fps | 20 fps |
| Skia `DrawPoints` and text blobs | 52 fps | 30 fps | 25 fps |
| Cached mesh and texture atlas | 60 fps, 0.7 ms | 60 fps, 1.0 ms | 60 fps, 1.1 ms |

With ten times the systems and gates, the mesh still held 60 fps (8.3 ms). Without a GPU, it managed 50 fps, or 40 with names.
Not tested: macOS, Linux, integrated graphics, the browser, phones, or continuous zooming, which has to refresh line edges and text sharpness.

## Consequences

- The Skia renderer must prove itself in the browser before phase 8 is promised. Phase 0 tests that.
- An overlay above the game depends on the operating system's window manager. Linux on Wayland may not allow all of it.
- Reconsider if the phase 0 map test misses its target on any desktop platform.

Sources: [Avalonia 12 breaking changes](https://docs.avaloniaui.net/docs/avalonia12-breaking-changes),
[supported platforms](https://docs.avaloniaui.net/docs/supported-platforms),
[.NET release index](https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json).
