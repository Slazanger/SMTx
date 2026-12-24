---
paths:
  - "src/SMTx.Eve/**"
  - "tests/SMTx.Eve.Tests/**"
---

# EVE services

CCP can ban an app that ignores these. Check the current docs before changing request behaviour:
[rate limits](https://developers.eveonline.com/docs/services/esi/rate-limiting/),
[best practices](https://developers.eveonline.com/docs/services/esi/best-practices/),
[SSO](https://developers.eveonline.com/docs/services/sso/).

## ESI

- All requests go through one pipeline that sets the User-Agent and compatibility date, caches, and handles limits.
- Never request a resource before its `Expires` time. Send `If-None-Match` when an ETag is held.
- Limits are token buckets per route group: 2xx costs 2 tokens, 3xx 1, 4xx 5, 5xx 0. Read `X-Ratelimit-Remaining` and slow down
  before it runs out. On 429, wait for `Retry-After`.
- Routes without a bucket use the older error limit (`X-ESI-Error-Limit-Remain` and `-Reset`). Going over it returns 420 on **every** route.
- Do not retry 4xx responses automatically. 5xx: back off with jitter.
- Poll only for data that something visible or an enabled alert needs.
- User-Agent form: `SMTx/<version> (+https://github.com/Slazanger/SMTx-releases)`. Never put a player's details in it.

## Sign-in

- PKCE only; there is no client secret in this app. Verify `state`, and validate the token's `iss`, `aud` and `exp`.
- Store whatever refresh token each response returns: it may have changed.
- Tokens are stored through `ITokenStore`, backed by the operating system's credential store. Never in settings or plain files.
- The client ID is not in the source, and never in a log or the output of a build. The build compiles it in; a build without one asks the player ([decision 0011](../../docs/decisions/0011-sign-in.md)).
- Ask for a scope only when a feature that needs it is turned on.

## Every source

- One folder per source: `Esi`, `ZKillboard`, `EveScout`, `ClientLogs`. Its response types are `internal`; convert to Core types at the edge.
- Sources do not call each other. Core combines them. Each reports its status: live, stale, off or unavailable.

## Other sources

- zKillboard: read its current rules through the `zkillboard` MCP server, which serves documentation only. On a 404 at the live edge, wait at least six
  seconds and retry the same sequence. Read `sequence.json` only to start. Repeated 404s get the player's IP address blocked.
- After a gap, the kill feed reads the newest kills first and then back to where it stopped, half an hour at most.
- EVE-Scout: signatures for Thera and Turnur, observations for storms. Follow its `Cache-Control`.
- Insurgencies: `https://www.eveonline.com/api/warzone/insurgency` is EVE's website, not ESI, and is undocumented. Give it its own folder, poll it rarely,
  and expect its format to change without notice.
- Gate camps and roaming gangs are calculated in Core from kills already received. They never cause extra requests, and are shown as estimates.
- zKillboard, EVE-Scout and similar are run by volunteers. Honour `Retry-After` and cache headers, and identify the app honestly.
  No browser User-Agent strings and no HTML scraping without the site owner's agreement (SMT does both).
- Every source can disappear. Its failure must leave the rest of the app working and mark its data as stale.

## Log files

- Poll file length through an open handle; do not rely on `FileSystemWatcher` or directory listings, which miss appends to files EVE keeps open.
- Open with `FileShare.ReadWrite | FileShare.Delete`. Chat logs are UTF-16, game logs UTF-8: detect by byte order mark.
- Handle partial lines, and several clients writing the same intel channel at once.

## Tests

No test touches the network or a real EVE folder. Use recorded responses and log files with invented character names.
