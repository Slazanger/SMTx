# 0014: Each character counts by its own facts, and choices are shared

Status: Accepted
Date: 2026-12-26

## Context

Players run several characters at once, often in different alliances. The app kept places, danger zones and routes for each of them, took standings from the active one, and shared everything else.
Since 22 September 2026 only pilots of the alliance that holds a system may use its jump bridge ([patch notes 24.01](https://www.eveonline.com/news/view/patch-notes-version-24-01)), so one list of bridges
for everybody gives wrong routes. How it was, and what EVE tells about characters, is in [several characters at once](../multiple-characters.md).

## Decision

- What is a **fact** about a character is found out for each, all the time: place, alliance, the jump bridges they may use, standings.
- What is a **choice** is shared, and a character can differ in a few: danger zone, alerts, ship and skill for jumps, and the options of routes.
- Whatever is shown for one character says for whom. The active character can be seen, changed and pinned in the main window.
- Standings that disagree are shown as such. They are never averaged or merged.
- Who may use a bridge is worked out from who holds the system the jump starts in, for each direction. It is not saved. The player can still turn a bridge off, for everybody.
- Where that is not known, routes use the bridge and say so.

It is built in the slices that the document lists. Until the last one, route options stay shared as in [decision 0012](0012-routes-and-the-game.md).

## Alternatives

- **Everything follows one active character.** Small, but one ship, one range and one set of route options would still have to do for all.
- **Groups of characters** with settings, bridges and standings of their own. The most to build and to set up, and wrong as soon as somebody changes the alliance.
- **Asking the player** which bridges belong to which alliance. EVE publishes who holds a system, so this would be work for nothing.

## Consequences

- Access lists can shut out pilots of the right alliance. Only managers of a list can read it, so a route can still have a bridge that refuses the pilot. The player turns that one off.
- ESI tells the alliance of a character once an hour, so somebody who changes it gets the wrong bridges for up to two hours.
- If players ask for the same exceptions for many characters, groups are worth another look.
