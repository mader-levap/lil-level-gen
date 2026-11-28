# Map generation: discussion notes

Reference record of design discussions about map generation. Decisions here feed `MAP.md` and the undertakings. Where `GENERATOR.md` contradicts `MAP-SCRATCHPAD.md`, the scratchpad wins; `GENERATOR.md` will be updated to match.

## Decisions

### D1. 1 m grid, walls on faces

- The map is a grid of **1x1x1 m cells**. The old 2x2x2 m cell and the "non-uniform repeating cells" idea from `GENERATOR.md` are dropped.
- A **cell** is 1 m³ of *space*: empty (air), solid, or occupied by a shaped feature (stairs, ramp...).
- A **face** is the boundary between two neighbouring cells. Walls, floor/ceiling slabs, railings and openings live on faces.
- Thickness is a property of the boundary type (e.g. interior partition ~0.12 m, exterior wall ~0.3 m, slab ~0.25 m). The mesh is centred on the grid line; the logical grid stays clean. A 1 m corridor ends up ~0.88 m clear, which is realistic.
- **Solid cells** remain for genuinely thick masses: castle walls, pillars, rock, chimney stacks. So: thin partitions on faces, thick masses as solid cells.
- **Each face is stored once.** A cell owns its -X, -Y and -Z faces; its +X/+Y/+Z faces belong to the neighbours. This removes the class of bugs where two copies of a shared wall disagree.
- **A face has two sides:** one structural type plus a finish for side A (towards minus) and side B (towards plus). A bathroom/bedroom wall is tiled on one side, wallpapered on the other. Theme boundaries show up exactly here, so morphers know where transition pieces are needed.
- Accepted trade-off: walls snap to whole metres (no 2.5 m rooms). A per-wall-run offset can be added later as an extension, not a rewrite.

### D2. Things that don't fit the grid

- **Openings** (doors, windows, arches, holes, vents) are separate objects: a rectangle of faces on one plane plus a kind, e.g. 1x2 door, 3x2 arch. Not per-face flags. A door is also a gameplay object that can carry a graph condition.
- **Stairs and ramps** are **features** covering a box of cells with a direction. A real storey (3 m rise) needs ~5 m run, so rise per cell is fractional; cells inside are marked as occupied by the feature, and the walkable surface height can be derived for validation and navmesh hints.
- **Furniture, props, entities** are not grid-snapped: world-space `Vector3` position plus **full rotation** (furniture on ceilings needs it), with an anchor cell or face for validation.
- **Openings work in any orientation:** trapdoors and holes are openings in a floor/ceiling slab (`Hatch`, `Hole`). The clear area is an inset in metres from the rectangle's edges, not wall-only sill/height.
- **Climbing aids are features, not openings:** ladders and ropes occupy a column of cells. An opening lets you *through* a boundary; a feature lets you *climb*. A ladder into an attic is a hatch (opening) plus a ladder (feature).
- **Drops are one-way:** a floor opening without a climbing aid can only be dropped through. Passages carry a direction (reusing `EnPassageDirection`), which maps naturally to one-way graph edges.
- **Diagonal / curved walls:** postponed. Cells get a shape value (`Full` only for now) so they can be added later.

### D3. Spaces and portals are first-class

Several degeneration ideas break Euclidean geometry: room bigger on the inside, "infinitely tall" room, corridor looping into itself. A single global grid can't hold these, so:

- `LilMap` contains one or more **spaces**, each with its own grid and coordinate frame.
- **Portals** link a face rectangle in one space to a face rectangle in another (or the same) space.
- At first there is exactly one space and no portals. The concept exists from day one because retrofitting it later would be painful.

### D4. sXarea tree replaces Area/Room/Cell

- One recursive area type instead of fixed `LilArea` → `LilRoom` layers; builder depth varies. "Room" is just a tag on a leaf.
- **Nesting** is the normal case: building → storey → flat → room are parent/child areas.
- **Overlapping** means siblings intersecting; mostly a degeneration effect (melted layouts, torture room cut into a flat).
- **Ownership rule:** bounding boxes may overlap freely, but **every cell has at most one owning leaf area**. An area's real shape is the set of cells it owns. A per-cell owner grid makes "which area/theme is this?" O(1).
- **Ownership is stored, not computed.** The per-cell owner is the source of truth for area shapes, so areas can be non-box (L-shaped flats) and morphers can reshape them cell by cell. "Child overrides parent, siblings by priority" is only the default rule builders use to fill it initially; an area's bounds are just its bounding box.
- **Unowned = void.** A cell with no owner is outside the playable map: no theme, no graph node, never reachable. Fine for empty space outside buildings and for filler mass (rock, soil). Must be owned: entity anchor cells, at least one side of every wall/slab face (so it has a theme), and every reachable cell. Walkable outdoor space (street, courtyard) is a real area.
- **Owner grid is separate from geometry.** Ownership exists before geometry (a planned area owns its volume while nothing is built), and most geometry consumers don't need it. Both grids share one generic chunked-grid implementation.
- The tree is kept in the final output: the editor needs it for debugging, morphers need it, the game can use it for ambience zones, lighting, local degeneration, monster territories and names ("Flat 3B").

