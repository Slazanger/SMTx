# 0013: Velopack makes the installers and updates, and GitHub Releases is where the app finds them

Status: Accepted, partly changed by [0023](0023-everything-in-one-public-repository.md)
Date: 2026-12-24

## Context

Phase 7 needs installers for three systems, and updates that a player can take with a click. [Decision 0005](0005-builds.md) assumed [Velopack](https://docs.velopack.io) and asked to confirm it now.
SMT has a Windows installer only, and its update check opens a web page.

What its documentation says, read on 24 December 2026:

- Version 1.2.161 is the newest stable one, from 29 September 2026. The library in the app has no dependencies on .NET 10. Library and tool are under the MIT licence.
- [Packages for Windows and Linux can be made on any system, those for macOS only on a Mac](https://docs.velopack.io/packaging/cross-compiling). On Linux the tool needs `mksquashfs`; on Windows it brings its own.
- On Windows it [installs for one user without asking for an administrator, into `%LocalAppData%\<package ID>`](https://docs.velopack.io/packaging/operating-systems/windows).
  [Removing the app deletes that whole folder](https://docs.velopack.io/integrating/uninstalling).
- [An app can read public GitHub releases without a token](https://docs.velopack.io/integrating/update-sources), up to 60 requests an hour from one address. Private ones need a token.
- [Each system and processor needs a channel of its own](https://docs.velopack.io/packaging/channels).

## Decision

- **Velopack**, in the app and as the tool `vpk`, whose version is fixed in `.config/dotnet-tools.json`. Windows gets an installer and a portable zip, macOS a `.pkg` and a zip, Linux an AppImage.
- **The package ID is `Slazanger.SMTx`** and never changes. Not `SMTx`: an earlier rebuild kept a file in `%LocalAppData%\SMTx`, which installing or removing the app could have deleted.
- **Settings stay outside the app**, in `%AppData%\SMTx`, `~/Library/Application Support/SMTx` or `~/.config/SMTx`, and sign-ins in the credential store. Updates and removal leave both alone.
- **GitHub Releases is the source of updates**, read without a token. There is never one in the app.
- **The releases are in a public repository of their own**, `Slazanger/SMTx-releases` (the maintainer chose this and the name on 24 December 2026). The code stays in this private one. Install guide and problem
  reports are there too, because players cannot open anything here.
- **Channels are the names of the systems** (`win-x64`, `linux-x64`, `osx-x64`, `osx-arm64`). Versions for testing are GitHub pre-releases, with a `-` in their number. They are offered to those who run one, or who ask for them.
- **The app only tells.** It looks at the start and once a day, unless turned off. It downloads and installs only after a click each, and never installs by itself at the next start.
- **Whole packages, no differences** between versions. That needs the previous release at build time and can come later without changing the app.
- Velopack is reached through `IUpdater`, so only `SMTx.Desktop` knows it.

## Alternatives

- **Releases in this repository.** One place and no extra token, but all of it would have to be public.
- **MSIX and the Microsoft Store.** Microsoft signs for free there, but it is Windows only, and SMT's players are used to a download.
- **A tool for each system** (WiX or Inno Setup, `create-dmg`, `appimagetool`, Flatpak). Three tools to learn, and no updates.
- **Only telling, as SMT does.** No library needed, but every update is a manual download, and many players would stay on old versions.
- **Our own server for updates.** Costs money and has to be kept running.

## Consequences

- The public repository must exist for ever under a name that still leads to it: installed copies ask there. The workflow needs a token that can write to it, which runs out and has to be renewed.
- An installed app can only be updated by packages with the same ID. Leaving Velopack later would take one last update that installs something else.
- An update is as trustworthy as the GitHub account that publishes it. The checksum in the list of versions protects against damage, not against somebody who can publish. Two-factor sign-in there matters.
- The updater cannot be trusted to wait for the app: version 1.2.161 did not, and ends an app that still runs. So the app saves everything first and starts it last.
- Players without an installed copy, such as developers, get a link to the releases instead.
- Reconsider if Velopack is no longer looked after, or if players want packages of their Linux distribution.
