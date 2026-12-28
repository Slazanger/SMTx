# Installing SMTx

A live map and intel companion for [EVE Online](https://www.eveonline.com), for Windows, macOS, Linux and Android.

## Downloading it

Download the file for your system from the [releases](https://github.com/Slazanger/SMTx/releases). SMTx is free. Never pay for it, and do not download it from anywhere else.

To check a download, compare its SHA-256 with the line in `SHA256SUMS.txt`: `Get-FileHash <file>` on Windows, `shasum -a 256 <file>` on a Mac, `sha256sum <file>` on Linux.

## Windows

Run the setup file. It installs for you alone, needs no administrator, and starts the app. If the name ends in `-unsigned`, Windows says that it protected your PC: choose **More info**, then **Run anyway**.

The portable zip needs no installation: unpack it anywhere and start `SMTx.exe`. It updates itself too.

## macOS

**There is no download for macOS yet.** When there is one, it needs a Mac with an Apple chip (M1 or later).

Open the `.pkg` file. If the name ends in `-unsigned`, macOS refuses. Then open **System Settings > Privacy & Security**, scroll down and choose **Open Anyway**.

## Linux

Make the AppImage executable and start it: `chmod +x SMTx-*.AppImage`. Without FUSE, start it with `--appimage-extract-and-run`. Keep it somewhere you may write to, because an update replaces this file.

- Sounds need `pw-play`, `paplay` or `aplay`, spoken alerts `spd-say`, and staying signed in `secret-tool`. Most desktops have them.

## Android

For phones and tablets with Android 9 or newer and a 64-bit ARM processor, which nearly all have. Download the `.apk` file on the device and open it. Android asks whether your browser or file app may install apps: allow it. If Play Protect warns that it does not know the app, you can install it anyway.

SMTx does not look for updates on Android. Download the new file and install it over the old one: settings and sign-ins stay.

## Updates

This is about computers.

SMTx looks for a new version when it starts and once a day, and says so in a bar at the top. It downloads and installs nothing until you click. You can turn this off under **Options**, **General**. Settings and sign-ins stay.

## Removing it

- **Windows:** Settings > Apps > SMTx. **macOS:** delete the app. **Linux:** delete the AppImage. **Android:** remove it like any app, which deletes its settings too.
- On a computer, your settings stay, in case you come back. To remove them too, delete the folder `%AppData%\SMTx`, `~/Library/Application Support/SMTx` or `~/.config/SMTx`. Sign characters out in the app first, which deletes their sign-ins
  from the credential store of your system.

## Coming from SMT

SMTx can take over settings, channels, alerts and more: open **Options**, **Share and import**. SMT itself is not changed, and both can run side by side. Characters have to sign in again.

## Known limits

- **Hardly tried on macOS and on Linux desktops.** The tests of the app run on all three systems, but it was used by hand on Windows only.
- **On Android it was only tried in an emulator.** It has no overlay and does not read the logs of EVE.
- **The overlay** needs EVE in a window or in "fixed window" mode. On Linux with Wayland, the desktop decides whether it stays on top. The keys for click-through work on Windows and on Linux with X11.
- **The translations** were not checked by native speakers yet.
- **EVE on Linux** is looked for in the usual places of Steam. Otherwise choose the folder with the logs in the setup.
- **Characters that signed in with an earlier build** have to do it again to show their fleet.
- **One copy at a time:** starting SMTx again shows the window that is open already.

## Reporting a problem

1. In SMTx, open **Options**, **App log**. It shows what the app did and what went wrong, in English. Choose **Copy for a report**, which also copies the versions of the app and your system.
   If SMTx crashed, start it again first: the copy goes back to before the crash. If it does not start at all, attach the file `smtx.log` from the folder `log` inside the settings folder, which is named under "Removing it".
2. Choose **Report a problem**, or [open a report](https://github.com/Slazanger/SMTx/issues/new/choose). Say what you did, what happened and what you expected. A picture helps.

Reports are public. SMTx leaves sign-ins, your user name and the names of your characters out of the log, but read it before you post it. Leave out anything you do not want others to read: names of characters, chat logs, the settings folder. Never send a sign-in, a token or a password to anybody. Nobody from SMTx will ask for one.

## Licence

SMTx is under the MIT licence. It and the licences of the libraries inside are in every package, and in the app under "About and licences".

© 2014 CCP hf. All rights reserved. "EVE", "EVE Online", "CCP", and all related logos and images are trademarks or registered trademarks of CCP hf. CCP does not endorse this app and is not affiliated with it.
