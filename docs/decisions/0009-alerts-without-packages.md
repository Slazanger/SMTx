# 0009: Alerts use the app's own message windows and the system's own speech

Status: Accepted
Date: 2026-12-23

## Context

Alerts need sound, messages over the game and speech on Windows, macOS and Linux. Each system has its own notifications. On Windows they need a
registered app identity, which an unpacked download does not have, and all three systems suppress them in "do not disturb" mode or while a game is full screen.
Avalonia 12 only has messages inside its own windows.

## Decision

- Messages are small Avalonia windows that stay on top and never take the keyboard. They look and work the same everywhere.
- Sounds are generated in code and played by `winmm` on Windows, `afplay` on macOS, and `pw-play`, `paplay` or `aplay` on Linux.
- Speech uses the system's own voices: SAPI on Windows, `say` on macOS, `spd-say` on Linux. If there is no voice for the app's language, the sound plays instead.
- No package is added. Each service is an interface in `SMTx.App`, implemented in `SMTx.Desktop`.

## Alternatives

- **System notifications.** They keep a history and respect the player's quiet hours. They need an installer on Windows and a signed app on macOS, so they can be
  added in phase 7 behind the same interface.
- **An audio package** (NAudio, LibVLC, OpenAL). More control and support for other file formats, but it means native libraries for each system just to play three short sounds.
- **A speech service on the internet.** Better voices, but it sends what is happening in the game to someone else.

## Consequences

- A window cannot appear above a game in exclusive full screen mode. EVE's "fixed window" and "window" modes are fine. Sound and speech always work.
- On Linux under Wayland, the desktop decides where the messages appear.
- Players cannot use their own sound files yet.
