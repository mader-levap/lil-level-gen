# UNDERTAKING_01: Map data structures

Define the data structures holding everything the map generator produces, all reachable from `LilMap`. This is the starting format; later undertakings extend it.

Design background and decisions: `MAP-NOTES.md` (referenced below as D1..D9).

## Status

- DRAFT: design proposal, not yet reviewed. No code written.

## Goals

- Settle on paper every concept the map needs (spaces, area tree, cells, faces, openings, features, passages, portals, entities, realization), so later undertakings extend rather than rewrite.
- Implement in code only the subset UNDERTAKING_02 needs to produce and render a simple room.
- Keep it compact enough for ~1M cells per map, deterministic, and serializable through the existing binary world serializer.

## Non-goals

- Any real builder or generation logic (UNDERTAKING_02 and later).
- Theme catalog (`Thm*`) and the realization pass (later undertaking; D7).
- Map ↔ graph validation and grid reachability (UNDERTAKING_03).
- Diagonal/curved walls, per-wall offsets (D1, D2).

## Scope

| Concept | Defined here | Implemented here | Used from |
|---|---|---|---|
| Primitives (`LilBox`, axis, face addressing) | yes | yes | 01 |
| `LilMap`, `LilSpace` | yes | yes (one space) | 01 |
| Chunked grid: cells, faces, owner | yes | yes | 01 |
| Boundary types, finishes (tables) | yes | yes | 01 |
| Openings | yes | yes | 01 |
| Area tree (`LilMapArea`) | yes | yes (flat is enough) | 01 |
| Entities | yes | yes | 01 |
| Realization entry (`LilPiece`) | yes | type only, list empty | 06 |
| Features (stairs, ramps) | yes | type only, list empty | 07 |
| Planned passages | yes | type only, list empty | 04 |
| Portals | yes | type only, list empty | 08+ |
| Serialization | yes | yes | 01 |
| Geometry validation (structural checks) | yes | yes | 01 |

"Type only" means the record exists, is serialized, and its list stays empty; no logic uses it yet.

## Conventions

- **Units:** cells are 1 m. World-space values (`Vector3`) are in metres.
- **Axes:** Z up, X right, Y far (same as `LilPoint` / `EnDimension`).
- **Cell coordinates:** cell `(x, y, z)` covers `[x, x+1) × [y, y+1) × [z, z+1)` metres in the frame of its space. Coordinates may be negative.
- **Boxes:** `LilBox` = `Min` (inclusive) + `Size` (cells, all > 0). `Max` = `Min + Size` (exclusive).
- **Face ownership:** a cell owns its -X, -Y, -Z faces. Face `(cell, axis)` is the boundary between `cell` and `cell - 1` along `axis`. The floor slab of a cell is its `(cell, Z)` face; its ceiling is the `(cell + Z, Z)` face.
- **Face sides:** side A faces the minus direction (cell `cell - 1`), side B faces the plus direction (`cell` itself).
- **Identifiers:** map objects use `int` ids, assigned by the generator in creation order starting at 1, with 0 meaning "none" (deterministic, compact, cheap to store in the grid; see Map root). Graph references use the existing `Guid`s.
- **Strings are interned:** map objects never hold a `string` directly. Every key, tag, theme or builder name is an `int` index into `LilMap.Strings`. Index 0 is the empty string (= "none").
- **Rotations:** `System.Numerics.Quaternion` everywhere (exact, engine-neutral).
- **Collections:** lists ordered by id; nothing depends on dictionary or hash-set order.

## Proposed data structures

Names follow existing conventions (`Lil*` result types, `En*` enums). All proposals; to be refined in review.

### Primitives (`Data/Utils/Geometry`)

