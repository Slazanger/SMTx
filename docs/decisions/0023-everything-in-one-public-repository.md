# 0023: Code, releases, website and problem reports are in one public repository

Status: Accepted
Date: 2026-12-28

## Context

[Decision 0013](0013-velopack-and-github-releases.md) put the releases in `Slazanger/SMTx-releases`, because the code was private and players could not open anything in its repository.
[Decision 0022](0022-browser-app.md) put the website in a folder of the repository `slazanger.github.io`.

The maintainer made `Slazanger/SMTx` public on 28 December 2026. No release was published before that, so no installed copy looks for updates anywhere yet. Moving would be hard after the first release.

## Decision

- **Releases are in `Slazanger/SMTx`**, next to the code and the tag. The app looks for updates there, sends problem reports there, and identifies itself with that address to EVE's servers and others.
- **The Release workflow uses its own token**, which can only write to this repository and expires when the run ends. A person still publishes the draft.
- **The website comes from this repository** through GitHub Pages, with GitHub's own actions. The address stays `https://slazanger.github.io/SMTx/`, so the callback registered with EVE and the data stored in browsers stay
  valid. A person starts the workflow for a published release, and it uses the files of that release.
- **The install guide is [docs/installing.md](../installing.md)**, and the forms for problems are in `.github/ISSUE_TEMPLATE`. Nothing is copied by hand.
- `Slazanger/SMTx-releases` is no longer used.

The rest of decisions 0013 and 0022 still applies.

## Alternatives

- **Keep the second repository.** A page for players without code around it. But it needs a token that can publish releases and expires, copies kept up to date by hand, and two places for problem reports.
- **Keep the website in `slazanger.github.io`.** Works, but needs another token, and its history grows by up to 55 MB with every version.
- **Publish the website automatically with each release.** One step fewer, but then every beta would reach everybody who uses the website.

## Consequences

- The repository must stay public, under a name that still leads to it, because installed copies look for updates there.
- Anyone who can write to this repository can publish an app to every player. Two-factor sign-in and keeping the number of people with access small matter more than before.
- Everything here can be read by anybody, including the history. Secrets stay in GitHub's settings, and workflows for pull requests never get them.
- Other pages under `slazanger.github.io` still count as the same site to a browser (decision 0022).
