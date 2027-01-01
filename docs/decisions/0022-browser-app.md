# 0022: The browser app is a static website, compiled ahead of time, that keeps everything in the browser

Status: Proposed, partly changed by [0023](0023-everything-in-one-public-repository.md)
Date: 2026-12-27

## Context

A browser gives .NET one thread, no files, no fonts, no password store and no RSA, and only lets a page call servers that allow it. Phase 0 left open whether the map is fast enough there. It is
([numbers](../phase-8-results.md#speed-in-a-browser)), so no second renderer is needed.

## Decision

- `src/SMTx.Browser` is an entry point like the others. It is in `SMTx.slnx`, which therefore needs the `wasm-tools-net10` workload, but not in `SMTx.Desktop.slnf`.
- **Static files, with no server of our own.** The maintainer chose GitHub Pages, in the folder `SMTx` of `slazanger.github.io`. Every address in the page is relative, so any other folder works too.
- **Compiled ahead of time.** The download is almost twice as large and the build takes six minutes, but the app starts in half the time and zooms smoothly. Check builds without it.
- **Settings** are files in memory, copied to the browser's database (IndexedDB) every few seconds and when the player leaves. Only one tab at a time runs the app, because two would overwrite each other's settings.
- **Tokens** are encrypted with a key that the browser creates and never reveals, not even to the page. This is not the "encrypted file" that [decision 0011](0011-sign-in.md) rejects.
- **EVE's page redirects to `callback.html`** next to the app. It opens in its own tab, passes the response to the app and closes itself.
- **A Content-Security-Policy** lets the page run only its own code and connect only to the app's data sources. A new source has to be added in `index.html`.
- **Fonts are included:** Inter for most languages, and Noto Sans for Japanese, Korean and Chinese, which is only loaded for players who use those languages. Choosing another language reloads the page.
- **Data from services that do not allow access from web pages is left out:** insurgencies, and zKillboard's information about individual pilots. Passing them on would take a server that somebody has to run and pay for.

## Alternatives

- **Not compiling ahead of time.** Half the download, and good enough on a fast computer. Starting takes twice as long, and zooming is not smooth.
- **Asking the browser to keep a password** (Credential Management). Not available in every browser, and it asks the player each time.
- **Another renderer in JavaScript.** Not needed.

## Consequences

- **All pages of `slazanger.github.io` count as one site to a browser**, those of other repositories too. A script in any of them could use the stored sign-ins. Do not put anything there that is not trusted as much as the app,
  or give the app its own address.
- Anyone who can change that repository can change the app for everybody at once, without a signature. Two-factor sign-in is essential.
- Deleting the site's data in a browser deletes settings and sign-ins. Safari may do that by itself after seven days without a visit.
- GitHub Pages cannot send headers, so another site could show the app in a frame.
- Reconsider this if a data source stops allowing access from web pages.
