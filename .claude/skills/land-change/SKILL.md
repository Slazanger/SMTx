---
name: land-change
description: Commit a finished change and, if asked, push it and follow the check on GitHub. Use when the user says "commit this", "push it" or "commit and push", or asks whether the run passed.
---

# Commit, push and follow the check

Do only the steps the user asked for: "commit this" is not "push it". Release tags are in `docs/releasing.md`.

## Commit

1. `git status` first. Several sessions often work in this folder at once. Commit only the files of your change, by path, never `git add -A`. If a file also has somebody else's changes, commit only your
   parts of it. Name what you left out, and never discard it. "Commit the working tree changes" means yours too, unless the user says all.
2. The tests passed on exactly this code. If not, run them. If `check-ubuntu` covers this kind of change, run that as well.
3. If players will notice the change, see whether `docs/release-notes.md` has a line for it. Once a version is tagged, its notes are closed: the next version gets its own heading above it. Lines begin with
   "New:", "Improvement:", "Changed:" or "Fixed:". If a line is missing, offer it; do not add it unasked.
4. The message is one short sentence in natural English, as a native speaker would write it: see "Natural English" in `.claude/rules/language.md`. Do not copy the style of older messages in `git log`.
   Say what is different for the player or, if nothing is, for the code: "Define each panel ID in one place", not "Name the ID of every panel once". No attribution lines.

## Push

1. `git fetch`, then look at `git log origin/main..main`. Commits from other sessions are pushed too: name them.
2. Push `main`. Never push a `claude/` or `worktree-` branch.
3. Follow the check in the background until it is done, about ten minutes, and tell the user the result. A newer push cancels the run of an older one, so follow the newest.

   ```
   gh run list --workflow Check --commit <full hash> --json databaseId,status,conclusion
   gh run watch <id> --exit-status --interval 30 > /dev/null; echo $?
   ```

   A run can take a few seconds to appear in the list. If Git Bash does not find `gh`, it is in `/c/Program Files/GitHub CLI`.
4. If it failed, read why: `gh run view <id> --log-failed | grep -aE "failed|error"`. Then reproduce it here: `check-ubuntu` for Ubuntu, `dotnet run --project tools/SMTx.Build -- test` for Windows.
   Before the next push, check whether the last run on `main` had already failed.

`gh` is signed in as the maintainer. Use it to read. Starting or repeating a workflow, and anything with releases, secrets, issues or pull requests, only when the user asks for it.
