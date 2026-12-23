---
name: port-feature
description: Port one feature from the old SMT app into SMTx. Use when asked to port, bring over, reimplement or match an SMT feature, or to work on a row of docs/feature-parity.md.
argument-hint: "[feature name from docs/feature-parity.md]"
---

# Port a feature

Carry over what the feature does for the player, not how SMT implemented it.

1. **Find the row** in `docs/feature-parity.md` and the phase it belongs to in `docs/PLAN.md`. If an earlier phase it
   depends on is missing, say so before starting.
2. **Learn the old behaviour.** Use the `legacy-analyst` agent when it spans several files. Read `docs/legacy-notes.md`
   for that area. Look for: inputs, rules, defaults, edge cases, settings, and what happens when data is missing.
3. **Sort what you found** into keep, fix (SMT bugs), and drop. Ask the user about anything in "drop", and about any change a
   current SMT user would notice. Add newly found traps to `docs/legacy-notes.md`.
4. **Write tests for the rules first**, from the behaviour in step 2. Where SMT has a test, port its cases.
5. **Build it through every layer**: Core rule, Eve source, Map layer or panel, setting. Leave no mock data behind.
6. **Check it.** Build, run all tests, then run the app and use the feature. Name the platforms you did not check.
7. **Update** `docs/feature-parity.md`, including anything left out on purpose.

Copying more than a trivial amount of SMT code? SMT is MIT licensed and has many contributors, so keep its copyright
notice. See the licence question in `docs/PLAN.md`; while that is open, ask first.
