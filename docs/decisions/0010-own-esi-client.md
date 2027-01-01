# 0010: We use our own small ESI client

Status: Proposed
Date: 2026-12-23

## Context

The plan names EVEStandard, the library that SMT uses. Phase 3 needs about fifteen ESI endpoints, one pipeline for all of them, and exact control over caching,
ETags and both kinds of limit. ESI also changed its sovereignty endpoints, and each app now has to state the date of the API version it was written for.

## Decision

`SMTx.Eve/Esi` holds our own client on top of `HttpClient`. It sets the User-Agent and the compatibility date (2026-11-19), caches responses until they expire, and slows down before a limit
is reached. Responses are read with generated `System.Text.Json` code. No package is added.

## Alternatives

- **EVEStandard.** Already covers every endpoint. We would still need the pipeline around it, would have to wait for it to catch up after ESI changes, and would have to trust its JSON code to survive trimming.
- **A client generated from CCP's description.** Complete, but thousands of lines for fifteen endpoints.

## Consequences

- Each new endpoint takes a record and a method. Phase 4 needs two or three more.
- We have to keep up with CCP's changes ourselves, and update the date deliberately.
- Reconsider if a later phase needs many more endpoints, such as fleets, mail or markets.
