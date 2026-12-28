# Making a release

The [Release workflow](../.github/workflows/release.yml) makes every desktop package and the website from a version tag and puts them into a **draft** in the public repository `Slazanger/SMTx-releases`. Nobody sees it until a person publishes it. The steps are in
`tools/SMTx.Build` ([decision 0005](decisions/0005-builds.md), [decision 0013](decisions/0013-velopack-and-github-releases.md)).

## Each time

1. The Check workflow passes for the commit. Update [release-notes.md](release-notes.md), which becomes the text of the release, and commit it.
2. Tag the commit and push the tag. `v1.0.0-beta.1` is a version for testing, `v1.0.0` one for everybody.
3. When the workflow is done, look at the draft: 4 systems, each with a list of versions (`releases.<system>.json`), a package for updates (`.nupkg`) and something to download, and `SHA256SUMS.txt`. The website is there too, as `SMTx-<version>-browser.zip`.
4. Install it, and look at "About and licences" for the version and at "Characters" for signing in.
5. Publish it. That makes the tag there. From then on, installed copies offer it within a day.
6. To put the same version on the website, start the [Website workflow](../.github/workflows/website.yml) under Actions and enter the version. [More about it](#browser).

A version that was published must never be changed. If it is bad, publish a higher one: apps do not go back by themselves.

After moving to a newer Avalonia, copy its `NOTICE.md` from GitHub to `licences/texts/avalonia-third-party.txt` again (now from 12.2.2): its packages do not contain it.

## Before the first one

- [ ] The secret `SMTX_CLIENT_ID_DESKTOP` with the [client ID](#client-ids) of the application at EVE. A release is refused without it.
- [ ] The secret `SMTX_CLIENT_ID_BROWSER`, for the website. It is part of every release, so a release is refused without this one too.
- [ ] The public repository `Slazanger/SMTx-releases`, with what is in [release-site](../release-site), its folder `.github` too, and with issues turned on. It needs at least this one commit, or it cannot have releases.
      Another name is possible until the first release: change `src/SMTx.App/About/PublicSite.cs`, `src/SMTx.Eve/Web/WebSender.cs`, their tests, `release-site/README.md` and `docs/release-notes.md`. Until it exists the app says it could not look for updates.
- [ ] The secret `SMTX_RELEASES_TOKEN`, so that the workflow here can make drafts there: a [fine-grained token](https://github.com/settings/personal-access-tokens) for that repository only, with "Contents: read and write".
      It runs out on the day you choose, and then the last step of the workflow fails until there is a new one. It is never in the app.
- [ ] The secret `SMTX_SITE_TOKEN`, so that the Website workflow can write to `Slazanger/slazanger.github.io`: another fine-grained token, for that repository only, with "Contents: read and write". It runs out too.
- [ ] A change to `release-site` here has to be copied there by hand.
- [ ] Two-factor sign-in for everybody who can publish. Whoever can publish a release can run a program on every player's computer.
- [x] Certificates, or a decision to begin without: the beta begins without (24 December 2026).

## Client IDs

EVE takes one callback address for each application, so every app needs its own at [developers.eveonline.com](https://developers.eveonline.com/applications), all with the same scopes. None is in the repository.

| App | Callback address | GitHub secret, or variable | File in the home folder |
|---|---|---|---|
| Desktop | `http://localhost:8763/callback/` | `SMTX_CLIENT_ID_DESKTOP` | `.smtx/client-id.desktop.txt`, or `.smtx/client-id.txt` |
| Android | `eveauth-smtx://callback/` | `SMTX_CLIENT_ID_ANDROID` | `.smtx/client-id.android.txt` |
| Browser | `https://slazanger.github.io/SMTx/callback.html` | `SMTX_CLIENT_ID_BROWSER` | `.smtx/client-id.browser.txt` |

EVE compares the address letter by letter, so signing in does not work in a copy of the browser app at another address, such as one on your own computer. EVE only says so after the login.

Without its ID an app still builds, and asks each player for one of their own.

## Signing

Without certificates everything works, but the names say `-unsigned` and the systems warn:

- **Windows** shows "Windows protected your PC"; the player has to click "More info" and "Run anyway". A signature does not end this at once:
  [trust grows with downloads, for expensive certificates too](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options).
- **macOS** refuses to open the app until the player allows it under [System Settings, Privacy & Security](https://support.apple.com/en-us/102445).
- **Linux** has no such check.

### What there is to get

Prices as the pages stated them on 24 December 2026, without tax.

| | Price | For whom |
|---|---|---|
| [Apple Developer Program](https://developer.apple.com/programs/) | 99 USD a year | Needed for macOS, there is no other way |
| [Azure Artifact Signing](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) | about 10 USD a month | Private persons only in the USA and Canada; organisations in more countries, the United Kingdom among them |
| [SignPath Foundation](https://signpath.org/terms.html) | Free | Not possible while the code is private: only for open source that is public and released already. The certificate names SignPath. They decide who gets it. It signs finished files on its own service, so the build would need another step |
| Ordinary certificate ("OV") from a certificate authority | [150 to 300 USD a year](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) | Anybody. The key is on a USB stick or in the authority's cloud, so GitHub can only use the cloud kind |

### What the build takes

From the environment: secrets in GitHub, or variables on your own computer. The tool shows their names, never what is in them. A signing program may repeat its
parameters when it complains, so put no password into `SMTX_SIGN_WINDOWS_PARAMS` or `SMTX_SIGN_WINDOWS_COMMAND`.

| Variable | Holds |
|---|---|
| **Windows**, one of these | |
| `SMTX_SIGN_WINDOWS_PARAMS` | What `signtool sign` needs, such as `/sha1 <thumbprint> /fd sha256 /td sha256 /tr <time server>` for a certificate in your own store |
| `SMTX_SIGN_WINDOWS_COMMAND` | Another program that signs, with `{{file}}` where the name goes |
| `SMTX_SIGN_WINDOWS_AZURE` | The path of a settings file for Azure Artifact Signing. On GitHub, a step before has to write it |
| **macOS**, all three | |
| `SMTX_SIGN_MAC_APP` | `Developer ID Application: <name> (<team>)` |
| `SMTX_SIGN_MAC_INSTALLER` | `Developer ID Installer: <name> (<team>)` |
| `SMTX_SIGN_MAC_NOTARY` | The profile made with `xcrun notarytool store-credentials`. Not on GitHub |
| **macOS on GitHub**, all five, in place of the profile | |
| `SMTX_MAC_CERTIFICATES`, `SMTX_MAC_CERTIFICATES_PASSWORD` | Both certificates in one `.p12` file, as Base64, and its password |
| `SMTX_MAC_NOTARY_KEY`, `SMTX_MAC_NOTARY_KEY_ID`, `SMTX_MAC_NOTARY_ISSUER` | An App Store Connect API key (`.p8`, as Base64), its ID and its issuer |

The build puts the certificates of macOS into a keychain of its own and deletes it at the end.

### Android

`package android-arm64` makes one file (`.apk`) that a phone installs after the player allows it. Android refuses a file without a signature, so without our key it has that of the computer it was made on, and
its name says `-test-key`. Such a file cannot replace one from another computer: the player has to remove the app first, and loses its settings.

| Variable, all three | Holds |
|---|---|
| `SMTX_SIGN_ANDROID_KEYSTORE` | The path of a key store (`.p12`), made once with `keytool -genkeypair -storetype PKCS12 -keyalg RSA -keysize 4096 -validity 10000`. On GitHub, a step before has to write it |
| `SMTX_SIGN_ANDROID_ALIAS` | The name of the key in it |
| `SMTX_SIGN_ANDROID_PASSWORD` | The password of both |

**Never lose this key.** Without it, nobody who has the app can ever get an update. The Release workflow does not make an Android package yet: first there must be a key, and a decision between GitHub and Google Play.

### Browser

`package browser` makes a website in `artifacts/publish/browser/wwwroot`, and the same as a `.zip` in `artifacts/packages`. It takes about six minutes.

The Website workflow publishes it at `https://slazanger.github.io/SMTx/`. It takes the archive from a published release, compares it with `SHA256SUMS.txt`, and replaces the folder `SMTx` in the repository
`slazanger.github.io`. Nothing is built again, and drafts are refused. There is no website for testing: a beta published there is what everybody gets. To go back, start it with an older version.
Releases up to `v0.0.1-beta.1` do not hold the website, so they cannot be published this way.

The same from your own computer, with [gh](https://cli.github.com) and a checkout of that repository. With `--check` at the end it only changes the files there:

```
dotnet run --project tools/SMTx.Build -- site 1.0.0-beta.2 ../slazanger.github.io
```

What that repository needs. The tool checks the first two:

1. Keep the file `.gitattributes` with `* -text` at the top of that repository. Without it Git may change line ends, and the browser refuses files whose hash is different.
2. Keep an empty file `.nojekyll` at the top of that repository. Without it GitHub leaves out every folder whose name begins with `_`, and the app does not start.
3. Under Settings, Pages, choose "Deploy from a branch", `main` and `/ (root)`. Once is enough.

Pages may take ten minutes to show a new version. It is not signed, and everybody has it at once, so try it on your own computer first. Every version stays in the history of that repository, which grows by up to 55 MB each time.

## Trying an update without a release

A package made with `--test` has the version you say, and looks for updates in a folder instead of on GitHub.

```
dotnet run --project tools/SMTx.Build -- package win-x64 --test 0.0.1 artifacts/feed
dotnet run --project tools/SMTx.Build -- package win-x64 --test 0.0.2 artifacts/feed
```

Make one package at a time: `vpk` uses one temporary folder. Install the first (`--installto <folder>` keeps it apart from a real one), copy `releases.win-x64.json` and the `.nupkg` of the second to `artifacts/feed`, and start the app. `--settings <folder>` keeps your own settings out of it.