### D5. Planned passages are the contract with the graph

- A higher-level builder declares **planned passages** between child areas: the two areas, rough location (face region or "anywhere on the shared boundary"), kind (door, open, stairs, crawl vent), required/optional, linked `LilEdge.Id`.
- Lower-level builders realise them as concrete openings, features or portals and record which.
- **Openings keep their own copy of locks** (solution POI ids). The game reads them from the door directly, map-only locks are possible, and one edge split into several doors can spread its conditions across them. The validator checks the copies against the graph.
- Traceability: graph node → areas, graph edge → passages → openings, `LilCondition` → lock on the opening, POI → entity, `RelSize` → owned volume. The map validator checks all of it, plus reachability on the actual cell/face grid.

### D6. Three layers

1. **Structure:** area tree, tags, planned passages. Builders work here.
2. **Geometry:** cells, faces, openings, features, with *meaning* (e.g. "interior wall, plaster finish"), not mesh names. Morphers and validation work here.
3. **Realization:** list of kit pieces to place: asset key, variant, transform, parameters, and the geometry element it came from. Generated from geometry.

### D7. The library picks asset keys

- The library outputs **logical asset keys** (e.g. `home.wall.plaster.straight`) and chooses variants. The consumer's AssetTranslator only maps keys to real assets.
- Reasons: variant choices stay deterministic and identical across Stride, Godot and Unity; transition pieces between themes need knowledge only the generator has.
- Asset knowledge comes from separate loadable theme data (`ThmThemes`/`ThmTheme`, JSON). For each asset the library needs: key and variants, which geometry element it fills (face, opening rectangle, feature box, free prop), footprint and pivot, placement rules (tiling, corner/end pieces, min/max span, mirroring).
- The full theme catalog and the realization pass are a **later undertaking**. UNDERTAKING_01 only defines the shape of a realization entry and the asset authoring conventions.

### D8. Asset authoring conventions (contract with art)

- 1 m module.
- Pivot at the cell or face corner (minimum corner).
- Z up, +Y forward.
- Decide early, even before the catalog exists, so assets are built to fit.

### D9. Data format details

- **Ids:** map objects use `int` ids in creation order (compact enough to store in the grid). Graph objects keep their `Guid`s.
- **Strings interned from the start:** keys, tags, theme and builder names are indices into one string table in `LilMap`.
- **Rotations:** `Quaternion`.
- **Format version:** not bumped on data changes for now. Saved-data compatibility matters only from Early Access on.

## Practical constraints

- **Size:** 300x150x18 is ~810k cells and ~2.4M faces. No object per cell: flat arrays of small structs, `ushort` indices into tables of types and finishes.
- **Sparse chunks** of 16³ so empty volume is free, and odd shapes (1-block crawl storeys, very tall rooms) stay cheap. Fits the binary serializer.
- **Step consistency:** `GENERATOR.md` requires valid data after every step. With fractal builders a step is naturally "expand one area", so an unexpanded area must be valid output too (e.g. drawn as a placeholder box). Areas carry a state for this.
- **Coordinates:** cell `(x, y, z)` covers `[x, x+1) × [y, y+1) × [z, z+1)` metres in its space. The floor slab of a cell is its -Z face. Z is up.

## Undertakings (proposed order)

1. **01: data structures.** `LilMap`, spaces, area tree, cells/faces/openings/features, passages, entities, realization entry shape, serialization, geometry validation.
2. **02: placeholder builder.** One hardcoded room; editor draws the geometry layer directly as grey boxes (faces as thin slabs, solid cells as cubes, openings as holes). No realization yet.
3. **03: map validator.** Reachability on the real grid; map ↔ graph consistency (nodes ↔ areas, edges ↔ passages, conditions ↔ locks, POIs ↔ entities). Early on purpose: everything later relies on it.
4. **04: builder framework.** `AMapBuilder` recursion, builder selection per area, planned passages, step-by-step expansion with valid output after each step.
5. **05: first real theme.** Home / apartment block, no degeneration.
6. **06: theme catalog and realization.** `Thm*` data and the pass turning geometry into asset keys.
7. **07: features.** Stairs, elevators, multiple storeys.
8. **08+: morphers and degeneration.** Natural → subtle unnatural → surreal; theme mixing and transition pieces; portals between spaces.
