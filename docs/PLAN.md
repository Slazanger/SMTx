# SMTx plan

Status: 2026-12-24. Phase 0 is built. Its tests still have gaps on macOS and Linux: [results](phase-0-results.md).
Phase 1 is built, and checked on Windows only ([results](phase-1-results.md)). Phase 3 is built, but nobody has signed in with a real character yet ([results](phase-3-results.md)).
Phase 4 is built, but nothing was set in a real game yet ([results](phase-4-results.md)). Phase 5 is built, but not yet used beside a real game ([results](phase-5-results.md)).
Phase 6 is built, with what still needs a real character ([results](phase-6-results.md)). Phase 7 is built, but not published, not signed and not tried on a Mac ([results](phase-7-results.md)).

## Goal

Everything SMT does for an EVE player, on Windows, macOS and Linux first, then Android, iOS and the browser, from one C# codebase.

**First milestone (end of phase 2):** a player can leave SMTx open beside the game, see their characters move on the region map, and be warned
when hostiles are reported nearby. Neither earlier rebuild got this far, so everything before it is kept as small as possible.

## What each platform can do

EVE writes its log files on the computer it runs on. That decides more than the UI framework does.

| | Windows, macOS, Linux | Android, iOS, browser |
|---|---|---|
| Maps, routes, jump planner, live ESI layers | Yes | Yes |
| Character location | From logs, or ESI | ESI only |
| Intel channels, decloak and combat alerts | Yes | No: there are no log files to read |
| Overlay above the game | Yes, with limits on Linux | No |

So mobile and browser are companion apps. Sending intel from a player's desktop to their phone would need a relay service, with hosting costs and
privacy questions. It is not in this plan.

## Architecture

```
SMTx.Desktop, SMTx.Android, SMTx.Browser   (later: SMTx.iOS)
     |          entry points and platform services
SMTx.App        Avalonia views, view models, settings
     |      \
SMTx.Eve   SMTx.Map
     |      /
SMTx.Core       domain types, map data, routing, intel rules
```

- **State.** Services publish immutable snapshots (locations, intel, kills, sovereignty). Map layers and view models each subscribe to what they
  need. This replaces `EveManager`, which does everything in SMT.
- **Map.** Each overlay is a separate cached layer, drawn with Skia by one renderer. SMT creates UI controls for each system.
- **Services.** All ESI traffic goes through one pipeline for caching and rate limits. Each outside source can fail on its own.
- **Static data.** `SMTx.DataGen` combines CCP's static data export, including its 2D map layout, with a few hand-kept files. The result is one versioned
  file shipped with the app. Sources and reasons: [decision 0002](decisions/0002-data-sources.md). The file itself: [decision 0007](decisions/0007-map-data-file.md).
- **Layouts.** Desktop uses docking; tablets, browsers and phones use fixed layouts. All show the same panels, which do not know where they are placed:
  [decision 0003](decisions/0003-app-layouts.md).
- **Map density.** The player picks a lens, detail follows zoom, and each kind of mark has a fixed place:
  [decision 0004](decisions/0004-map-information-density.md).
- **Builds.** One build tool makes every package, both locally and in GitHub Actions: [decision 0005](decisions/0005-builds.md).
- **Licence.** MIT, the same as SMT: [decision 0006](decisions/0006-mit-licence.md).
- **Languages.** The app is shown in every language of CCP's export: English, German, Spanish, French, Japanese, Korean, Russian and Simplified Chinese.
  Names come from the export, the app's own texts from one resource file per language.
- **Settings.** Versioned JSON, with the docked layout in our own form: [decision 0008](decisions/0008-saved-layout.md). Tokens go in the operating system's credential store.

Main packages: Avalonia 12, SkiaSharp, CommunityToolkit.Mvvm, Dock.Avalonia, xUnit v3. ESI has a small client of our own ([decision 0010](decisions/0010-own-esi-client.md)).
Reasons and rejected options: [decision 0001](decisions/0001-stack-and-approach.md).

## Phases

Each phase ends with something usable, on all three desktop systems.

### 0. Foundations and risky questions

