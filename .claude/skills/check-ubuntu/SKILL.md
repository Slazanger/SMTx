---
name: check-ubuntu
description: Run the tests on Ubuntu in WSL before a push, or find out why the Check workflow failed there. Use when a change touches how the map draws, the size or place of text, files and paths, or when Ubuntu fails and Windows passes.
argument-hint: "[projects, such as Map App]"
---

# Check on Ubuntu

GitHub checks every push on Windows and Ubuntu. Ubuntu has a wider font (DejaVu Sans), so names and boxes that fit on Windows can overlap or be left out there.
Testing on Windows with that font is not enough: it has missed a failure before.

```
bash .claude/skills/check-ubuntu/run.sh <scratchpad>/ubuntu            # all projects, about 70 seconds
bash .claude/skills/check-ubuntu/run.sh <scratchpad>/ubuntu Map App    # only these
```

It copies the working tree, including uncommitted changes, builds it for Linux and runs it in WSL. Reuse the same folder to make the next build faster. The output of each build is in `build-<project>.txt` there.

- It needs WSL with a distribution that has the DejaVu fonts. .NET does not have to be installed there.
- To check an older commit, make a worktree of it and run the script there, if that commit has it.
- When a name does not fit, fix the drawing. Do not loosen the test's limits.
- Tests that need a Linux desktop are skipped. Say so when the change is about the overlay.