- `LilBox(LilPoint Min, LilPoint Size)`: readonly record struct. `Contains`, `Intersects`, `Max`, `Volume`.
- `LilFaceRef(LilPoint Cell, EnDimension Axis)`: readonly record struct addressing one face.
- `LilFaceRect`: a rectangle of faces on one plane: `Axis` (plane normal), `Plane` (coordinate along the axis), `Min` and `Size` in the two other axes. Used by openings, passages and portals. Works for vertical planes (walls) and horizontal ones (floors, ceilings).
- **In-plane axes U, V:** fixed order of the two axes lying in a face plane. Normal X: U = Y, V = Z. Normal Y: U = X, V = Z. Normal Z: U = X, V = Y. So on walls V is always up.
- `LilInset(float MinU, float MinV, float MaxU, float MaxV)`: readonly record struct. Margins in metres measured inwards from the four edges of a `LilFaceRect`, all ≥ 0. Describes the clear area inside the rectangle in any orientation.

### Map root

```
LilMap
  Strings:       List<string>            // interned strings; index 0 = ""
  Spaces:        List<LilSpace>
  Areas:         List<LilMapArea>        // whole tree, flat list, parent/child by id
  BoundaryTypes: List<LilBoundaryType>   // table indexed by LilFace.BoundaryType
  Finishes:      List<LilFinish>         // table indexed by LilFace.FinishA/B and LilCell.Material
  Openings:      List<LilOpening>
  Features:      List<LilFeature>        // empty in 01
  Passages:      List<LilPassage>        // empty in 01
  Portals:       List<LilPortal>         // empty in 01
  Entities:      List<LilEntity>
  Pieces:        List<LilPiece>          // realization layer; empty in 01
```

**Zero means "none".** Cells, faces and owner entries are plain structs in large arrays, so their reference fields can't be null. Every new chunk is zero-filled, and reads of missing chunks return zeros. So 0 must mean "nothing here" in every such field. Then a zeroed cell is empty, a zeroed face is open, a zero owner is void, and `StrId` 0 is `""`, with no fill pass and no nullable fields doubling the size. The rule has two parts:

1. **Lookup tables** (`BoundaryTypes`, `Finishes`, `Strings`) are indexed by position, and an entry's `Id` equals its index. Entry 0 always exists and is the fixed "none" entry: a boundary type of kind `None`, a "no finish" finish, and `""`.
2. **Object lists** (`Spaces`, `Areas`, `Openings`, `Features`, `Passages`, `Portals`, `Entities`) are referenced by `Id`. (`Pieces` are output only, never referenced, so they have no `Id`.) Ids start at 1, so id 0 means "none". There is no placeholder at position 0, and an empty list is valid. Ids have no gaps, so an object's `Id` is its index + 1, which gives O(1) lookup.

Enums used in these structs put their "nothing" member at value 0 (e.g. `EnCellFill.Empty = 0`, `EnBoundaryKind.None = 0`).

`Strings` is filled through an intern helper: a string gets the next index on first use, so order follows first use and is deterministic. The lookup dictionary behind the helper is not serialized; it is rebuilt from the list on load. In the sketches below, `StrId` means `int` index into `Strings`.

### Space and grid

- `LilSpace`: one self-contained coordinate frame with its own grids (D3). Normal maps have one; non-Euclidean tricks add more, joined by portals.
- `LilChunkGrid<TChunk>`: generic sparse grid of 16³ chunks. Owns chunk addressing, allocation on first write and ordering; knows nothing about what a chunk holds. Shared by both grids below, so the addressing code exists once.
- `LilGeometryChunk`: geometry layer of one chunk: cells and the faces they own.
- `LilOwnerChunk`: structure layer of one chunk: which leaf area owns each cell.

