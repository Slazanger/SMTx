# 0024: The Android app is given out on GitHub, signed with a key of our own

Status: Proposed
Date: 2026-12-28

## Context

The Android app was left out of releases until there was a key and a choice between GitHub and Google Play ([decision 0021](0021-android-app.md)). The maintainer asked on 28 December 2026 to put it into the Release
workflow, which makes releases on GitHub.

A phone takes an update only if it is signed with the same key as the app it has. So the first key that players get is the key for ever.

## Decision

- **Every release holds one `.apk` for phones and tablets**, beside the files for computers. The one for emulators is not published.
- **It is signed with one key that the maintainer makes and keeps.** GitHub has a copy as a secret, and only the job for Android gets it.
- **A release without that key is refused**, both when the package is made and when the draft is. Unlike on Windows, a file with a key of the moment could never be updated.
- The app does not look for updates on Android. Players install the new file over the old one.

## Alternatives

- **Google Play.** Updates by itself and no warnings, but needs an account, a review and pages about privacy. It stays possible later. With another key there, players would have to remove the app from GitHub first.
- **Leave Android out of a release if there is no key.** A forgotten secret would then go unnoticed.

## Consequences

- If the key is lost, nobody who has the app can get an update. If it is stolen, somebody else can make one.
- Google begins to ask that apps from outside Google Play are [registered by a verified developer](https://developer.android.com/developer-verification), by package name and key. It began with some countries and stores in 2026 and is to reach every country in 2027.
  From then on, players of an app that is not registered have to go through a longer way that includes a day of waiting. Look at this again before the first release that is not a beta.
