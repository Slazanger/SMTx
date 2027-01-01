---
name: look-at-ui
description: Draw panels, windows and options of the app to pictures and look at them, without opening the app or touching the working tree. Use after changing a view, a theme or a text in one, before saying that it looks right.
---

# Look at the interface

1. Copy `.claude/skills/look-at-ui/Shots.cs` to your scratchpad and change what it shows. `TestApp` in `tests/SMTx.App.Tests/TestSetup.cs` is the app without a window, using the real map. For signed-in
   characters, kills or sovereignty, copy the setup from that panel's tests.
2. Draw the pictures. This takes about 15 seconds, and they are saved in `<scratchpad>/view/shots`:

   ```
   bash .claude/skills/look-at-ui/shots.sh <scratchpad>/view <scratchpad>/Shots.cs
   ```

3. Read the pictures. Look at a dark and a light theme, at the narrowest width the panel can have, and in German or Russian if texts changed.

It works on a copy, because the test setup has to do real drawing and other sessions may be building in the working tree. Never put `Shots.cs` into `tests/`.

For the map itself, use `tools/SMTx.MapCheck` (`pictures`, `region-pictures`). Pictures do not show hover, focus, docking or how the real window behaves: say what was not looked at in the running app.
