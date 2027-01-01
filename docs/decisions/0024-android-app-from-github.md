# 0024: The Android app is distributed on GitHub, signed with our own key

Status: Proposed
Date: 2026-12-28

## Context

The Android app was left out of releases until there was a key and a decision between GitHub and Google Play ([decision 0021](0021-android-app.md)). On 28 December 2026 the maintainer asked for it to be added to the Release
workflow, which creates releases on GitHub.

A phone only accepts an update if it is signed with the same key as the installed app. So the first key that reaches players can never be changed.

## Decision

- **Every release includes one `.apk` for phones and tablets**, alongside the files for computers. The one for emulators is not published.
- **It is signed with a single key that the maintainer creates and keeps.** GitHub has a copy as a secret, and only the Android job can access it.
- **A release without that key is refused**, both when the package is built and when the draft is created. Unlike on Windows, a file signed with a temporary key could never be updated.
- The app does not look for updates on Android. Players install the new file over the old one.

## Alternatives

- **Google Play.** Automatic updates and no warnings, but it needs an account, a review and privacy pages. It remains possible later. If the key there were different, players would first have to remove the app they installed from GitHub.
- **Leave Android out of a release if there is no key.** A forgotten secret would then go unnoticed.

## Consequences

- If the key is lost, nobody who has the app can get an update. If it is stolen, somebody else can make one.
- Google is starting to require that apps from outside Google Play are [registered by a verified developer](https://developer.android.com/developer-verification), by package name and key. This began with some countries and stores in 2026 and is due to reach every country
  in 2027. From then on, installing an app that is not registered takes a longer process that includes a day of waiting. Revisit this before the first release that is not a beta.
