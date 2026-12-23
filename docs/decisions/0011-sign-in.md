# 0011: Players enter a client ID, and tokens stay in the system's credential store

Status: Proposed
Date: 2026-12-23

## Context

Signing in at EVE needs the client ID of an application that is registered with CCP. It is not a secret, but anyone can use it to appear as this app. The maintainer decided on 23 December 2026
that it stays out of the source. Refresh tokens are secret: with one, anybody can read a character's place. SMT keeps them in plain XML.

## Decision

- The client ID is a setting. The Characters panel asks for it, and shows the callback address `http://localhost:8763/callback/`.
- Sign-in uses PKCE in the player's own browser. The app never sees a password and has no client secret.
- Refresh tokens are kept by Windows Credential Manager, the macOS keychain, or the Secret Service of Linux through `secret-tool`. Each is reached directly, without a package.
- Without such a store, a sign-in lasts until the app closes, and the app says so. It never writes tokens to a file.
- A token belongs to the client ID it was made with. Another client ID means signing in again.

## Alternatives

- **The client ID in the source.** Sign-in would work with one click for everybody. Other builds could use it too, and their mistakes would count against this app.
- **The client ID added while a release is built**, from a secret of the build. One click for players of the releases, nothing in the source. This fits well in phase 7.
- **An encrypted file** where there is no store. The key would have to lie beside it.

## Consequences

- Until releases carry a client ID, each player has to register an application first. That is too much to ask of most players, so **decide on the second alternative before phase 7**.
- Linux players without `secret-tool` sign in at every start.
