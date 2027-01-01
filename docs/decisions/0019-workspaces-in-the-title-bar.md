# 0019: Workspaces are also saved, named and brought back in the title bar

Status: Proposed
Date: 2026-12-27

## Context

[Decision 0018](0018-workspaces-of-the-player.md) let a workspace change only in the options. The redesign of the interface asks for the workspaces as tabs in the title bar, with saving, naming and bringing
back beside them, and for a set called Explore, Hunt, Intel, Travel and Strategic. Faction Warfare was added on 2027-01-01.

## Decision

- What 0018 says about trying things out stays: a change on the screen makes it Custom, and no workspace changes by itself.
- **The title bar has the same actions as the options**, on purpose and by a button: save what is on the screen into the workspace it came from, save it as a new one, rename, and bring back.
- "Strategic" is the old "Sovereignty" with another name. **Its saved ID stays `Sovereignty`**, so what players saved still works.
- Sizes of panels and the tabs in front are remembered for each workspace and do not count as a change.

## Alternatives

- **A new ID for Strategic.** Rejected: it would need a conversion and lose nothing but an odd word in a file.
- **Only in the options, as before.** Rejected: nobody finds it while arranging panels.

## Consequences

- Two places do the same. Both call `WorkspaceViewModel`, so a change goes there.
- Reconsider remembering sizes if players expect "bring back" to be needed for them.
