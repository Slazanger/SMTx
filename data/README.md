# Map data

`map.json` ships with the app. Do not edit it: build it with `dotnet run --project tools/SMTx.Build -- data`.
It combines the two sources below ([decision 0007](../docs/decisions/0007-map-data-file.md)).

- `sde.lock.json`: the release of CCP's static data export in use, with a SHA-256 for each table. CCP only keeps the newest two releases, so
  an older one can only be used for a rebuild where it is still in `artifacts/sde`. `data --update` moves to the newest one.
- `authored/`: data that is missing from the export. Each row starts with an ID; the name beside it is only for the reader. An unknown ID stops the build, and a changed
  name is reported. Text cannot contain commas.

`map.json` also holds the factions, the NPC stations, the maps of the two warzones, and the position of each stargate, which is used to tell a kill at a gate from one elsewhere. The app assembles station names from their
parts, as EVE does. `ships.json` holds the names, classes and overview icons of ships, for reading intel and
showing kills. It also lists which weapons are smartbombs, and what else can be destroyed, such as structures and fighters. `implants.json` holds the names and slots of implants, for the clones of the player's characters. Both are built by the same command from the same export.

Names are included in every language of the export (`en`, `de`, `es`, `fr`, `ja`, `ko`, `ru`, `zh`). `map.json` only holds names that differ from the English ones. The build stops if CCP drops
or adds a language.

| File | Holds | From |
|---|---|---|
| `ice-belts.csv`, `jove-observatories.csv`, `jove-gates.csv` | Systems with that feature | SMT `8eebc98` |
| `invasion.csv` | EDENCOM and Triglavian systems outside Pochven | SMT `8eebc98` |
| `points-of-interest.csv` | Trade hubs, monuments and landmarks | SMT `8eebc98`, with spelling corrected. Translations: SMTx, not checked by native speakers |
| `hidden-regions.csv` | Regions in the export that players cannot enter | SMTx |
| `region-factions.csv` | The faction of each region for which the export has none or the wrong one | SMT `8eebc98` and the owners of the NPC stations in the region |
| `ship-nicknames.csv` | What players call ships in chat | SMTx |
| `overview-icons-of-groups.csv`, `overview-icons-of-types.csv` | The overview icons of ships, structures and fighters, for whole groups and for the types that differ from their group. The icons are in `src/SMTx.App/Assets/Overview` | The tables `bracketsByCategory`, `bracketsByGroup` and `bracketsByType` of the EVE client, read on 30 December 2026 |
| `station-places.csv` | Planets and moons that have stations and a name of their own, by the ID of the planet or moon | The tables `mapPlanets` and `mapMoons` of the export `20261217T111834Z`, which are too large to download just for this |
| `station-services.csv` | The station services to show, in this order. The export also has some that do not exist in the game | SMTx |
| `frontlines.csv` | The positions of the two warzones' systems on the map of their war, the corners of their areas, and the nearby systems, which have no area | `https://www.eveonline.com/staticdata/warzone/amarr-minmatar.json` and `caldari-gallente.json`, read on 30 December 2026. All numbers are divided by 100, and corners that almost touch are joined |
| `layout-corrections.csv` | Systems to move in the schematic layout, in the units used by `map.json` | SMTx. Empty so far |
