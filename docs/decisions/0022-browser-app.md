# 0022: The browser app is a website of plain files, compiled beforehand, that keeps everything in the browser

Status: Proposed, partly changed by [0023](0023-everything-in-one-public-repository.md)
Date: 2026-12-27

## Context

A browser gives .NET one thread, no files, no fonts, no store for passwords and no RSA, and only lets a page call servers that allow it. Phase 0 left open whether the map is fast enough there. It is
([numbers](../phase-8-results.md#speed-in-a-browser)), so no second renderer is needed.

## Decision

- `src/SMTx.Browser` is an entry point like the others. It is in `SMTx.slnx`, which therefore needs the workload `wasm-tools-net10`, but not in `SMTx.Desktop.slnf`.
- **Plain files, no server of ours.** The maintainer chose GitHub Pages, in the folder `SMTx` of `slazanger.github.io`. Every address in the page is relative, so any other folder works too.
- **Compiled beforehand.** The download is almost twice as large and the build takes six minutes, but the app starts in half the time and zooms evenly. Check builds without it.
- **Settings** are files in memory, copied to the browser's database (IndexedDB) every few seconds and when the player leaves. Only one tab at a time runs the app, because two would write over each other.
- **Tokens** are locked with a key that the browser made and never gives away, not even to the page. This is not the "encrypted file" that [decision 0011](0011-sign-in.md) rejects.
- **EVE's page comes back to `callback.html`** beside the app, in a tab of its own, which hands the answer to the app and closes itself.
- **A Content-Security-Policy** lets the page run only its own code and talk only to the sources of the app. A new source has to be added in `index.html`.
- **Fonts come along:** Inter for most languages, and Noto Sans for Japanese, Korean and Chinese, which is only loaded for those who use it. Choosing another language loads the page again.
- **What does not let web pages in is left out:** insurgencies, and what zKillboard knows about single pilots. A server that passes them on would have to be run and paid for.

## Alternatives

- **Not compiled beforehand.** Half the download, and good enough on a fast computer. The start takes twice as long, and zooming is uneven.
- **Asking the browser to keep a password** (Credential Management). Not in every browser, and it asks the player each time.
- **Another renderer in JavaScript.** Not needed.

## Consequences

- **All pages of `slazanger.github.io` count as one site to a browser**, those of other repositories too. A script in any of them could use the stored sign-ins. Put nothing there that is not trusted as much as the app, or give
  the app an address of its own.
- Whoever can change that repository can change the app for everybody at once, without a signature. Two-factor sign-in is a must.
- Deleting the data of the site in a browser deletes settings and sign-ins. Safari may do that by itself after seven days without a visit.
- GitHub Pages cannot send headers, so another site can show the app in a frame.
- We would look at this again if a source stops letting pages in.
