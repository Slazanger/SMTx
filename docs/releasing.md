# Making a release

The [Release workflow](../.github/workflows/release.yml) builds every desktop package, the Android app and the website from a version tag and puts them in a **draft** under [Releases](https://github.com/Slazanger/SMTx/releases). Players cannot see it until somebody publishes it. The steps are in
`tools/SMTx.Build` ([decision 0005](decisions/0005-builds.md), [decision 0013](decisions/0013-velopack-and-github-releases.md), [decision 0023](decisions/0023-everything-in-one-public-repository.md), [decision 0024](decisions/0024-android-app-from-github.md)).

## Each time

1. The Check workflow passes for the commit. Update [release-notes.md](release-notes.md), which becomes the text of the release, and commit it. The new version goes above the earlier ones, which stay.
2. Tag the commit and push the tag. `v1.0.0-beta.1` is a test version, `v1.0.0` a version for everybody.
3. When the workflow has finished, check the draft: 2 systems, each with a list of versions (`releases.<system>.json`), a package for updates (`.nupkg`) and something to download, and `SHA256SUMS.txt`. The website is there too, as `SMTx-<version>-browser.zip`, and the Android app, as `SMTx-<version>-android-arm64.apk`.
4. Install it, check the version under "About and licences", and try signing in under "Characters".
5. Publish it. From then on, installed copies offer it within a day.
6. To put the same version on the website, start the [Website workflow](../.github/workflows/website.yml) under Actions and enter the version. [More about it](#browser).

Never change a published version. If it is faulty, publish a higher one: installed apps never go back to an older version by themselves.

After updating Avalonia, copy its `NOTICE.md` from GitHub to `licences/texts/avalonia-third-party.txt` again (currently from 12.2.2), because its packages do not include it.

**Nothing is built or tested on a Mac for now** (28 December 2026), because GitHub had no Macs available. To turn it on again, put `osx-arm64` back into the Release and Package workflows, `macos-latest` into the Check workflow, and
`osx-arm64` into `ReleasedSystems` in `tools/SMTx.Build/Commands.cs`. Then change the install guide and the release notes.

There is no package for Intel Macs either. To bring it back, add `osx-x64` to `DesktopSystems` in `tools/SMTx.Build/Commands.cs` and to the Release and Package workflows, and to the
install guide and the release notes. The lock files still cover it.

## Before the first one

- [ ] The secret `SMTX_CLIENT_ID_DESKTOP` with the [client ID](#client-ids) of the EVE application. A release is refused without it.
- [ ] The secret `SMTX_CLIENT_ID_BROWSER`, for the website. The website is part of every release, so a release is refused without this one too.
- [ ] The secret `SMTX_CLIENT_ID_ANDROID`, and the three with the [key for Android](#android). A release is refused without them.
- [ ] Under Settings, Pages, choose "GitHub Actions" as the source. The Website workflow fails without it.
- [ ] A rule under Settings, Rules, so that only the maintainer can make tags that begin with `v`: such a tag starts a release.
- [ ] Under Settings, Advanced Security: private vulnerability reporting, and secret scanning with push protection. Under Settings, Actions, General: require approval for workflows from all outside contributors.
- [ ] Two-factor sign-in for everybody who can publish. Anybody who can publish a release can run a program on every player's computer.
- [x] Certificates, or a decision to start without them: the beta starts without them (24 December 2026).

## Client IDs

EVE allows one callback address per application, so every app needs its own at [developers.eveonline.com](https://developers.eveonline.com/applications), all with the same scopes, which are listed in [SsoTokens.cs](../src/SMTx.Eve/SignIn/SsoTokens.cs). None is in the repository.

| App | Callback address | GitHub secret, or variable | File in the home folder |
|---|---|---|---|
| Desktop | `http://localhost:8763/callback/` | `SMTX_CLIENT_ID_DESKTOP` | `.smtx/client-id.desktop.txt`, or `.smtx/client-id.txt` |
| Android | `eveauth-smtx://callback/` | `SMTX_CLIENT_ID_ANDROID` | `.smtx/client-id.android.txt` |
| Browser | `https://slazanger.github.io/SMTx/callback.html` | `SMTX_CLIENT_ID_BROWSER` | `.smtx/client-id.browser.txt` |

EVE requires the address to match exactly, so signing in does not work in a copy of the browser app at another address, such as one on your own computer. EVE only reports this after the login.

An app still builds without its ID, but asks each player to enter their own.

## Signing

Everything works without certificates, but file names end in `-unsigned` and the operating systems show warnings:

- **Windows** shows "Windows protected your PC"; the player has to click "More info" and "Run anyway". A signature does not stop this straight away:
  [trust grows with downloads, for expensive certificates too](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options).
- **macOS** refuses to open the app until the player allows it under [System Settings, Privacy & Security](https://support.apple.com/en-us/102445).
- **Linux** has no such check.

### Available certificates

Prices as listed on 24 December 2026, excluding tax.

| | Price | Who can get it |
|---|---|---|
| [Apple Developer Program](https://developer.apple.com/programs/) | 99 USD a year | Required for macOS; there is no alternative |
| [Azure Artifact Signing](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) | about 10 USD a month | Individuals only in the USA and Canada; organisations in more countries, including the United Kingdom |
| [SignPath Foundation](https://signpath.org/terms.html) | Free | Only for open-source projects that are public and already released, so not before the first release. The certificate is in SignPath's name, and they decide who gets one. Finished files are signed on their own service, so the build would need another step |
| Ordinary certificate ("OV") from a certificate authority | [150 to 300 USD a year](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) | Anybody. The key is on a USB stick or in the authority's cloud, and GitHub can only use the cloud version |

### Signing settings

The build reads these from the environment: secrets on GitHub, or variables on your own computer. The tool shows their names, never their values. A signing program may repeat its
parameters in an error message, so never put a password in `SMTX_SIGN_WINDOWS_PARAMS` or `SMTX_SIGN_WINDOWS_COMMAND`.

| Variable | Holds |
|---|---|
| **Windows**, one of these | |
| `SMTX_SIGN_WINDOWS_PARAMS` | What `signtool sign` needs, such as `/sha1 <thumbprint> /fd sha256 /td sha256 /tr <time server>` for a certificate in your own store |
| `SMTX_SIGN_WINDOWS_COMMAND` | Another program that signs, with `{{file}}` in place of the file name |
| `SMTX_SIGN_WINDOWS_AZURE` | The path of a settings file for Azure Artifact Signing. On GitHub, an earlier step has to write it |
| **macOS**, all three | |
| `SMTX_SIGN_MAC_APP` | `Developer ID Application: <name> (<team>)` |
| `SMTX_SIGN_MAC_INSTALLER` | `Developer ID Installer: <name> (<team>)` |
| `SMTX_SIGN_MAC_NOTARY` | The profile made with `xcrun notarytool store-credentials`. Not on GitHub |
| **macOS on GitHub**, all five, instead of the profile | |
| `SMTX_MAC_CERTIFICATES`, `SMTX_MAC_CERTIFICATES_PASSWORD` | Both certificates in one `.p12` file, as Base64, and its password |
| `SMTX_MAC_NOTARY_KEY`, `SMTX_MAC_NOTARY_KEY_ID`, `SMTX_MAC_NOTARY_ISSUER` | An App Store Connect API key (`.p8`, as Base64), its ID and its issuer |

The build puts the macOS certificates in a temporary keychain of its own and deletes it at the end.

### Android

`package android-arm64` makes one file (`.apk`) that a phone installs after the player allows it. Android refuses a file without a signature, so without our key it is signed with the key of the computer it was built on, and
its name ends in `-test-key`. Such a file cannot replace one from another computer: the player has to uninstall the app first, and loses their settings.

A tagged version is refused without our key ([decision 0024](decisions/0024-android-app-from-github.md)).

| Variable | Holds |
|---|---|
| `SMTX_ANDROID_KEYS`, on GitHub | The key store (`.p12`), as Base64 |
| `SMTX_SIGN_ANDROID_KEYSTORE`, on your own computer | The path of the key store |
| `SMTX_SIGN_ANDROID_ALIAS` | The name of the key in the key store: `smtx` |
| `SMTX_SIGN_ANDROID_PASSWORD` | The password for both the key store and the key |

Create the key once, in PowerShell. `keytool` comes with Java, and the Android workload of Visual Studio puts it under `C:\Program Files\Android\openjdk`. It asks for a new password and a name, which anybody can read in the app: `SMTx` is enough.

```
keytool -genkeypair -storetype PKCS12 -keyalg RSA -keysize 4096 -validity 10000 -alias smtx -keystore "$HOME\.smtx\android.p12"
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\.smtx\android.p12")) | Set-Clipboard
```

The second line copies the value for `SMTX_ANDROID_KEYS` to the clipboard.

**Never lose this key, and never create another.** Without it, nobody who has the app can ever get an update, and a secret cannot be read back from GitHub. Keep the file and its password in two places, such as a password manager and an external drive.

### Browser

`package browser` builds a website in `artifacts/publish/browser/wwwroot`, and a `.zip` of it in `artifacts/packages`. It takes about six minutes.

The Website workflow publishes it at `https://slazanger.github.io/SMTx/`, with GitHub Pages. It takes the archive from a published release and checks it against `SHA256SUMS.txt`.
Nothing is rebuilt, and drafts are refused. There is no test website: if a beta is published there, everybody gets it. To go back, run the workflow with an older version.

The website is not signed, and a new version reaches everybody at once, so try it on your own computer first. With [gh](https://cli.github.com), this downloads a release's website into `artifacts/site/wwwroot`:

```
dotnet run --project tools/SMTx.Build -- site 1.0.0
```

## Trying an update without a release

A package made with `--test` has the version number you give it, and looks for updates in a folder instead of on GitHub.

```
dotnet run --project tools/SMTx.Build -- package win-x64 --test 0.0.1 artifacts/feed
dotnet run --project tools/SMTx.Build -- package win-x64 --test 0.0.2 artifacts/feed
```

Make one package at a time: `vpk` always uses the same temporary folder. Install the first (`--installto <folder>` keeps it separate from a real installation), copy `releases.win-x64.json` and the `.nupkg` of the second to `artifacts/feed`, and start the app. `--settings <folder>` uses a separate settings folder, so that your own settings are not touched.
