# Phase 8 results

Android, iOS and the browser ([plan](PLAN.md#8-android-ios-and-browser)). Started on 27 December 2026. The layouts for small screens, the **Android app** and the **browser app** are built. There is no app for iOS yet.

## Built for all three

| Part | How it works |
|---|---|
| Single-pane layout | The map with tabs below it: Map, Route, Kills, More. Opening a page replaces the map |
| Details of a system | Tapping a system opens them in a sheet at the bottom. Drag or tap the sheet to enlarge it, or drag it away to close it. The map moves if the sheet would hide the system |
| Two-pane layout | From a width of 700, or more with larger text. The map stays visible with a page beside it. Tapping the page's tab again hides it |
| More | All other panels that suit a small screen, the last hour, characters and options |
| Options and characters | Pages instead of windows |
| Touch | Two fingers zoom and move the map. One finger moves it, and has to travel further than a mouse before a tap becomes a drag |
| Sources | Their state is always visible at the top as a shape. Tap it for the text |
| Alerts | Only alerts about kills. The others need EVE's logs. Rules from shared settings are kept |

Left out because the device does not support them: intel, game log, overlay, log setup, workspaces, new windows, tray and updates by the app itself. The table of regions does not suit a small screen, so regions are picked
above the map or found by name.

Try it on a computer. It keeps its own settings, in a folder named `SMTx-companion`:

```
dotnet run --project src/SMTx.Desktop -- --companion
```

## The Android app

| Part | How it works |
|---|---|
| Start and end | It saves whenever the player leaves it, and returns to the same place after Android has closed it |
| Signing in | In the phone's browser, which returns to `eveauth-smtx://callback/` ([decision 0021](decisions/0021-android-app.md)) |
| Tokens | Encrypted with a key from the Android Keystore, and never included in backups |
| Alerts | Sound and speech, while the app is on screen. No notifications, and nothing in the background |
| Back | Goes back one step, and only leaves the app from the map |
| Package | `package android-arm64`, about 30 MB, for Android 9 and newer. [How to sign it](releasing.md#android) |

## The browser app

| Part | How it works |
|---|---|
| Layout | The same two as above. It can be added to the home screen of a phone |
| Settings | Kept in the browser, and still there after reloading the page. A second tab says that the app is already open |
| Signing in | In another tab, which returns to `callback.html` and closes itself |
| Tokens | Encrypted with a key that the browser does not reveal |
| Languages | All eight. The fonts for Japanese, Korean and Chinese are loaded when one of those languages is chosen |
| Package | `package browser`: a website of plain files. [How to publish it](releasing.md#browser), and [why it works this way](decisions/0022-browser-app.md) |

It has been at <https://slazanger.github.io/SMTx/> since 27 December 2026. GitHub compresses it less than the table below assumes: the first visit loads 22 MB.

Also left out, in addition to what small devices lack: insurgencies, and zKillboard's information about individual pilots. Their servers do not allow access from web pages.

### Speed in a browser

The app's own map in Edge 159 without a window, 1570 by 805, on 27 December 2026. Each cell shows frames per second, then the slowest 5% and the slowest frame in milliseconds. A perfect frame is 16.7.

| | Not compiled beforehand | **Compiled beforehand** | The same, integrated graphics |
|---|---|---|---|
| Until the map is ready | 5.3 s | 2.3 s | 2.3 s |
| Panning the whole map | 60, 18, 20 | 60, 18, 19 | 60, 18, 18 |
| Zooming in | 60, 31, 37 | 60, 17, 21 | 60, 18, 20 |
| Panning close | 60, 19, 53 | 60, 18, 20 | 60, 17, 20 |
| Zooming out | 60, 26, 39 | 60, 18, 22 | 60, 18, 19 |
| Download, compressed | 8 MB | 15 MB | |

At phone size and without a graphics card: 41 to 60 frames per second.

## Checked

- The browser app from a folder `SMTx` of a local website: start, map, live data, panels, Japanese, settings after reloading, a second tab, and storing, reading and deleting a made-up token. The address of a made-up
  sign-in reached the app.
- At phone size: tapping a system, the sheet, and searching. Text entered all at once, as with a phone's suggestions, was lost at first and now arrives.

- With simulated touches at 360 by 640 and at tablet size: at phone width, every button fits on the screen in English, German and Russian.
- The Android package for emulators, in one running Android 14 at the size of a Pixel 7: start, map, live data, search with the keyboard, details in the sheet, pinching with two fingers,
  rotating both ways, tablet size, changing the display size while the app runs, back, leaving and returning, being closed by Android, and the sound of an alert.
- The sign-in address reaches the app. Storing, reading, changing and deleting tokens with the Keystore was tried in a small separate app.
- Signing with a key created for the test.
- The start, four times each in the emulator, which draws without a graphics card:

| Compiled beforehand | Until the first image | Until the map is ready | Package |
|---|---|---|---|
| Only what .NET itself needs to start (its default) | 5.9 to 6.6 s | 4.6 to 5.1 s | 20 MB |
| **Everything** | 2.5 to 3.0 s | 3.1 to 3.4 s | 32 MB |

With the default, Android once said that the app was not responding: it had been started within seconds of the emulator itself, which was still busy. It did not happen again.

## Not checked

- The Website workflow on GitHub. Its command was tried with a made-up release on one computer.
- A real phone or tablet. The package for them was built and inspected, but never started.
- **Signing in with a character on Android.** EVE accepts this address and the browser's, as far as the page for choosing a character. Nobody has gone further.
- The browser app in Firefox, Safari and Chrome, on a phone, with sound and speech, and signing in with a character there.
- The speed of the map on a phone, and how much battery it uses.
- Speech, other versions of Android, and the package built on GitHub.

## Next

1. **On a phone:** install the package, check the speed, and sign in after registering `eveauth-smtx://callback/` at developers.eveonline.com, with [its own client ID](releasing.md#client-ids).
2. **How players get it:** on GitHub, with every release ([decision 0024](decisions/0024-android-app-from-github.md)). The maintainer has to [create the key](releasing.md#android) first.
3. **Browser app:** sign in there, and try it in other browsers and on a phone.
4. **iOS app:** much like Android, but with the keychain. It needs a Mac or a GitHub runner with macOS, and an Apple developer account.
