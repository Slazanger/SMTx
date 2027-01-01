# 0019: Workspaces can also be saved, renamed and reset from the title bar

Status: Proposed
Date: 2026-12-27

## Context

[Decision 0018](0018-workspaces-of-the-player.md) allowed workspaces to be changed only in the options. The interface redesign calls for workspaces as tabs in the title bar, with actions to save, rename and
reset next to them, and for a set called Explore, Hunt, Intel, Travel and Strategic. Faction Warfare was added on 2027-01-01.

## Decision

- What 0018 says about trying things out still applies: a change on the screen makes it Custom, and no workspace changes by itself.
- **The title bar has the same actions as the options**, each triggered deliberately with a button: save what is on the screen into the workspace it came from, save it as a new one, rename, and reset.
- "Strategic" is the old "Sovereignty" under a new name. **Its saved ID stays `Sovereignty`**, so players' saved workspaces still work.
- Sizes of panels and the tabs in front are remembered for each workspace and do not count as a change.

## Alternatives

- **A new ID for Strategic.** Rejected: it would need a conversion, and the only gain would be getting rid of an odd word in a file.
- **Only in the options, as before.** Rejected: nobody finds it while arranging panels.

## Consequences

- Two places do the same thing. Both call `WorkspaceViewModel`, so that is where to make changes.
- Reconsider remembering sizes if players expect to need a reset for them.
