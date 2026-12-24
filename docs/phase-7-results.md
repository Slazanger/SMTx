# Phase 7 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md), with Windows 11, and in Ubuntu 22.04 in WSL, which cannot open the app's windows. Nothing was published, and nothing ran on a Mac.

## What there is now

- **Packages**: `package <system>` makes an installer and a portable zip for Windows, an AppImage for Linux, and a `.pkg` and a zip for macOS, with checksums ([decision 0013](decisions/0013-velopack-and-github-releases.md)).
- **Updates**: the app looks at the start and once a day, and says so in a bar. It downloads and installs only after a click each, at once or when the player quits.
- **Signing**: from certificates in the environment. Without them the names say `-unsigned`.
- **Licences**: in every package and in the panel "About and licences". A package with a library that has no notice is refused.
- **Release workflow**: a version tag makes all packages and a draft release, which a person publishes. A tagged version without the client ID for EVE is refused.
- **One running copy**: starting SMTx again shows the window that is open already, also from the tray.
- **For the beta**: [how to install it, known limits and how to report a problem](../release-site/README.md), [how to make a release](releasing.md), and forms for reports.

## Tried on Windows

With the real installer, in a folder of its own, with settings of its own and updates from a folder on the disk.

| Step | Result |
|---|---|
| Build a package | 8 to 9 s. Setup 58 MB, zip and update 51 MB each |
| Install 0.0.1 | 3.4 s, 169 MB on the disk, no administrator. Shortcuts on the desktop and in the start menu |
| Start it, with 0.0.2 to be had | The bar offers it. Nothing was downloaded until the click |
| Download, then "Install and restart now" | 2.6 s until the window of 0.0.2, with the same settings folder |
| Setup of 0.0.3 over 0.0.2 | Works |
| Download 0.0.4, "Install when I quit", change a setting, quit | 0.0.4 is installed and not started. The change is saved |
| Remove it | Folder, shortcuts and entry in Windows' list are gone. The settings stay, byte for byte |
| Start a second copy, the first one hidden in the tray | The second ends after 94 ms, the first is in front |

The maintainer's own settings were the same bytes before and after.

**A fault found on the way:** the updater of Velopack 1.2.161 is told to wait for the app to end, but its wait failed at once ("Access is denied"), and it goes on to end whatever still runs. The app used to start it before saving. Now
everything is saved first and the installer comes last.

A second fault: `vpk` refuses versions below 0.0.1, and builds without a tag were called `0.0.0-dev`. They are `0.0.1-dev` now, which is still below every release.

## Tried on Linux

- The AppImage is made on Windows (13 to 14 s, 50 MB). In WSL it starts, both with FUSE and with `--appimage-extract-and-run`, until it needs a screen.
- Its updater replaced an AppImage of 0.0.1 by 0.0.4, the same bytes as the new package. That was started by hand, not by a click in the app.

## Signing

A stand-in for the signing program was called for 45 files, among them the app and the setup. `signtool` got its parameters, and the setting for Azure was read. None of them was shown, but `signtool` may repeat one when it complains
about it. No file was really signed.

## Tests

765 on Windows, with 5 skipped that belong to other systems or need a tray; 765 on Linux in WSL, with 6 skipped. The format check is clean.

## Not checked

- **macOS**: packages, installer, updates, signing and notarisation. They need a Mac or a run of the Package workflow.
- **The Release workflow**, and with it GitHub's part of updates: only made-up answers were read, because the public repository does not exist yet. The same goes for the token that lets the workflow write there.
- **Signing with real certificates.** `release --check` was only tried with test files, which it refused, as it should.
- **Linux on a real desktop**: the window, the menu entry and an update by a click.
- **The warnings of Windows and macOS** for unsigned files, which only appear for files from the internet.
- **Staying signed in across an update.** Sign-ins are in the credential store, which the installer does not touch, but nobody has signed in with a real character yet.
- **Two packages at a time** on one computer do not work: `vpk` uses one temporary folder. On GitHub each has a computer of its own.

## Licences: what is still open

- **Avalonia** ships no notices for the code of others inside it. Its repository may have some (`NOTICE.md`), which was not fetched.
- **The updater that Velopack adds** (`Update.exe`) has code of others too, and Velopack lists none for it.
- **The AppImage runtime** contains libfuse, which is under the LGPL. The notice names it with links. Whether that is enough for a program that contains it, the project does not say.

## Questions

1. The releases get a public repository of their own. Is `Slazanger/SMTx-releases` the right name? Until it exists no installed copy can find updates.
2. Begin the beta unsigned, or get certificates first? [What there is and what it costs](releasing.md#what-there-is-to-get).
3. Add the secret `SMTX_CLIENT_ID` on GitHub?
4. The app says "free and open source", and tells EVE's servers and others `https://github.com/Slazanger/SMTx` as its address. While the code is private nobody can open either. Change them, or will the code be public by then?
5. Is [decision 0013](decisions/0013-velopack-and-github-releases.md) accepted? The package ID `Slazanger.SMTx` can never change once somebody has installed it.
6. The setup puts a shortcut on the desktop as well as in the start menu. Keep it?
