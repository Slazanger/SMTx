# 0011: The client ID is added by the build, and tokens stay in the system's credential store

Status: Proposed
Date: 2026-12-23, changed on 2026-12-24 and 2026-12-27

## Context

Signing in through EVE needs the client ID of an application that is registered with CCP. It is not a secret, but anyone can use it to impersonate this app. The maintainer decided on 23 December 2026
that it stays out of the source, and on 24 December that it is compiled into the app. Refresh tokens are secret: anyone who has one can read a character's location. SMT keeps them in plain XML.

## Decision

- The build compiles the client ID into `SMTx.Desktop`. It reads the ID from the environment variable `SMTX_CLIENT_ID`, or otherwise from `.smtx/client-id.txt` in the home folder of whoever builds.
  The Package workflow gets it from a GitHub secret with the same name as the variable. It never appears in the repository or in build output.
- **Each app has its own ID** (27 December 2026), because EVE allows only one callback address per application: `SMTX_CLIENT_ID_DESKTOP`, `SMTX_CLIENT_ID_ANDROID` and `SMTX_CLIENT_ID_BROWSER`, or files such as
  `.smtx/client-id.browser.txt`. The names above still work for the desktop app.
- A build without a client ID also works. Its Characters window asks the player for a client ID, and shows the callback address `http://localhost:8763/callback/`.
- The app does not hide or scramble the ID. That would protect nothing: the ID is in the address of EVE's sign-in page, where every player can read it.
- Sign-in uses PKCE in the player's own browser. The app never sees a password and has no client secret.
- Refresh tokens are kept by Windows Credential Manager, the macOS keychain, or the Linux Secret Service through `secret-tool`. Each is reached directly, without a package.
- Without such a store, a sign-in lasts until the app closes, and the app says so. It never writes tokens to a file.
- A token belongs to the client ID it was made with. Changing the client ID means signing in again.

## Alternatives

- **The client ID in the source.** Sign-in would work with one click for everybody. Other builds could use it too, and their mistakes would count against this app.
- **Every player enters a client ID.** This was the first decision. Everyone would have to register an application with EVE, which is too much to ask of most players.
- **A server of our own that signs players in.** The only way to keep a real secret. It would have to be run and paid for, and would see every player's tokens.
- **An encrypted file** where there is no credential store. The key would have to be stored beside it.

## Consequences

- Anyone who has the app can find its client ID. With it they can show EVE's sign-in page under our name, and their mistakes would count against us. They cannot read anyone's data: a player still
  has to give consent on EVE's page, and the response goes only to the callback address on that player's own computer.
- If it is misused, register a new application with EVE and publish a new release. Everyone then has to sign in again.
- There must never be a client *secret* in the app. Anything compiled into it can be read.
- Linux players without `secret-tool` have to sign in every time the app starts.