```
LilSpace
  Id:       int
  Bounds:   LilBox                           // cells in use; grows as builders write
  Geometry: LilChunkGrid<LilGeometryChunk>   // what physically exists
  Owners:   LilChunkGrid<LilOwnerChunk>      // how builders divided the space

LilChunkGrid<TChunk>       // sparse, chunked
  ChunkSize = 16           // constant; 16³ = 4096 cells per chunk
  Chunks: sorted by chunk coordinate (never hash order)
  TryGet chunk, GetOrCreate chunk, local index helpers

LilGeometryChunk
  Origin: LilPoint         // chunk coordinate × ChunkSize
  Cells:  LilCell[4096]
  Faces:  LilFace[3 × 4096] // -X, -Y, -Z face of each cell

LilOwnerChunk
  Origin: LilPoint
  Owner:  int[4096]        // owning leaf area id; 0 = none
```

- Index inside a chunk: `x + y·16 + z·256` (local coordinates).
- Chunks are allocated on first write, independently in each grid. Reads of missing chunks return default (empty cell, no face, no owner).
- Ownership is usually written long before geometry: a planned area owns its volume while nothing is built there yet. Keeping it in its own grid means that costs only owner chunks (16 KB each), not geometry chunks.
- `LilOwnerChunk` starts as a plain `int` per cell. A compact encoding (single value for a chunk with one owner, or a small per-chunk list of owners plus short per-cell indices) can come later without changing the API.
- The +X/+Y/+Z faces of a box at its maximum edge live in the neighbouring chunk; writing them may allocate a geometry chunk that holds only faces. Accepted.
- Access goes through `LilSpace` helpers (get/set cell, face, owner), so callers never touch chunks directly.

### Cell and face

- `LilCell`: what fills one 1 m³ of space: air, solid mass (thick walls, pillars, rock) or part of a feature (D1).
- `LilFace`: thin boundary between two neighbouring cells: wall, slab, railing or nothing, with a finish on each side and an optional opening cut into it (D1).

```
LilCell (struct)
  Fill:     EnCellFill    // Empty, Solid, Feature
  Shape:    EnCellShape   // Full only, for now (D2)
  Material: ushort        // finish of a solid cell, index into Finishes
  Feature:  int           // feature id when Fill == Feature; 0 otherwise

LilFace (struct)
  BoundaryType: ushort    // index into BoundaryTypes; 0 = open (no boundary)
  FinishA:      ushort    // side facing minus
  FinishB:      ushort    // side facing plus
  Opening:      int       // opening id cutting this face; 0 = none
```

Target size: a few bytes per cell and per face, so a 300×150×18 map stays in the tens of MB in memory at worst.

### Tables

- `LilBoundaryType`: describes one kind of structural boundary (what it is, how thick). Faces refer to it by index, so the grid stays small.
- `LilFinish`: describes one surface finish (plaster, tile, brick...). Used for face sides and solid cells.

```
LilBoundaryType
  Id:        ushort
  Kind:      EnBoundaryKind   // None, Wall, Slab, Railing (more later)
  Thickness: float            // metres, centred on the grid plane
  Key:       StrId            // semantic key, e.g. "wall.interior", "slab.concrete"

LilFinish
  Id:  ushort
  Key: StrId                  // semantic key, e.g. "plaster.white", "tile.bathroom"
```

These are semantic (geometry layer, D6), not mesh names. Theme data will later map them to asset keys.

### Openings

- `LilOpening`: a hole through a rectangle of faces in a wall, floor or ceiling, such as a doorway, window, arch, vent or trapdoor (D2). It is also where graph locks end up, since a locked door is an opening with conditions.

```
LilOpening
  Id:      int
  SpaceId: int
  Rect:    LilFaceRect        // e.g. 1×2 door, 3×2 arch, 1×1 trapdoor in a slab
  Kind:    EnOpeningKind      // Doorway, Window, Arch, Hole, Vent, Hatch
  Inset:   LilInset           // clear area inside Rect; see below
  PassageId: int              // 0 = not linked yet
  Locks:   List<Guid>         // solution POI ids required (mirrors LilCondition); empty = open; sorted ascending
```

