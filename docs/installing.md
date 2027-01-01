# Installing SMTx

A live map and intel companion for [EVE Online](https://www.eveonline.com), for Windows, macOS, Linux and Android.

## Downloading it

Download the file for your system from the [releases](https://github.com/Slazanger/SMTx/releases). SMTx is free. Never pay for it, and do not download it from anywhere else.

To check a download, compare its SHA-256 with the line in `SHA256SUMS.txt`: `Get-FileHash <file>` on Windows, `shasum -a 256 <file>` on a Mac, `sha256sum <file>` on Linux.

## Windows

Run the setup file. It installs the app for your account only, does not need administrator rights, and starts the app. If the name ends in `-unsigned`, Windows shows "Windows protected your PC": choose **More info**, then **Run anyway**.

The portable zip needs no installation: unpack it anywhere and start `SMTx.exe`. It also updates itself.

## macOS

**There is no download for macOS yet.** When there is one, it will need a Mac with an Apple chip (M1 or later).

Open the `.pkg` file. If the name ends in `-unsigned`, macOS will refuse to open it. In that case, open **System Settings > Privacy & Security**, scroll down and choose **Open Anyway**.

## Linux

Make the AppImage executable and start it: `chmod +x SMTx-*.AppImage`. Without FUSE, start it with `--appimage-extract-and-run`. Keep it in a folder you can write to, because updates replace this file.

- Sounds need `pw-play`, `paplay` or `aplay`, spoken alerts `spd-say`, and staying signed in `secret-tool`. Most desktops have them.

## Android

For phones and tablets with Android 9 or newer and a 64-bit ARM processor, which nearly all of them have. Download the `.apk` file on the device and open it. Android asks whether to let your browser or file app install apps: allow it. If Play Protect warns that it does not recognise the app, you can install it anyway.

SMTx does not look for updates on Android. Download the new file and install it over the old one: your settings and sign-ins are kept.

## Updates

This section is for computers only.

SMTx looks for a new version when it starts and once a day, and tells you in a bar at the top. Nothing is downloaded or installed until you click. You can turn this off under **Options**, **General**. Updates keep your settings and sign-ins.

## Removing it

- **Windows:** Settings > Apps > SMTx. **macOS:** delete the app. **Linux:** delete the AppImage. **Android:** uninstall it like any other app, which also deletes its settings.
- On a computer, your settings are kept in case you come back. To remove them too, delete the folder `%AppData%\SMTx`, `~/Library/Application Support/SMTx` or `~/.config/SMTx`. Sign characters out in the app first, which deletes their sign-ins
  from the credential store of your system.

## Coming from SMT

SMTx can import your settings, channels, alerts and more: open **Options**, **Share and import**. SMT itself is not changed, and you can run both side by side. You will need to sign your characters in again.

## Known limits

- **Barely tried on macOS and Linux desktops.** The app's automated tests run on all three systems, but it has only been used by hand on Windows.
- **On Android it has only been tried in an emulator.** It has no overlay and does not read EVE's logs.
- **The overlay** needs EVE in a window or in "fixed window" mode. On Linux with Wayland, the desktop decides whether it stays on top. The click-through keyboard shortcut works on Windows and on Linux with X11.
- **The translations** have not been checked by native speakers yet.
- **EVE on Linux** is looked for in Steam's usual folders. If it is not found, choose the log folder during setup.
- **Characters that signed in with an earlier build** have to sign in again to show their fleet.
- **One copy at a time:** starting SMTx again shows the window that is already open.

## Reporting a problem

1. In SMTx, open **Options**, **App log**. It shows what the app did and what went wrong, in English. Choose **Copy for a report**, which also includes your app and system versions.
   If SMTx crashed, start it again first: the copied log covers the time before the crash. If it does not start at all, attach the file `smtx.log` from the folder `log` inside the settings folder. See "Removing it" for where that is.
2. Choose **Report a problem**, or [open a report](https://github.com/Slazanger/SMTx/issues/new/choose). Say what you did, what happened and what you expected. A screenshot helps.

Reports are public. SMTx leaves sign-ins, your user name and the names of your characters out of the log, but read it before you post it. Leave out anything you do not want others to read, such as character names, chat logs or the settings folder. Never send a sign-in, a token or a password to anybody. Nobody from SMTx will ask for one.

## Licence

SMTx is released under the MIT licence. Its licence and those of the libraries it uses are included in every package, and in the app under "About and licences".

© 2014 CCP hf. All rights reserved. "EVE", "EVE Online", "CCP", and all related logos and images are trademarks or registered trademarks of CCP hf. CCP does not endorse this app and is not affiliated with it.
