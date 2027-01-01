# 0014: Facts belong to each character, and choices are shared

Status: Accepted
Date: 2026-12-26

## Context

Players run several characters at once, often in different alliances. The app kept a location, danger zone and route for each of them, took standings from the active one, and shared everything else.
Since 22 September 2026 only pilots of the alliance that holds a system may use its jump bridge ([patch notes 24.01](https://www.eveonline.com/news/view/patch-notes-version-24-01)), so a single list of bridges
for everybody gives wrong routes. How the app worked before, and what EVE provides about characters, is described in [several characters at once](../multiple-characters.md).

## Decision

- **Facts** about a character are tracked for each one, all the time: location, alliance, the jump bridges they may use, standings.
- **Choices** are shared, but a character can override a few of them: danger zone, alerts, ship and skill for jumps, and route options.
- Anything shown for one character says which one it is for. The active character can be seen, changed and pinned in the main window.
- Conflicting standings are shown as such. They are never averaged or merged.
- Who may use a bridge is worked out separately for each direction, from the owner of the system that the jump starts in. The result is not saved. The player can still turn a bridge off, for everybody.
- Where the owner is not known, routes use the bridge and say so.

This is being built in the slices listed in that document. Until the last one is done, route options stay shared as in [decision 0012](0012-routes-and-the-game.md).

## Alternatives

- **Everything follows one active character.** Little work, but all characters would still have to make do with one ship, one range and one set of route options.
- **Groups of characters** with their own settings, bridges and standings. This takes the most work to build and to set up, and is wrong as soon as a character changes alliance.
- **Asking the player** which bridges belong to which alliance. EVE publishes who holds a system, so this would be needless work.

## Consequences

- Access lists can shut out pilots of the right alliance. Only the managers of a list can read it, so a route can still include a bridge that refuses the pilot. The player can turn that bridge off.
- ESI updates a character's alliance once an hour, so a character who changes alliance gets the wrong bridges for up to two hours.
- If players ask for the same exceptions for many characters, groups are worth reconsidering.