- `Locks` is the opening's own copy, not a reference resolved through the graph:
  - the game reads what a door needs from the door itself;
  - map-only locks (not in the graph, e.g. degeneration or a locked dead-end closet) are possible;
  - when one graph edge becomes several openings in a row, each can carry part of the lock.
- The copy can drift from the graph, so the map validator (UNDERTAKING_03) checks that for openings linked to a graph edge, their locks together equal the edge's conditions.

- Every face of `Rect` has `Opening == Id`. The face keeps its boundary type, so the mesh layer knows it is a doorway in a wall or a hatch in a slab.
- `Inset` examples: window sill and lintel are `MinV` and `MaxV`; door jambs are `MinU` and `MaxU` (0.1 each gives a 0.8 m door in a 1 m rectangle); a trapdoor frame uses all four.
- An opening only lets the player *through* a boundary. Climbing between levels needs a feature as well (ladder, rope); a floor opening without one can only be dropped through (see passages).

### Features (type only)

- `LilFeature`: geometry spanning a box of cells that a plain cell can't express: stairs or ramps with fractional height per cell, or climbing aids such as ladders and ropes (D2).

```
LilFeature
  Id:        int
  SpaceId:   int
  Kind:      EnFeatureKind    // Stairs, Ramp, Ladder, Rope (Pole etc. later)
  Box:       LilBox
  Direction: EnDir?           // cardinal only; meaning depends on Kind, see below
```

- Every cell in `Box` has `Fill == Feature` and `Feature == Id`.
- `Direction` per kind:
  - `Stairs`, `Ramp`: direction of ascent; required.
  - `Ladder`: the wall it is attached to (e.g. `N` = on the +Y face of the column); `null` = free-standing.
  - `Rope`: `null` (hangs free).
- Ladders and ropes are usually a column of cells (`Box` 1×1×N). Combined with a `Hatch` or `Hole` opening they form a vertical passage, e.g. a ladder up into an attic; without an opening they reach a ledge or go down a shaft.

### Area tree

- `LilMapArea`: one sXarea (building, storey, flat, room...) in the builder hierarchy (D4). Carries theme, tags and graph links, and records which builder handles it and how far it got.

```
LilMapArea
  Id:          int
  ParentId:    int            // 0 = root
  Depth:       int            // 0 for roots
  Priority:    int            // resolves overlapping siblings; higher wins
  SpaceId:     int
  Bounds:      LilBox         // bounding box of the area; its real shape is the cells it owns
  Theme, Subtheme, Zone: StrId
  Builder:     StrId          // builder that expanded / will expand it
  Seed:        ulong          // derived deterministically
  Tags:        List<StrId>    // "storey", "stairwell", "flat", "bathroom", "entrance"...; sorted ascending
  GraphNodeIds: List<Guid>
  ChildIds:    List<int>
  State:       EnAreaState    // Planned, Expanded, Finalized
```

- **Ownership is stored data and the source of truth** for an area's shape (D4). Each cell is owned by at most one leaf area, recorded in `LilSpace.Owners`. This allows non-box shapes (L-shaped flats, cut-off corners) and lets morphers change shapes cell by cell.
- **Unowned = void.** Owner 0 means the cell is outside the playable map: no theme, no graph node, never reachable by the player. Allowed for empty space outside buildings and for solid filler mass (rock around a cave, soil around a basement). Required to be owned:
  - every entity's anchor cell;
  - at least one side of every face with a boundary, so every wall or slab has an area (and theme) on at least one side; an exterior wall takes the theme of its owned side;
  - every cell the player can reach (checked in UNDERTAKING_03, where reachability lives).
- Walkable outdoor space (street, courtyard) is therefore a real area, not void.
- **Default fill rule:** when a builder creates child areas from boxes, it fills ownership with the rule child overrides parent, siblings resolve by `Priority`, ties by lower `Id`. After that, builders and morphers may edit ownership directly; nothing recomputes it from the tree.
- When a leaf is expanded, its cells are reassigned to its new children, so only leaves ever appear in `Owners`.
- A parent area owns no cells directly; its shape is the union of its descendants' cells.
- An area in state `Planned` is valid output: renderers may draw its bounds as a placeholder box.

