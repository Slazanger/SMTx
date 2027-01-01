# 0013: Velopack makes the installers and updates, and the app finds them on GitHub Releases

Status: Accepted, partly changed by [0023](0023-everything-in-one-public-repository.md)
Date: 2026-12-24

## Context

Phase 7 needs installers for three systems, and updates that a player can install with a click. [Decision 0005](0005-builds.md) assumed [Velopack](https://docs.velopack.io) and said to confirm that choice now.
SMT only has a Windows installer, and its update check opens a web page.

According to Velopack's documentation, as read on 24 December 2026:

- Version 1.2.161, from 29 September 2026, is the latest stable version. The library in the app has no dependencies on .NET 10. Both the library and the tool are under the MIT licence.
- [Packages for Windows and Linux can be made on any system, but those for macOS only on a Mac](https://docs.velopack.io/packaging/cross-compiling). On Linux the tool needs `mksquashfs`; on Windows it brings its own.
- On Windows it [installs for one user without asking for an administrator, into `%LocalAppData%\<package ID>`](https://docs.velopack.io/packaging/operating-systems/windows).
  [Removing the app deletes that whole folder](https://docs.velopack.io/integrating/uninstalling).
- [An app can read public GitHub releases without a token](https://docs.velopack.io/integrating/update-sources), up to 60 requests an hour from one address. Private ones need a token.
- [Each combination of system and processor needs its own channel](https://docs.velopack.io/packaging/channels).

## Decision

- **Velopack** is used both in the app and as the tool `vpk`, whose version is fixed in `.config/dotnet-tools.json`. Windows gets an installer and a portable zip, macOS a `.pkg` and a zip, Linux an AppImage.
- **The package ID is `Slazanger.SMTx`** and never changes. It is not `SMTx`, because an earlier rebuild kept a file in `%LocalAppData%\SMTx`, which installing or removing the app could have deleted.
- **Settings stay outside the app**, in `%AppData%\SMTx`, `~/Library/Application Support/SMTx` or `~/.config/SMTx`, and sign-ins in the credential store. Updating or removing the app leaves both alone.
- **GitHub Releases is the source of updates**, read without a token. The app never contains one.
- **The releases are in their own public repository**, `Slazanger/SMTx-releases` (the maintainer chose this and the name on 24 December 2026). The code stays in this private one. The install guide and problem
  reports are there too, because players cannot access anything here.
- **Channels are named after the systems** (`win-x64`, `linux-x64`, `osx-x64`, `osx-arm64`). Test versions are GitHub pre-releases, with a `-` in their version number. They are offered to players who already run one or who ask for them.
- **The app only announces updates.** It checks when it starts and once a day, unless this is turned off. Downloading and installing each need a click, and it never installs an update on its own at the next start.
- **Full packages, not delta updates.** Delta updates need the previous release at build time, and can be added later without changing the app.
- Velopack is used through `IUpdater`, so only `SMTx.Desktop` knows about it.

## Alternatives

- **Releases in this repository.** Everything in one place and no extra token, but the whole repository would have to be public.
- **MSIX and the Microsoft Store.** Microsoft signs packages there for free, but it is Windows only, and SMT players are used to downloading a file.
- **A tool for each system** (WiX or Inno Setup, `create-dmg`, `appimagetool`, Flatpak). Three tools to learn, and no updates.
- **Only announcing new versions, as SMT does.** No library needed, but every update is a manual download, and many players would stay on old versions.
- **Our own update server.** It costs money and has to be kept running.

## Consequences

- The public repository must exist forever, under a name that still leads to it, because installed copies look there. The workflow needs a token that can write to it, which expires and has to be renewed.
- An installed app can only be updated by packages with the same ID. Moving away from Velopack later would take one last update that installs something else.
- An update is as trustworthy as the GitHub account that publishes it. The checksum in the list of versions protects against corruption, not against someone who can publish. That makes two-factor sign-in on that account important.
- The updater cannot be trusted to wait for the app: version 1.2.161 did not, and closes an app that is still running. So the app saves everything first and starts the updater last.
- Players without an installed copy, such as developers, get a link to the releases instead.
- Reconsider if Velopack is no longer maintained, or if players want packages for their Linux distribution.
