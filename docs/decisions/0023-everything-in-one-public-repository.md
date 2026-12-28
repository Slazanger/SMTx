# 0023: Code, releases, website and problem reports are in one public repository

Status: Accepted
Date: 2026-12-28

## Context

[Decision 0013](0013-velopack-and-github-releases.md) put the releases into `Slazanger/SMTx-releases`, because the code was private and players could not open anything in its repository.
[Decision 0022](0022-browser-app.md) put the website into a folder of the repository `slazanger.github.io`.

The maintainer made `Slazanger/SMTx` public on 28 December 2026. No release was published before that, so no installed copy looks for updates anywhere yet. After the first release a move would be hard.

## Decision

- **Releases are in `Slazanger/SMTx`**, beside the code and the tag. The app looks for updates there, sends problem reports there, and names it to EVE's servers and others.
- **The Release workflow uses its own token**, which can only write to this repository and ends with the run. A person still publishes the draft.
- **The website comes from this repository** through GitHub Pages, with GitHub's own actions. The address stays `https://slazanger.github.io/SMTx/`, so the callback at EVE and what browsers have stored stay valid.
  A person starts it for a published release, and it takes the files of that release.
- **The install guide is [docs/installing.md](../installing.md)**, and the forms for problems are in `.github/ISSUE_TEMPLATE`. Nothing is copied by hand.
- `Slazanger/SMTx-releases` is no longer used.

The rest of decisions 0013 and 0022 stays as it is.

## Alternatives

- **Keep the second repository.** A page for players without code around it. But it needs a token that can publish releases and runs out, copies kept by hand, and two places for problems.
- **Keep the website in `slazanger.github.io`.** Works, but needs another token, and its history grows by up to 55 MB with every version.
- **Publish the website by itself with each release.** One step less, but then every beta would reach everybody who uses the website.

## Consequences

- The repository must stay public, under a name that still leads to it: installed copies ask there.
- Whoever can write to this repository can publish an app for every player. Two-factor sign-in and few people with access matter more than before.
- Everything here can be read by anybody, the history too. Secrets stay in GitHub's settings, and workflows for pull requests never get them.
- Other pages under `slazanger.github.io` still count as the same site to a browser (decision 0022).
