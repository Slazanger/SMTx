# 0012: Routes cost what they cost in SMT, and changes go into the game by themselves

Status: Proposed
Date: 2026-12-23

## Context

SMT players know which way SMT takes and expect the same one here. Some of SMT's shortcuts are wrong in today's game. SMT also sends every change of a route to the game, which is
the only thing either app changes there.

## Decision

- Gate routes and capital routes use SMT's costs. A file of 154 routes that SMT's own code gave (`smt-routes.txt`) is compared in the tests.
- Thera is a system on the way, so going through it is two jumps. SMT joins all its exits as one.
- Zarzakh is off until the player turns it on. Its gates let nobody out through another one for six hours.
- A wormhole is used only if the chosen ship size fits, and only until it closes. SMT ignores both.
- Going round danger is a choice, and the other way is always offered beside it. Danger is a price, not a wall, so a route never becomes absurd.
- Avoided systems, constellations and regions are one list for gate routes and for jumps.
- A change is set in the game after 0.7 seconds of calm, for characters that allowed it. This is on by default, as in SMT, and can be turned off.
- A route that starts somewhere else than where the character is, is only a plan. It goes into the game only when the player presses the button.
- Every permission in EVE is asked for on its own. Waypoints and the search for jump bridges are off until the player ticks them.

## Alternatives

- **Setting routes in the game only with a button.** Safer, but every SMT player would miss it.
- **Routing by ESI's own route service.** It knows no jump bridges, wormholes or danger, and each change would be a request.
- **Route options for each character**, as in SMT. The panel would have to say whose options it shows. Left out until players miss it.

## Consequences

- Characters that signed in during phase 3 have to sign in again to set waypoints, and the EVE application needs three more scopes.
- Route options are the same for all characters, unlike in SMT. Since [decision 0014](0014-characters-by-their-own-facts.md) a character can have their own.
