# Throwaway tests

Code that answers one question each, for phase 0 of [the plan](../docs/PLAN.md). It is not part of SMTx: it is outside `SMTx.slnx`, has its own
build settings, and nothing in `src` may use it. The answers, and the steps to run each test, are in
[docs/phase-0-results.md](../docs/phase-0-results.md). Delete a test once its gaps are closed.

| Folder | Question |
|---|---|
| `map-speed` | Does the whole map draw at 60 frames a second while zooming? |
| `overlay` | Can a window stay on top, be see-through and let clicks pass? |
| `log-reading` | Do SMT's rules for reading EVE's logs hold on macOS and Linux? |
