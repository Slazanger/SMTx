# Phase 7 results

Measured on 24 December 2026 on the computer of [phase 1](phase-1-results.md), with Windows 11, and in Ubuntu 22.04 in WSL, which cannot open the app's windows. Nothing was published, and nothing ran on a Mac.

## What there is now

- **Packages**: `package <system>` makes an installer and a portable zip for Windows, an AppImage for Linux, and a `.pkg` and a zip for macOS, with checksums ([decision 0013](decisions/0013-velopack-and-github-releases.md)).
- **Updates**: the app checks at startup and once a day, and shows a bar if there is a new version. Downloading and installing each need a click, and installing happens right away or when the player quits.
- **Signing**: uses certificates from the environment. Without them, the file names include `-unsigned`.
- **Licences**: in every package and in the options, under "Licences". Packaging fails if a library has no notice.
- **Release workflow**: a version tag makes all packages and a draft release, which a person publishes. The workflow fails for a tagged version without the client ID for EVE.
- **One running copy**: starting SMTx again shows the window that is already open, even if it is hidden in the tray.
- **For the beta**: [how to install it, known limits and how to report a problem](installing.md), [how to make a release](releasing.md), and report forms.

## Tried on Windows

With the real installer, in a separate folder, with separate settings and updates from a local folder.

| Step | Result |
|---|---|
| Build a package | 8 to 9 s. Setup 58 MB, zip and update 51 MB each |
| Install 0.0.1 | 3.4 s, 169 MB on disk, no administrator rights needed. Shortcuts on the desktop and in the start menu |
| Start it, with 0.0.2 available | The bar offers it. Nothing was downloaded until the click |
| Download, then "Install and restart now" | 2.6 s until the 0.0.2 window appears, with the same settings folder |
| Run the 0.0.3 setup over 0.0.2 | Works |
| Download 0.0.4, "Install when I quit", change a setting, quit | 0.0.4 is installed and not started. The change is saved |
| Uninstall it | The folder, shortcuts and entry in Windows' app list are gone. The settings are kept, byte for byte |
| Start a second copy while the first is hidden in the tray | The second exits after 94 ms, and the first comes to the front |

The maintainer's own settings were byte-for-byte identical before and after.

**A fault found on the way:** the updater of Velopack 1.2.161 is told to wait for the app to end, but its wait failed immediately ("Access is denied"), and it then closes whatever is still running. The app used to start it before saving. Now
everything is saved first and the installer starts last.

A second fault: `vpk` refuses versions below 0.0.1, and builds without a tag were called `0.0.0-dev`. They are now `0.0.1-dev`, which is still lower than every release.

## Tried on Linux

- The AppImage is built on Windows (13 to 14 s, 50 MB). In WSL it starts, both with FUSE and with `--appimage-extract-and-run`, until it needs a screen.
- Its updater replaced a 0.0.1 AppImage with 0.0.4, byte-for-byte identical to the new package. The updater was started by hand, not by a click in the app.

## Signing

A stand-in for the signing program was called for 45 files, among them the app and the setup. `signtool` got its parameters, and the setting for Azure was read. None of these values were displayed, but `signtool` may repeat one in an error
message about it. No file was actually signed.

## Tests

765 on Windows, with 5 skipped because they are for other operating systems or need a tray; 765 on Linux in WSL, with 6 skipped. The format check is clean.

## Not checked

- **macOS**: packages, installer, updates, signing and notarisation. They need a Mac or a run of the Package workflow.
- **The Release workflow**, and with it the GitHub side of updates: only made-up answers were read, because there is no published release yet. On 28 December 2026 it made all four packages on GitHub, but not the draft.
- **Signing with real certificates.** `release --check` was only tried with test files, which it refused, as it should.
- **Linux on a real desktop**: the window, the menu entry and updating with a click.
- **The Windows and macOS warnings** for unsigned files, which only appear for files from the internet.
- **Staying signed in across an update.** Sign-ins are in the credential store, which the installer does not touch, but nobody has signed in with a real character yet.
- **Building two packages at once** on one computer does not work: `vpk` uses a single temporary folder. On GitHub, each package is built on its own machine.

## Licences: what is still open

- **The updater that Velopack adds** (`Update.exe`) also contains third-party code, and Velopack does not list any for it.
- **The AppImage runtime** contains libfuse, which is under the LGPL. The notice names it and includes links. The project does not say whether that is enough for a program that contains it.

The code and the releases have been in one public repository since 28 December 2026 ([decision 0023](decisions/0023-everything-in-one-public-repository.md)).

The beta starts without signatures (decided on 24 December 2026). For later: [which certificates are available and what they cost](releasing.md#available-certificates).

The setup will continue to put a shortcut on the desktop as well as in the start menu (decided on 24 December 2026).

## Questions

1. Add the secret `SMTX_CLIENT_ID` on GitHub?
