# Phase 8 results

Android, iOS and the browser ([plan](PLAN.md#8-android-ios-and-browser)). Begun on 27 December 2026. The layouts for small screens the **Android app** and the **browser app** are built. There is no app for iOS yet.

## Built for all three

| Part | How it works |
|---|---|
| Single-pane layout | The map with tabs below it: Map, Route, Kills, More. A page takes the place of the map |
| Details of a system | A tap on a system opens them in a sheet from the bottom. It can be dragged or tapped larger, and dragged away. The map moves if the sheet would hide the system |
| Two-pane layout | From a width of 700, more with larger text. The map stays, and a page is beside it. A second tap on its tab hides it |
| More | All other panels that suit a small screen, the last hour, characters and options |
| Options and characters | Pages instead of windows |
| Touch | Two fingers zoom and move the map. One finger moves it, and needs a longer way than a mouse before a tap becomes a drag |
| Sources | Their state is always in view at the top, as a shape with its text a tap away |
| Alerts | Only those about kills. The others need EVE's logs. Rules that came with shared settings are kept |

Left out there, because the device cannot do it: intel, game log, overlay, setup of logs, workspaces, new windows, tray and updates by the app itself. The table of regions does not suit a small screen: a region is picked
above the map or found by name.

Try it on a computer. It keeps settings of its own, in a folder `SMTx-companion`:

```
dotnet run --project src/SMTx.Desktop -- --companion
```

## The Android app

| Part | How it works |
|---|---|
| Start and end | It saves whenever the player leaves it, and comes back to the same place after Android ended it |
| Signing in | In the phone's browser, which comes back to `eveauth-smtx://callback/` ([decision 0021](decisions/0021-android-app.md)) |
| Tokens | Locked with a key from the Android Keystore, and in no backup |
| Alerts | Sound and speech, while the app is on the screen. No notifications, and nothing in the background |
| Back | Goes back one step, and leaves the app only from the map |
| Package | `package android-arm64`, about 30 MB, for Android 9 and newer. [How to sign it](releasing.md#android) |

## The browser app

| Part | How it works |
|---|---|
| Layout | The same two as above. It can be added to the home screen of a phone |
| Settings | Kept in the browser, and there after loading the page again. A second tab says that the app is open already |
| Signing in | In another tab, which comes back to `callback.html` and closes itself |
| Tokens | Locked with a key that the browser does not give away |
| Languages | All eight. The fonts for Japanese, Korean and Chinese are loaded when somebody chooses them |
| Package | `package browser`: a website of plain files. [How to publish it](releasing.md#browser), and [why it is like this](decisions/0022-browser-app.md) |

It has been at <https://slazanger.github.io/SMTx/> since 27 December 2026. GitHub compresses it less than the table below assumes: the first visit loads 22 MB.

Left out besides what no small device has: insurgencies, and what zKillboard knows about single pilots. Their servers do not let web pages in.

### Speed in a browser

The app's own map in Edge 159 without a window, 1570 by 805, on 27 December 2026. Frames a second, then the slowest 5% and the slowest of all in milliseconds. 16.7 is a perfect frame.

| | Not compiled beforehand | **Compiled beforehand** | The same, integrated graphics |
|---|---|---|---|
| Until the map is ready | 5.3 s | 2.3 s | 2.3 s |
| Panning the whole map | 60, 18, 20 | 60, 18, 19 | 60, 18, 18 |
| Zooming in | 60, 31, 37 | 60, 17, 21 | 60, 18, 20 |
| Panning close | 60, 19, 53 | 60, 18, 20 | 60, 17, 20 |
| Zooming out | 60, 26, 39 | 60, 18, 22 | 60, 18, 19 |
| Download, compressed | 8 MB | 15 MB | |

At the size of a phone and without any graphics card: 41 to 60 frames.

## Checked

- The browser app from a folder `SMTx` of a local website: start, map, live data, panels, Japanese, settings after loading again, a second tab, and storing, reading and deleting a made-up token. The address of a made-up
  sign-in reached the app.
- At the size of a phone: a tap on a system, the sheet, and searching. Text that comes in one piece, as from the suggestions of a phone, was lost at first and now arrives.

- With simulated touches at 360 by 640 and at tablet size: on a phone's width every button is on the screen in English, German and Russian.
- The Android package for emulators, in one with Android 14 and the size of a Pixel 7: start, map, live data, search with the keyboard, details in the sheet, a pinch with two fingers,
  turning both ways, the size of a tablet, another display size while the app runs, back, leaving and coming back, being ended by Android, and the sound of an alert.
- The address of the sign-in reaches the app. Keeping, reading, changing and deleting tokens with the Keystore was tried in a small app of its own.
- Signing with a key made for the test.
- The start, four times each in the emulator, which draws without a graphics card:

| Compiled beforehand | Until the first picture | Until the map is ready | Package |
|---|---|---|---|
| Only what .NET itself needs to start (its default) | 5.9 to 6.6 s | 4.6 to 5.1 s | 20 MB |
| **Everything** | 2.5 to 3.0 s | 3.1 to 3.4 s | 32 MB |

With the default, Android once said that the app does not respond: it was started in the first seconds after the emulator itself, which was still busy. It did not happen again.

## Not checked

- The Website workflow on GitHub. Its command was tried with a made-up release on one computer.
- A real phone or tablet. The package for them was made and looked into, but never started.
- **Signing in with a character on Android.** EVE accepts the address, and the one for the browser, up to the choice of a character. Nobody has gone further.
- The browser app in Firefox, Safari and Chrome, on a phone, with sound and speech, and signing in with a character there.
- The speed of the map on a phone, and how much battery it uses.
- Speech, other versions of Android, and the package made on GitHub.

## Next

1. **On a phone:** install the package, look at the speed, and sign in after registering `eveauth-smtx://callback/` at developers.eveonline.com, with [its own client ID](releasing.md#client-ids).
2. **How players get it:** on GitHub, with every release ([decision 0024](decisions/0024-android-app-from-github.md)). The maintainer has to [make the key](releasing.md#android) first.
3. **Browser app:** sign in there, and try it in other browsers and on a phone.
4. **iOS app:** much as Android, with the keychain. It needs a Mac or a GitHub runner with macOS, and an Apple developer account.
