# 0011: The client ID is added by the build, and tokens stay in the system's credential store

Status: Proposed
Date: 2026-12-23, changed on 2026-12-24 and 2026-12-27

## Context

Signing in at EVE needs the client ID of an application that is registered with CCP. It is not a secret, but anyone can use it to appear as this app. The maintainer decided on 23 December 2026
that it stays out of the source, and on 24 December that it is compiled into the app. Refresh tokens are secret: with one, anybody can read a character's place. SMT keeps them in plain XML.

## Decision

- The build compiles the client ID into `SMTx.Desktop`. It takes it from the environment variable `SMTX_CLIENT_ID`, or else from `.smtx/client-id.txt` in the home folder of whoever builds.
  The Package workflow gets it from a GitHub secret with the name of the variable. It is never in the repository or in the output of a build.
- **Each app has an ID of its own** (27 December 2026), because EVE takes only one callback address for an application: `SMTX_CLIENT_ID_DESKTOP`, `SMTX_CLIENT_ID_ANDROID` and `SMTX_CLIENT_ID_BROWSER`, or files such as
  `.smtx/client-id.browser.txt`. The names above still work for the desktop.
- A build without one works too. Its Characters window asks the player for a client ID, and shows the callback address `http://localhost:8763/callback/`.
- The app does not hide or scramble the ID. That would protect nothing: EVE's sign-in page has it in its address, where every player can read it.
- Sign-in uses PKCE in the player's own browser. The app never sees a password and has no client secret.
- Refresh tokens are kept by Windows Credential Manager, the macOS keychain, or the Secret Service of Linux through `secret-tool`. Each is reached directly, without a package.
- Without such a store, a sign-in lasts until the app closes, and the app says so. It never writes tokens to a file.
- A token belongs to the client ID it was made with. Another client ID means signing in again.

## Alternatives

- **The client ID in the source.** Sign-in would work with one click for everybody. Other builds could use it too, and their mistakes would count against this app.
- **Every player enters a client ID.** This was the first decision. Each would have to register an application at EVE, which is too much to ask of most.
- **A server of our own that signs players in.** The only way to keep a real secret. It would have to be run and paid for, and would see every player's tokens.
- **An encrypted file** where there is no store. The key would have to lie beside it.

## Consequences

- Whoever has the app can find its client ID. With it they can show EVE's sign-in page under our name, and their mistakes would count against us. They cannot read anybody's data: a player still
  has to agree on EVE's page, and the answer goes only to the callback address on that player's own computer.
- If it is misused, make a new application at EVE and a new release. Everybody then has to sign in again.
- There must never be a client *secret* in the app. Anything compiled in can be read.
- Linux players without `secret-tool` sign in at every start.
