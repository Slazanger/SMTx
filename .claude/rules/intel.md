---
paths:
  - "src/SMTx.Core/**/Intel/**"
  - "src/SMTx.Core/**/Alerts/**"
  - "src/SMTx.Eve/ClientLogs/**"
  - "tests/**/Intel/**"
  - "tests/**/Alerts/**"
---

# Intel and alerts

- The parser in Core turns a line into typed parts (system, pilot, ship, gate, count, clear, no visual) and keeps the original text. Anything it does not
  recognise stays as text; never guess silently.
- A later message can add to an earlier report. Keep reports by ID so they can be updated, not as finished strings.
- SMT's text filters, danger zone and game log alerts are built on the same alert rules, not beside them. Rules use the injected `TimeProvider`.
- A quiet map must never look the same as a broken one. When a source stops or falls behind, say so on the map and in the data status.
- Keep the last hour of intel and kills with their times, so that rewind can replay them.
- Speech is a platform service behind an interface. Where it is missing, the alert falls back to its sound.
- Intel code goes in folders named `Intel`, alert rules in `Alerts`, so that this file loads.
