# SMTx

A cross-platform rebuild of [SMT](https://github.com/Slazanger/SMT), Slazanger's Eve Map Tool: a live map and
intel companion for EVE Online. SMT is a Windows-only WPF app. SMTx keeps its ideas and features, not its structure.

- [docs/PLAN.md](docs/PLAN.md): architecture, phases, open questions. Read it before starting a phase.
- [docs/feature-parity.md](docs/feature-parity.md): every SMT feature and its status here.
- [docs/legacy-notes.md](docs/legacy-notes.md): SMT behaviour that is easy to get wrong, and SMT bugs not to copy.
- [docs/decisions/](docs/decisions/): why things are the way they are.

## Status

Planning. There is no solution yet; phase 0 in the plan creates it. Until then the commands below do not work.

## Commands

```
dotnet build SMTx.slnx
dotnet test SMTx.slnx
dotnet run --project src/SMTx.Desktop
```

## Layout (planned)

| Path | Holds | May reference |
|---|---|---|
| `src/SMTx.Core` | Domain types, static map data, routing, intel parsing. No I/O, no UI | nothing |
| `src/SMTx.Eve` | ESI, SSO, zKillboard, EVE-Scout, EVE log files | Core |
| `src/SMTx.Map` | Map scene, layers, camera, hit testing, Skia drawing | Core, SkiaSharp |
| `src/SMTx.App` | Avalonia views, view models, settings, platform interfaces | Core, Eve, Map |
| `src/SMTx.Desktop` | Desktop entry point and Windows/macOS/Linux services | App |
| `tools/SMTx.DataGen` | Builds the shipped map data from CCP's static data export and `data/authored` | Core |
| `tools/SMTx.Build` | Tests, map data and packages, run locally and by GitHub Actions | nothing |
| `data/` | Hand-kept data keyed by ID, and the locked export build | |
| `tests/` | One test project per `src` project | |

## Rules that always apply

- **No global state.** SMT hangs off `EveManager.Instance`. Here, dependencies arrive through constructors.
- **Identify systems by ID, never by name.** Names are for display and for parsing input.
- **UTC everywhere** (`DateTimeOffset`, `TimeProvider`); convert to local time only when displaying.
- **One map renderer** for every platform. A second one is a decision for the user, not an implementation detail.
- **Finish slices.** A feature is done when it works end to end with real data and has tests. No mock data in the shipped UI.
- **Platform code stays behind an interface** in `SMTx.App`, implemented in the entry-point project.
- **Build steps live in `tools/SMTx.Build`**, never in workflow files, so that every build also works locally.
- **Secrets:** never commit, log or print access tokens, refresh tokens or an SSO client secret.

## Reference code

Older code lives in sibling folders on the maintainer's machine. Read it; never edit it or add a reference to it.

- `../SMT`: the app being rebuilt. If it is missing, clone https://github.com/Slazanger/SMT outside this repo.
  Its working copy of `EVEData/EveAppConfig.cs` can hold a real client ID: do not quote that value.
- `../SMTx_old`, `../SMTAvalonia`: two earlier rebuild attempts. [Decision 0001](docs/decisions/0001-stack-and-approach.md) says what to take from them.

## Working here

- Port a feature with the `port-feature` skill; record a hard-to-reverse choice with `record-decision`.
- Update `docs/feature-parity.md` in the same change that finishes a feature.
- Commit messages carry no `Co-Authored-By` lines or other AI attribution.
- The repo's `.gitignore` ignores any folder named `Log`, `Logs`, `Release` or `Debug`. Do not name source folders that.
