# 0012: Routes use SMT's costs, and changes are set in the game automatically

Status: Proposed
Date: 2026-12-23

## Context

SMT players know which routes SMT chooses and expect the same ones here. Some of SMT's shortcuts are wrong in today's game. SMT also sends every route change to the game, which is
the only thing either app changes there.

## Decision

- Gate routes and capital routes use SMT's costs. The tests compare them with a file of 154 routes produced by SMT's own code (`smt-routes.txt`).
- Thera counts as a system on the route, so going through it takes two jumps. SMT treats all its exits as directly connected.
- Zarzakh is off until the player turns it on. After entering through one of its gates, nobody can leave through another for six hours.
- A wormhole is used only if the chosen ship size fits, and only until it closes. SMT ignores both.
- Avoiding danger is optional, and the alternative route is always offered beside it. Danger adds a cost rather than blocking a system, so a route never becomes absurd.
- Avoided systems, constellations and regions are in one list, shared by gate routes and jump routes.
- A change is set in the game once 0.7 seconds have passed without another, for characters that allowed it. This is on by default, as in SMT, and can be turned off.
- A route that does not start at the character's location is only a plan. It goes into the game only when the player presses the button.
- Each EVE permission is requested separately. Waypoints and the search for jump bridges are off until the player ticks them.

## Alternatives

- **Setting routes in the game only with a button.** Safer, but every SMT player would miss it.
- **Using ESI's own route service.** It does not know about jump bridges, wormholes or danger, and every change would need a request.
- **Route options for each character**, as in SMT. The panel would have to say whose options it shows. Left out until players ask for it.

## Consequences

- Characters that signed in during phase 3 have to sign in again to set waypoints, and the EVE application needs three more scopes.
- Route options are the same for all characters, unlike in SMT. Since [decision 0014](0014-characters-by-their-own-facts.md) a character can have their own options.
