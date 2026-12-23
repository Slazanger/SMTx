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
- Never create a UI control per star system. That is what made SMT's `RegionControl` 4,300 lines long.
- Draw bulk items (systems, gates, names) as cached `SKVertices` meshes, textured from an atlas. Not one draw call per item, and not
  `DrawPoints`: both missed 60 fps on a high-end GPU. Numbers are in decision 0001.
- Upload atlases once with `ToTextureImage`. A plain `SKImage` is copied to the GPU again on every frame.
- No allocation per frame in the draw path. Panning changes the camera transform only, never the meshes.
- Redraw when something changes or animates. An idle map uses no CPU.
- Hit testing uses the same geometry as drawing, through a spatial index.
- Test layers by their draw items, not pixels. Keep a small number of rendered-image tests for the whole map.
- Benchmark a change to the draw path before and after, and put both numbers in the PR.
