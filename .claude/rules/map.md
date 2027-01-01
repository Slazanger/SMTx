---
paths:
  - "src/SMTx.Map/**"
  - "tests/SMTx.Map.Tests/**"
---

# Map

The map is the product. It must stay smooth with every layer on.

- Pipeline: immutable app state → layers build draw items → camera transform → Skia. Nothing in this project references Avalonia.
- Each overlay (security, sovereignty, kills, intel, route, characters) is its own layer with its own cache.
  A change in one must not rebuild the others.
- Two layouts, schematic and geographic, chosen per map panel. Layers refer to systems by ID and get positions from the active layout; they never store or
  assume coordinates. Calculate distance from 3D positions, never from screen or layout positions.
- A warzone map has hand-drawn areas (decision 0025), which can have corners that point inwards: fill `AreaPieces`, never `Areas`.
- Follow decision 0004 for what a system shows: one lens value plus at most one extra, four zoom levels, a fixed place per kind of mark. A new mark needs
  a place and a zoom level, and must not cover or replace another.
- Hostiles, the player's characters and the active route show in every lens and at every zoom level.
- Constellations are a layer of their own, between regions and systems. Schematic layout: borders and names. Geographic layout: name and highlight only,
  because over half of the outlines there would enclose other constellations' systems. Build borders from each system's own area, not one shape
  around the group. Borders are lines, not fills.
- The background shows one thing at a time: sovereignty, standings, incursions or the lens's extra value. Keep it muted, and never the only way to read a value.
- A hostile badge sits at the top right of its system, or lower on the right side when the system's own name is above it. Names make room for neighbouring badges only
  where no name is lost by it.
- Kills sit at the top left, a gang at the bottom left, and the player's flag at the bottom right, below the place for hostiles.
- Square corners mean NPC stations, on dots, pills and cards alike. The number of stations is on the card's bar, below the value.
- The numbered pin of a stop sits above its system. Planned jumps have the same pins in the jump range colour, and route pins take priority over them. Wormhole and beacon signs are on the left. Jump ranges are drawn as corners around systems, never circles.
- Never create a UI control per star system. That is what made SMT's `RegionControl` 4,300 lines long.
- Draw bulk items (systems, gates, names) as cached `SKVertices` meshes, textured from an atlas. Not one draw call per item, and not
  `DrawPoints`: both missed 60 fps on a high-end GPU. Numbers are in decision 0001.
- Rebuild mesh positions whenever the zoom changes, so that lines and names stay sharp at a constant size. It takes about 2 ms for the whole map with
  every layer of phase 1, if the arrays are reused. Numbers are in docs/phase-1-results.md.
- Upload atlases once with `ToTextureImage`. A plain `SKImage` is copied to the GPU again on every frame.
- No managed allocation per frame in the draw path. Panning changes the camera transform only, never the meshes.
- Marks keep their size on screen, so `Declutter` works out, once per layout, the scale from which each mark fits. A new mark at a system goes through it, or into
  the box of a mark that does. Do not test for overlaps per frame.
- Redraw when something changes or animates. An idle map uses no CPU.
- Hit testing uses the same geometry as drawing, through a spatial index.
- Test layers by their draw items, not pixels. Keep a small number of rendered-image tests for the whole map.
- Text sizes differ between operating systems: Ubuntu has a wider font than Windows. Measure the text and make it fit, and run `check-ubuntu` before a push.
- Benchmark a change to the draw path before and after, and put both numbers in the PR.
