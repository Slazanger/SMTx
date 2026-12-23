# 0010: ESI has a small client of our own

Status: Proposed
Date: 2026-12-23

## Context

The plan names EVEStandard, the library that SMT uses. Phase 3 needs about fifteen addresses of ESI, one pipeline for all of them, and exact control over caching,
ETags and both kinds of limit. ESI also changed its sovereignty addresses, and each app now has to name the date of the interface it was written for.

## Decision

`SMTx.Eve/Esi` holds our own client on top of `HttpClient`. It sets the User-Agent and the compatibility date (2026-11-19), keeps answers until they expire, and holds back before a limit
is reached. Answers are read with generated `System.Text.Json` code. No package is added.

## Alternatives

- **EVEStandard.** Has every address ready. We would still need the pipeline around it, wait for it after changes in ESI, and trust its JSON code to survive trimming.
- **A client generated from CCP's description.** Complete, but thousands of lines for fifteen addresses.

## Consequences

- Each new address costs a record and a method. Phase 4 needs two or three more.
- We have to follow CCP's changes ourselves, and move the date on purpose.
- Reconsider if a later phase needs many more addresses, such as fleets, mail or markets.