### Passages (type only)

- `LilPassage`: a declared connection between two areas, planned by a parent builder and later realised by child builders (D5). It ties a graph edge to the openings, features or portals that implement it.

```
LilPassage
  Id:          int
  AreaA, AreaB: int
  Region:      LilFaceRect?   // null = anywhere on the shared boundary
  Kind:        EnPassageKind  // Door, Open, Stairs, Vent, Climb, Drop, Portal
  Direction:   EnPassageDirection  // Bidirectional or OneWay (AreaA → AreaB); reuses the graph enum
  Required:    bool
  GraphEdgeId: Guid?          // null = not from the graph (purely architectural)
  State:       EnPassageState // Planned, Realized
  OpeningIds, FeatureIds, PortalIds: List<int>  // what realised it
```

- `Climb`: vertical passage using a ladder or rope, usually through a `Hatch` or `Hole`. Bidirectional.
- `Drop`: floor opening without a climbing aid. Always `OneWay`, from the upper area down; it fits one-way graph edges naturally.
- When `GraphEdgeId` is set, `Direction` must match the edge's direction.

### Portals (type only)

- `LilPortal`: a seamless link between two face rectangles, in different spaces or in distant parts of one space (D3). Used for non-Euclidean degeneration.

```
LilPortal
  Id:            int
  From, To:      (SpaceId, LilFaceRect)  // same size and orientation
  Bidirectional: bool
```

### Entities

- `LilEntity`: anything placed freely rather than snapped to the grid, such as furniture, props, spawn points, markers and the physical form of graph POIs (D2).

```
LilEntity
  Id:        int
  Kind:      EnEntityKind     // Marker, Prop, Spawn, Poi (more later)
  Key:       StrId            // semantic / asset key
  SpaceId:   int
  Position:  Vector3          // world space within the space, metres
  Rotation:  Quaternion       // full rotation (D2)
  Anchor:    LilPoint         // cell used for validation and ownership
  AreaId:    int
  PoiId:     Guid?            // graph POI this entity realises
```

### Realization entry (type only)

- `LilPiece`: one mesh the consumer should place, given as an asset key and transform (D6, D7). It is the output layer that engines read, generated from the geometry.

```
LilPiece
  AssetKey:  StrId            // e.g. "home.wall.plaster.straight"
  Variant:   int
  SpaceId:   int
  Position:  Vector3
  Rotation:  Quaternion
  Scale:     Vector3          // 1 unless the asset allows stretching
  Source:    reference to the geometry element (face, opening, feature, cell, entity)
```

Asset authoring conventions (D8): 1 m module, pivot at the minimum corner of the cell/face, Z up, +Y forward.

## Validation in this undertaking

Structural checks only (graph consistency and reachability are UNDERTAKING_03):

- Table indices on cells and faces are in range.
- Every `StrId` is in range of `Strings`; `Strings[0]` is empty and no string appears twice.
- Lookup tables have their "none" entry at index 0 and `Id == index`; object lists have `Id == index + 1`.
- `Fill == Feature` ⇔ `Feature != 0`, and the feature box contains the cell.
- Every face of an opening's rect references that opening and has a non-`None` boundary type; no other face references it.
- Opening `Inset` values are ≥ 0 and leave a positive clear area (`MinU + MaxU` < rect U size, `MinV + MaxV` < rect V size).
- Feature `Direction` is set for `Stairs`/`Ramp` and cardinal whenever set.
- Area tree: ids unique, parent/child links consistent, no cycles, `Depth` matches.
- Every owner id in `Owners` is an existing leaf area of that space.
- Every area's `Bounds` contains all cells owned by it and its descendants, and a child's `Bounds` lies within its parent's.
- Every face with a non-`None` boundary type has an owned cell on at least one side.
- Entity anchors lie inside the space bounds and in an owned cell; `Position` lies inside the anchor cell; `AreaId` equals the anchor cell's owner.
- All lists sorted by id; no gaps or duplicates.

