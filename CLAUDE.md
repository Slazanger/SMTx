# SMTx

A cross-platform rebuild of [SMT](https://github.com/Slazanger/SMT), Slazanger's Eve Map Tool: a live map and
intel companion for EVE Online. SMT is a Windows-only WPF app. SMTx keeps its ideas and features, not its structure.

- [docs/PLAN.md](docs/PLAN.md): architecture, phases, open questions. Read it before starting a phase.
- [docs/feature-parity.md](docs/feature-parity.md): every SMT feature and its status here.
- [docs/legacy-notes.md](docs/legacy-notes.md): SMT behaviour that is easy to get wrong, and SMT bugs not to copy.
- [docs/decisions/](docs/decisions/): why things are the way they are.

## Status

Phase 1, the map, is built: the map with both layouts, docking panels, search, details, colour schemes and eight languages. Phase 2, live intel, is built: log reading, characters, structured intel on the map, alerts, and the panels for them. Both have only been checked on Windows, and phase 2 has not yet been tried
beside a running EVE client. Phase 3, live data, is built: ESI, zKillboard, sign-in, bookmarks and replaying the last hour. Nobody has signed in with a real character yet.
Phase 4, navigation, is built: routes, jump bridges, wormholes, jump ranges and plans, and waypoints in the game. Setting waypoints has only been tested with fake servers.
Phase 5, the overlay, is built: both modes, one per character, click-through and the route strip. It has only been checked on Windows, and not beside EVE.
Phase 6, the remaining features and importing from SMT, is built: signatures, fleet, storms, hub upgrades, tray, sharing and importing. The fleet has only been tested with fake servers, and importing was tried once with a real SMT folder.
Phase 7, the desktop release, is built: installers, updates, signing hooks, licences and a release workflow. Installing and updating were tried on Windows from a local folder; nothing is published or signed, and nothing has been tried on a Mac.
Phase 8, Android, iOS and the browser, has begun: the layouts for small screens and touch on the map are built, and can be tried on a computer with `--companion`. The Android app is built, but has only been tried in an emulator, without signing in. The browser app is built, but has only been tried in Edge, without signing in. There is no app for iOS yet.
Measurements and gaps: [phase 0](docs/phase-0-results.md), [phase 1](docs/phase-1-results.md), [phase 2](docs/phase-2-results.md), [phase 3](docs/phase-3-results.md), [phase 4](docs/phase-4-results.md), [phase 5](docs/phase-5-results.md), [phase 6](docs/phase-6-results.md), [phase 7](docs/phase-7-results.md), [phase 8](docs/phase-8-results.md).

## Commands

The solution holds the apps for Android and browsers, so it needs `dotnet workload install android wasm-tools-net10` once. Without it, use the filter `SMTx.Desktop.slnf` instead.

```
dotnet build SMTx.slnx
dotnet test --solution SMTx.Desktop.slnf                  # the filter leaves out Android and the browser, which "dotnet test" cannot handle
dotnet run --project src/SMTx.Desktop
dotnet run --project src/SMTx.Desktop -- --companion     # the version for phones, tablets and browsers, with its own settings

dotnet run --project tools/SMTx.Build -- test             # what the Check workflow runs
dotnet run --project tools/SMTx.Build -- package win-x64  # installer and update files, into artifacts/packages. One at a time
dotnet run --project tools/SMTx.Build -- package win-x64 --test 0.0.1 artifacts/feed  # looks for updates in that folder
dotnet run --project tools/SMTx.Build -- package android-arm64  # one file for phones and tablets; android-x64 for emulators
dotnet run --project tools/SMTx.Build -- package browser        # a website; takes six minutes
dotnet run --project tools/SMTx.Build -- site 1.0.0             # downloads a published release's website, for GitHub Pages
dotnet run --project tools/SMTx.Build -- data             # rebuilds data/map.json
dotnet run --project tools/SMTx.Build -- data --update    # the same, from CCP's newest export

dotnet run -c Release --project tools/SMTx.MapCheck -- pictures Domain Stain  # draws regions without a window
dotnet run -c Release --project tools/SMTx.MapCheck -- background-pictures Stain   # the same, with an invented owner for every system
dotnet run -c Release --project tools/SMTx.MapCheck -- region-pictures Delve  # the same for single-region maps
dotnet run -c Release --project tools/SMTx.MapCheck -- speed                  # measures the map's speed in a window
dotnet run -c Release --project tools/SMTx.MapCheck -- fake-session <folder>  # creates fake EVE logs, to try live intel without EVE
```

To sign in to EVE without entering a client ID, put it in `.smtx/client-id.txt` in your home folder, or in the environment variable `SMTX_CLIENT_ID`, and rebuild. This is for the desktop: Android and the browser [need their own](docs/releasing.md#client-ids). Never put it in the repository.

The SDK version is in `global.json`. Visual Studio needs to be 2026: 2022 cannot load that SDK. The tests and tools also need the .NET 10 runtime. After changing a package version, run `dotnet restore SMTx.slnx` and
commit the changed `packages.lock.json` files: the build tool refuses to restore anything they do not list.

## Layout

| Path | Holds | May reference |
|---|---|---|
| `src/SMTx.Core` | Domain types, static map data, routing, intel parsing. No I/O, no UI | nothing |
| `src/SMTx.Eve` | ESI, SSO, zKillboard, EVE-Scout, EVE log files | Core |
| `src/SMTx.Map` | Map scene, layers, camera, hit testing, Skia drawing | Core, SkiaSharp |
| `src/SMTx.App` | Avalonia views, view models, settings, platform interfaces | Core, Eve, Map |
| `src/SMTx.Desktop` | Desktop entry point and Windows/macOS/Linux services | App |
| `src/SMTx.Android` | Android entry point and services. Needs the Android workload, and so does `SMTx.slnx` ([decision 0021](docs/decisions/0021-android-app.md)) | App |
| `src/SMTx.Browser` | Browser entry point, services and the page. Needs the workload `wasm-tools-net10` ([decision 0022](docs/decisions/0022-browser-app.md)) | App |
| `tools/SMTx.DataGen` | Builds the shipped map data from CCP's static data export and `data/authored` | Core |
| `tools/SMTx.Build` | Tests, map data and packages, run locally and by GitHub Actions | nothing |
| `tools/SMTx.MapCheck` | Draws and times the app's own map | App |
| `licences/` | A licence notice for everything in a package. `package` fails if one is missing | |
| `data/` | `map.json` (generated, committed), hand-kept data keyed by ID, and the locked export | |
| `tests/` | One test project per `src` project, and one each for DataGen and Build | |
| `experiments/` | Throwaway tests from phase 0, outside the solution. Nothing may use them | nothing |

## Rules that always apply

- **No global state.** SMT hangs off `EveManager.Instance`. Here, dependencies arrive through constructors.
- **Facts per character, choices shared.** Location, alliance, usable bridges and standings belong to a character; settings are shared by all characters unless [decision 0014](docs/decisions/0014-characters-by-their-own-facts.md) names an exception.
- **Identify systems by ID, never by name.** Names are for display and for parsing input.
- **Use EVE's words, in natural English.** Before writing any text, code comment or commit message, read what things in EVE are called ([terminology](.claude/rules/eve-terms.md)), how to write ([language](.claude/rules/language.md)) and which words the app uses ([glossary](.claude/rules/glossary.md)).
- **UTC everywhere** (`DateTimeOffset`, `TimeProvider`); convert to local time only when displaying.
- **One map renderer** for every platform. A second one is a decision for the user, not an implementation detail.
- **Finish slices.** A feature is done when it works end to end with real data and has tests. No mock data in the shipped UI.
- **Platform code stays behind an interface** in `SMTx.App`, implemented in the entry-point project.
- **Build steps live in `tools/SMTx.Build`**, never in workflow files, so that every build also works locally.
- **Log with `Trace`** (`TraceError`, `TraceWarning`, `TraceInformation`), in English. It ends up in the app log, which players post publicly: no character names, chat or tokens ([decision 0016](docs/decisions/0016-a-log-that-can-be-shared.md)).
- **Secrets:** never commit, log or print access tokens, refresh tokens or an SSO client secret.

## Reference code

Older code lives in sibling folders on the maintainer's machine. Read it; never edit it or add a reference to it.

- `../SMT`: the app being rebuilt. If it is missing, clone https://github.com/Slazanger/SMT outside this repo.
  Its working copy of `EVEData/EveAppConfig.cs` can hold a real client ID: do not quote that value.
- `../SMTx_old`, `../SMTAvalonia`: two earlier rebuild attempts. [Decision 0001](docs/decisions/0001-stack-and-approach.md) says what to take from them.

## Working here

- Port a feature with the `port-feature` skill; record a hard-to-reverse choice with `record-decision`.
- Update `docs/feature-parity.md` in the same change that finishes a feature.
- Look at a changed view with `look-at-ui`. Commit and push with `land-change`, and use `check-ubuntu` before pushing changes to the map or to how text fits: Ubuntu has a wider font.
- Several sessions often share this folder. Changes you did not make belong to another session: do not commit, change or discard them, and try out experimental edits in a copy outside the folder.
- Commit messages carry no `Co-Authored-By` lines or other AI attribution.
- The repo's `.gitignore` ignores any folder named `Log`, `Logs`, `Release` or `Debug`. Do not name source folders that.
