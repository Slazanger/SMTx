---
name: record-decision
description: Record an architecture or product decision in docs/decisions. Use when a choice is hard to reverse, rejects a reasonable alternative, or changes an earlier decision.
---

# Record a decision

1. Check `docs/decisions/` for one that already covers it. Do not rewrite an accepted decision: add a new one and mark the old
   one `Superseded by NNNN`.
2. Create `docs/decisions/NNNN-short-title.md` with the next number:

   ```markdown
   # NNNN: Title that states the decision

   Status: Proposed | Accepted | Superseded by NNNN
   Date: YYYY-MM-DD

   ## Context
   What forced a choice, with facts and links.

   ## Decision
   What we do.

   ## Alternatives
   What else was realistic, and why not.

   ## Consequences
   What gets harder, and what would make us reconsider.
   ```

3. Status is `Proposed` until the user agrees. Only they can make it `Accepted`.
4. If it changes how code is written, update the matching file in `.claude/rules/` or `CLAUDE.md` too.
