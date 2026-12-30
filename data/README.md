# Map data

`map.json` ships with the app. Do not edit it: build it with `dotnet run --project tools/SMTx.Build -- data`.
It combines the two sources below ([decision 0007](../docs/decisions/0007-map-data-file.md)).

- `sde.lock.json`: the release of CCP's static data export in use, with a SHA-256 for each table. CCP keeps only the newest two releases, so
  an older one can be rebuilt only where it is still in `artifacts/sde`. `data --update` moves to the newest one.
- `authored/`: what the export does not have. Each row starts with an ID; the name beside it is for the reader. An unknown ID stops the build, and a changed
  name is reported. Texts cannot contain commas.

`map.json` also holds the position of each stargate, to tell a kill at a gate from one elsewhere, the factions, the NPC stations, and the maps of the two warzones. The app puts the names of stations together from their
parts, as EVE does. `ships.json` holds the names, classes and overview icons of ships, for reading intel and
showing kills, which weapons are smartbombs, and what else can be destroyed, such as structures and fighters. `implants.json` holds the names and slots of implants, for the clones of the player's characters. Both are built by the same command from the same export.

Names are in every language of the export (`en`, `de`, `es`, `fr`, `ja`, `ko`, `ru`, `zh`). `map.json` holds only the ones that differ from English. The build stops if CCP drops
a language or adds one.

| File | Holds | From |
|---|---|---|
| `ice-belts.csv`, `jove-observatories.csv`, `jove-gates.csv` | Systems with that feature | SMT `8eebc98` |
| `invasion.csv` | EDENCOM and Triglavian systems outside Pochven | SMT `8eebc98` |
| `points-of-interest.csv` | Trade hubs, monuments and landmarks | SMT `8eebc98`, with spelling corrected. Translations: SMTx, not checked by native speakers |
| `hidden-regions.csv` | Regions in the export that players cannot enter | SMTx |
| `region-factions.csv` | The faction of a region where the export has none or the wrong one | SMT `8eebc98` and the owners of the NPC stations there |
| `ship-nicknames.csv` | What players call ships in chat | SMTx |
| `overview-icons-of-groups.csv`, `overview-icons-of-types.csv` | The icon that ships, structures and fighters have in the overview, for a whole group, and for the types that differ from theirs. The icons are in `src/SMTx.App/Assets/Overview` | The tables `bracketsByCategory`, `bracketsByGroup` and `bracketsByType` of the EVE client, read on 30 December 2026 |
| `station-places.csv` | Planets and moons with stations and a name of their own, by the ID of the planet or moon | The tables `mapPlanets` and `mapMoons` of the export `20261217T111834Z`, which are too large to download for these |
| `station-services.csv` | The services of stations to show, in this order. The export also has some that the game does not | SMTx |
| `frontlines.csv` | Where the systems of the two warzones are on the map of their war, the corners of their areas, and the systems near them, which have no area | `https://www.eveonline.com/staticdata/warzone/amarr-minmatar.json` and `caldari-gallente.json`, read on 30 December 2026. All numbers are divided by 100, and corners that almost touch are joined |
| `layout-corrections.csv` | Systems to move in the schematic layout, in the units of `map.json` | SMTx. Empty so far |
