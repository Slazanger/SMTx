# 0021: The Android app is its own project, and signs in through an address that opens the app

Status: Proposed
Date: 2026-12-27

## Context

Android has no windows, ends apps without telling them, has no password store, and suspends an app that is behind the browser. So the app cannot start, save, keep tokens
([decision 0011](0011-sign-in.md)) or wait for the end of a sign-in the way a computer does. Building for it needs the Android workload of .NET, which has to be installed separately.

## Decision

- `src/SMTx.Android` is an entry point beside `src/SMTx.Desktop`, and in `SMTx.slnx` like everything else. Anyone who builds the solution needs the Android workload, and the Check workflow installs it. `SMTx.Desktop.slnf` is the same solution without the Android project, for everybody else and for `dotnet test`, which would otherwise look for a phone. The maintainer chose this on 27 December 2026.
- **EVE's page redirects to `eveauth-smtx://callback/`**, which Android opens with the app. The address has to be registered at developers.eveonline.com, for a separate application. Only a response with the secret of
  the pending sign-in is accepted.
- **Tokens are stored in files encrypted with a key from the Android Keystore.** The key cannot leave the phone, only the app can read the files, and they are not included in any backup. This is not the "encrypted file" that decision 0011 rejects, because the key
  is not stored next to it.
- The app saves whenever the player leaves it. On Android, the log does not warn that the app did not close normally.
- Android 9 and newer. One file for each kind of processor.
- The ID `io.github.slazanger.smtx` must never change: it is how a phone recognises an update.

## Alternatives

- **A port on the phone, as on computers.** Android may stop the app while the player is in the browser, and then nothing is listening on the port.
- **An `https` address that belongs to the app.** No other app could claim it, but we would need our own website with a file that names the signing key.
- **Keeping the project outside `SMTx.slnx`.** This is how it was at first. Nobody would need the workload for the desktop app, but the Android app did not show up in Visual Studio, and Check did not notice when a change broke it.

## Consequences

- Another app can claim the same address. The code it receives is useless without the one-time code that never leaves our app (PKCE), but the sign-in would fail.
- If Android ends the app while the player is in the browser, they have to sign in again.
- EVE allows one address for each application, so Android needs its own client ID ([decision 0011](0011-sign-in.md)). EVE accepts this one (tested as far as choosing a character on 27 December 2026). If EVE ever refuses it, the `https` address is the fallback.
- The Check workflow takes longer. Building the desktop packages does not need the workload, because it builds only the desktop project.
