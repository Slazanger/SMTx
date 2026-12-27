# 0021: The Android app is a project of its own, and signs in through an address of the app

Status: Proposed
Date: 2026-12-27

## Context

Android has no windows, ends apps without telling them, has no store for passwords, and stops an app that is behind the browser. So it cannot start, save, keep tokens
([decision 0011](0011-sign-in.md)) or wait for the end of a sign-in the way a computer does. Building for it needs the Android workload of .NET, which has to be installed separately.

## Decision

- `src/SMTx.Android` is an entry point beside `src/SMTx.Desktop`, and in `SMTx.slnx` like everything else. Whoever builds the solution needs the Android workload, and the Check workflow installs it. `SMTx.Desktop.slnf` is the same solution without it, for everybody else and for `dotnet test`, which would look for a phone. The maintainer chose this on 27 December 2026.
- **EVE's page comes back to `eveauth-smtx://callback/`**, which Android opens with the app. It has to be registered at developers.eveonline.com, for an application of its own. Only an answer with the secret of the
  sign-in that waits is taken.
- **Tokens are files that are locked with a key from the Android Keystore.** The key cannot leave the phone, only the app can read the files, and they are in no backup. This is not the "encrypted file" that decision 0011 rejects, because the key
  does not lie beside it.
- The app saves whenever the player leaves it. The log does not warn about a missing end there.
- Android 9 and newer. One file for each kind of processor.
- The ID `io.github.slazanger.smtx` stays for ever: it is how a phone knows an update.

## Alternatives

- **A port on the phone, as on computers.** Android may stop the app while the player is in the browser, and then nobody answers.
- **An `https` address that belongs to the app.** No other app could claim it, but it needs a website of ours with a file that names the signing key.
- **The project outside `SMTx.slnx`.** It was like that at first. Nobody would need the workload for the desktop app, but the app for Android was not to be seen in Visual Studio, and Check did not notice when a change broke it.

## Consequences

- Another app can claim the same address. It gets a code that is worth nothing without the one-time code that never leaves ours (PKCE), but the sign-in would fail.
- If Android ends the app while the player is in the browser, they have to sign in again.
- EVE takes one address for each application, so Android needs its own client ID ([decision 0011](0011-sign-in.md)). EVE accepts this one (tried up to the choice of a character on 27 December 2026). If it ever refuses, the `https` address is the way.
- The Check workflow takes longer. Making packages for computers does not need the workload, because it builds only the desktop project.
