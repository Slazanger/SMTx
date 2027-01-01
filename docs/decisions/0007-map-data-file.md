# 0007: The map data is one JSON file, kept in the repo

Status: Accepted
Date: 2026-12-23

## Context

[Decision 0002](0002-data-sources.md) says that `SMTx.DataGen` turns CCP's export and our own lists into one file, and that `data/sde.lock.json` fixes the export
used. It assumed that the locked export could always be downloaded again. That is not the case:

- CCP [keeps only the newest two releases](https://developers.eveonline.com/docs/services/static-data/). On 23 December 2026 those were one day apart.
- Build numbers are not unique. The release name, such as `20261217T111834Z`, identifies an export.
- The version CCP gives for each table is not the SHA-256 of its content, so it cannot be used to check a download.

## Decision

- **The generated file, `data/map.json`, is committed.** Every checkout can build, test and package the app without the network. It is built into `SMTx.App`.
- **It is JSON with one record on each line** and a format number. An app refuses a format it does not know. The number goes up when an older app would misread the
  file.
- **`data/sde.lock.json` holds the release and our own SHA-256 of each table.** `data` rebuilds from that release while CCP or the local cache still has it.
  `data --update` moves to the newest one.
- Names are in all eight languages of the export. Names that are the same as in English are left out.
- The file holds CCP's exact 3D positions in metres, and the 2D positions divided by 1e15 with Y pointing down.

## Alternatives

- **Commit only the lock file.** A fresh checkout would stop building as soon as CCP had published two newer exports.
- **Commit CCP's tables too.** Always reproducible, but every update would add 10 MB of text.
- **SQLite or a binary format.** Smaller and quicker to read, but git cannot show what changed, and SQLite needs a native library on every platform.
  Reading the JSON takes about 0.1 seconds, away from the UI thread.

## Consequences

- The file is 1.6 MB. After an update, git shows which systems changed, so it can be reviewed.
- Anyone without the cached export cannot repeat an old build of the file exactly. They can only move to a newer export.
- Reconsider if reading it is too slow on phones or in the browser.