Validator runs from `MapValidator` behind `CnfValidMapOpt`.

## Phases

1. **Review design.** Go through this document and the open questions; update `MAP-NOTES.md` with any new decisions.
2. **Primitives.** `LilBox`, `LilFaceRef`, `LilFaceRect`, `LilInset`, face addressing and U/V axis helpers. Tests: containment, intersection, face/neighbour mapping, negative coordinates.
3. **Grid.** `LilChunkGrid<TChunk>`, `LilGeometryChunk`, `LilOwnerChunk`, `LilCell`, `LilFace`, access helpers on `LilSpace`. Tests: sparse allocation, reads of missing chunks, chunk borders, negative coordinates, face ownership at max edges, owner writes not allocating geometry chunks.
4. **Map objects.** `LilMap` contents, string table with intern helper, tables, openings, area tree, entities; type-only records (features, passages, portals, pieces). Helpers to stamp an opening into faces and to fill ownership of child areas by the default rule. Tests: interning is deterministic and deduplicates.
5. **Serialization.** Map section in the world binary format; update the pinned-bytes test. `WorldBinaryFormat.FormatVersion` stays unchanged (no compatibility with old saves until Early Access). Tests: round trip of a hand-made map, empty map, multiple chunks.
6. **Validation.** Structural checks above in `MapValidator`. Tests: one per check, hand-made broken maps.
7. **Docs.** Rewrite the Map section of `GENERATOR.md` to match; update `MAP.md` overview. Align `GENERATOR.md`'s "every saved-data change bumps `FormatVersion`" rule with the decision to keep the version until Early Access.

## Done when

- A hand-made map (one room, a door, a window, a few entities) can be built in a test, validated, serialized and loaded back identically.
- `dotnet build` and `dotnet test` pass with no new warnings.
- `GENERATOR.md` no longer describes the old Area/Room/Cell model.

## Open questions

None at the moment.

### Answered

- **Ids:** `int` per object type, in creation order.
- **Strings:** interned into `LilMap.Strings` from the start.
- **Format version:** not bumped for now; compatibility of saved data matters only from Early Access on.
- **Rotation:** `Quaternion`.
- **Chunk size:** 16³.
- **Owner storage:** separate owner grid next to the geometry grid, both built on a generic chunk grid. Ownership is stored data and the source of truth for area shapes; the priority rule only fills it initially.
- **Locks on openings:** each opening keeps its own copy of the solution POI ids it requires.
- **Unowned cells:** allowed and mean void. Entity anchors, at least one side of every boundary face, and every reachable cell must be owned.

## Notes

- `LilEntity` currently exists only in `GENERATOR.md`, not in code; the old `LilArea`/`LilRoom`/`LilCell`/`LilWall` were never implemented, so nothing needs migrating.

## History

- 2026-11-28: First draft, from the discussion recorded in `MAP-NOTES.md`.
- 2026-11-28: Openings work in floors and ceilings (`LilInset`, `Hatch`); ladders and ropes as features; passage direction with `Climb`/`Drop`.
- 2026-11-28: Answered open questions: `int` ids, interned strings, no format version bump, quaternions.
- 2026-11-28: Ownership is stored data in a separate owner grid; generic `LilChunkGrid<TChunk>` shared with geometry.
- 2026-11-28: Chunk size fixed at 16³.
- 2026-11-28: Openings keep their own copy of locks; all open questions closed.
- 2026-11-28: Unowned cells mean void; ownership requirements for entities, boundary faces and reachable cells.
- 2026-11-28: "Zero means none" split into lookup tables (fixed entry 0) and object lists (ids from 1).