- Solution, shared build settings, formatting and tests.
- The build tool, with GitHub Actions that check every push on Windows, macOS and Linux and make unsigned packages on demand.
- Three throwaway tests, each answering one question:
  1. **Map speed.** An early test on Windows drew the whole universe in about 1 ms with cached meshes
     ([numbers](decisions/0001-stack-and-approach.md#drawing-test)). Repeat it on macOS, Linux, integrated graphics and in the browser, and
     add continuous zooming. Target: 60 frames a second on desktop.
  2. **Overlay.** On each desktop system, can a window stay above EVE, be transparent, and let clicks through? Include Linux on X11 and Wayland.
  3. **Logs.** Do SMT's log-reading rules hold for the macOS client, and for EVE under Proton on Linux?

*Done when:* the checks pass on all three, the same command makes a package locally and in GitHub Actions, and each question has a written answer.

### 1. The map

Data generator, one map that zooms from the universe to a region, switching between schematic and geographic layouts, exits to neighbouring
regions, a constellation layer, the four zoom levels with fixed places for marks, regions overview, search,
static markers, colour schemes, every language of CCP's export. System details, text size, full screen and the quick command box. The panel rules and the docking layout.

*Done when:* every region SMT shows is readable in the schematic layout, and moving between regions or layouts feels immediate.

### 2. Live intel (first milestone)

Log reading, characters and locations from Local, structured intel and filters, danger zone, alert rules, spoken alerts, a feed of nearby intel, game log panel.
First-run setup, and a clear status for each data source.

*Done when:* it has been used beside SMT for a real session and reported the same intel, apart from fixes we chose.

Built, but not yet used beside SMT: [phase 2 results](phase-2-results.md#beside-smt) says how.

### 3. EVE sign-in and live data

SSO, token storage, the ESI pipeline, kills and jumps, sovereignty, faction warfare, insurgencies, incursions, zKillboard. Gate camps and roaming
gangs worked out from live kills. Bookmarks. Rewind for the last hour of intel and kills.

*Done when:* a long session with several characters stays inside ESI's limits.

Built. A simulated session stays far inside them; a real one is still to be done: [phase 3 results](phase-3-results.md#with-real-characters) says how.

### 4. Navigation

Gate routing, Ansiblex network, Thera, Turnur and Zarzakh, jump ranges, capital planner with jump waits and fatigue, in-game waypoints.
Danger along the route, a safer alternative, and avoiding whole regions or constellations.

*Done when:* a fixed set of routes matches SMT, or differs for a written reason.

Built, and the routes match: [phase 4 results](phase-4-results.md) has the reasons for the others, and says how to try it with real characters.

### 5. Overlay

Hunter and gatherer modes, per-character windows, a route strip, click-through and hotkey, within the limits found in phase 0.

Built: [phase 5 results](phase-5-results.md) says what works on which system and what was not tried.

### 6. Remaining features and moving over from SMT

Signatures, pasted local lists and d-scans, fleet, storms, hub upgrades, tray behaviour, importing SMT settings, sharing a setup
as a file.

*Done when:* every row in [feature-parity.md](feature-parity.md) is done or deliberately dropped.

Built, except for what only a real character can show: [phase 6 results](phase-6-results.md) lists it.

### 7. Desktop release

Installers, updates, signing and notarisation, licence notices for the bundled libraries, the release workflow, public beta ([decision 0013](decisions/0013-velopack-and-github-releases.md), [how to release](releasing.md)).

### 8. Android, iOS and browser

The two-pane and single-pane layouts, touch controls and companion features. The first task is the browser result from phase 0. Building for iOS needs a Mac.

Begun: the layouts, touch, the Android app and the browser app are built, and one renderer is fast enough in the browser. [Phase 8 results](phase-8-results.md) says what is there and what comes next.

## Risks

| Risk | What we do |
|---|---|
| Overlay on Wayland. Avalonia runs through XWayland by default there, and its native Wayland support is at an early stage | Test in phase 0. State clearly what works rather than faking it |
| One renderer is too slow in the browser, as `SMTx_old` appears to have found | Answered in phase 8: it is not, on a computer. Phones are not measured |
| ESI limits, with many characters per player | One pipeline, cache times respected, poll only what is visible |
| Volunteer-run sources change or vanish | Each source is optional and marked stale when it fails |
| The rebuild stalls again before it is useful | The first milestone is phase 2, and no mobile work starts before phase 7 |

## Questions for the maintainer

The plan uses the default until you decide.

| # | Question | Default | Needed by |
|---|---|---|---|
| 1 | **Platform order.** Desktop first, mobile and browser as companions later? | Yes | Phase 0 |
| 2 | **EVE application.** Register a separate one for SMTx, so its tokens and limits are not mixed with SMT's? You have to do this at developers.eveonline.com | Yes, separate. Done; its client ID is not in the repository | Phase 3 |
| 3 | **Pochven.** CCP's layout differs most from SMT's here. Keep CCP's, or move its systems in the corrections file? | Keep CCP's. Built that way | Phase 1 |
| 4 | **NPC kill change.** Calculate it from ESI history instead of calling Dotlan? | Calculate it. Built that way | Phase 3 |
| 5 | **Universe map editing.** Drop it, now that layouts come from CCP and corrections are a small file? | Drop it. Built that way | Phase 1 |
