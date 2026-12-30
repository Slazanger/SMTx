---
name: check-ubuntu
description: Run the tests on Ubuntu in WSL before a push, or find out why the Check workflow failed there. Use when a change touches how the map draws, the size or place of text, files and paths, or when Ubuntu fails and Windows passes.
argument-hint: "[projects, such as Map App]"
---

# Check on Ubuntu

GitHub checks every push on Windows and Ubuntu. Ubuntu has a wider font (DejaVu Sans), so names and boxes that fit on Windows can overlap or be left out there.
A trial on Windows with that font is not enough: it has missed a failure.

```
bash .claude/skills/check-ubuntu/run.sh <scratchpad>/ubuntu            # all projects, about 70 seconds
bash .claude/skills/check-ubuntu/run.sh <scratchpad>/ubuntu Map App    # only these
```

It copies the working tree, with changes that are not committed, builds it for Linux and runs it in WSL. Use the same folder again: the next build is faster. The output of each build is in `build-<project>.txt` there.

- It needs WSL with a distribution that has the DejaVu fonts, but no .NET in it.
- To check an older commit, make a worktree of it and run the script there, if that commit has it.
- When a name does not fit, fix the drawing. Do not raise what the test allows.
- Tests that need a Linux desktop are skipped. Say so when the change is about the overlay.
