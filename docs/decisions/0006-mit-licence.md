# 0006: SMTx uses the MIT licence

Status: Accepted
Date: 2026-12-23

## Context

This repo started under CC0, which gives up all rights. SMT is under MIT and has about 25 contributors. MIT lets anyone reuse their code, but only with its
copyright notice kept, so it could not be placed here under CC0.

## Decision

SMTx is under the MIT licence, the same as SMT.

- SMT code may be copied where that is better than rewriting it. [Decision 0001](0001-stack-and-approach.md) still applies: port rules and tests, not structure.
- The first change that copies SMT code also adds SMT's notice, `Copyright (c) 2023 Slazanger`, to `LICENSE`. Its commit message says which SMT file and commit
  the code came from.

## Alternatives

- **Stay with CC0.** No SMT code could ever be copied without asking each contributor.
- **GPL.** Would keep modified versions open, but is stricter than SMT has been with its own users and contributors.

## Consequences

- MIT covers what SMT's authors made, not material they took from elsewhere. Check where a data file came from before copying it: SMT's region layouts started from
  Dotlan's maps, and SMTx uses CCP's instead ([decision 0002](0002-data-sources.md)).
- Versions already received under CC0 stay under CC0 for whoever has them.
- Published packages must carry this licence and those of the libraries inside them. That is part of phase 7.
