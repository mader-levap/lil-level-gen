# UNDERTAKING_01: Map data structures

Define the data structures holding everything the map generator produces, all reachable from `LilMap`. This is the starting format; later undertakings extend it.

Design background and decisions: `MAP-NOTES.md` (referenced below as D1..D9).

## Status

- Done 2026-12-01 (all 13 phases).

## Goals

- Settle on paper every concept the map needs (spaces, area tree, cells, faces, openings, features, passages, portals, entities, realization), so later undertakings extend rather than rewrite.
- Implement the whole data model, `LevelMapEditor`, serialization and structural validation; UNDERTAKING_02 only adds the first builder (a simple room).
- Keep it compact enough for ~1M cells per map, deterministic, and serializable through the existing binary world serializer.

## Non-goals

- Any real builder or generation logic (UNDERTAKING_02 and later).
- Theme catalog (`Thm*`) and the realization pass (UNDERTAKING_06; D7).
- Map ↔ graph validation and grid reachability (UNDERTAKING_03).
- Diagonal/curved walls, per-wall offsets (D1, D2).
- Door leaf (open/closed state, hinge side, swing direction): neither an opening field nor an entity kind yet; decided later.

## Scope

| Concept | Defined here | Implemented here | Used from |
|---|---|---|---|
| Primitives (`LilBox`, axis, face addressing) | yes | yes | 01 |
| `LilMap`, `LilSpace` | yes | yes (one space) | 01 |
| Chunked grid: cells, faces, owner | yes | yes | 01 |
| Boundary types, finishes (tables) | yes | yes | 01 |
| Openings | yes | yes | 01 |
| Area tree (`LilMapArea`) | yes | yes | 01 |
| Entities | yes | yes | 01 |
| Realization entry (`LilPiece`) | yes | type only, list empty | 06 |
| Features (stairs, ramps) | yes | type only, list empty | 07 |
| Planned passages | yes | type only, list empty | 04 |
| Portals | yes | type only, list empty | 08+ |
| Serialization | yes | yes | 01 |
| Geometry validation (structural checks) | yes | yes | 01 |

"Type only" means the record, its serialization, its `LevelMapEditor` methods (`Add*`/`Remove*` with their rules) and its structural validation exist, but no builder creates one yet.

## Conventions

- **Units:** cells are 1 m. World-space values (`Vector3`) are in metres.
- **Axes:** Z up, X right, Y far (same as `LilPoint` / `EnDimension`).
- **Compass (`EnDir`):** N = +Y, E = +X, S = −Y, W = −X; diagonals combine them (NE = +X +Y, SE = +X −Y, SW = −X −Y, NW = −X +Y). Seen from above (looking down −Z), N is up and E is right. Planar on purpose (its only use is the ascent direction of stairs and ramps): vertical directions use `EnDimension`, `EnMount` or `EnFaceSide`; a 3D step, if ever needed, gets its own enum (e.g. `EnAxisDir`) instead of Up/Down members here.
- **Cell coordinates:** cell `(x, y, z)` covers `[x, x+1) × [y, y+1) × [z, z+1)` metres in the frame of its space. Coordinates may be negative.
- **Boxes:** `LilBox` = `Min` (inclusive) + `Size` (cells, all > 0). `Max` = `Min + Size` (exclusive).
- **Face ownership:** a cell owns its -X, -Y, -Z faces. Face `(cell, axis)` is the boundary between `cell` and `cell - 1` along `axis`. The floor slab of a cell is its `(cell, Z)` face; its ceiling is the `(cell + Z, Z)` face.
- **Face sides:** side A faces the minus direction (cell `cell - 1`), side B faces the plus direction (`cell` itself).
- **Identifiers:** map objects use `int` ids, assigned by `LevelMapEditor` in creation order starting at 1, with 0 meaning "none" (deterministic, compact, cheap to store in the grid; see Map root). Ids are never reused: a removed object stays in its list as a tombstone (see Removal). Graph references use the existing `Guid`s.
- **Strings are interned:** map objects never hold a `string` directly. Every key, tag, theme or builder name is an `int` index into `LilMap.Strings`. Index 0 is the empty string (= "none").
- **Rotations:** `System.Numerics.Quaternion` everywhere (engine-neutral, no gimbal lock). A rotation is valid when its length is 1 within `RotationEpsilon` = 1e-4 (`| |q| − 1 | ≤ RotationEpsilon`; generous next to float normalization error, ~1e-7).
- **Enums:** every enum stored in map data (grid structs, map objects, tables) is declared `: byte`. It keeps grid structs small; the binary format already writes enums as one byte, so it doesn't change. Enums outside map data (e.g. `EnIssueCode` in results) may be wider. Zero means "nothing" where the enum has such a member (`EnCellFill.Empty`, `EnBoundaryKind.None`, `EnMount.None`); otherwise 0 is its first listed member (`EnOpeningKind.Doorway`, `EnAreaState.Planned`).
- **Collections:** lists ordered by id; nothing depends on dictionary or hash-set order.

## Glossary

Terms used with a fixed meaning in this document. Details live in the linked sections.

**Grid and geometry**

- **Space:** one self-contained coordinate frame with its own grids (`LilSpace`). Normal maps have one; portals join several.
- **Cell:** one 1 m cube of a space's grid (`LilCell`): `Empty` (air), `Solid` (mass such as rock or brick fill) or `Feature` (part of a feature's box).
- **Non-solid:** a cell that is `Empty` or `Feature`.
- **Face:** the thin boundary between two neighbouring cells (`LilFace`), owned by the cell on its plus side. Holds a boundary type, a finish per side and an optional opening.
- **Side A / side B:** the two sides of a face; A faces minus (towards `cell - 1`), B faces plus (towards the owning cell).
- **Boundary:** what stands on a face: wall, slab or railing (`LilBoundaryType`); boundary 0 = nothing. What it blocks comes from its flags, never from its kind.
- **Finish:** the look of one surface (plaster, tile, brick; `LilFinish`), on a face side or as a solid cell's `Material`.
- **Visible / hidden side:** a face side is visible when it faces a non-solid cell and the face carries a boundary; otherwise it is hidden and its finish is 0 (cladding excepted).
- **Theme default:** finish 0 on a visible surface; realization uses the theme's default finish for that boundary type or mass.
- **Cladding:** a non-zero finish on the open side of a face with no boundary next to a solid cell; it overrides the solid's `Material` there (tiles on a brick mass).
- **Canonical cell:** a cell that uses only the field of its own fill (`Material` only when `Solid`, `Feature` only when `Feature`), so equal content is equal bits.
- **Carve:** turn `Solid` cells into `Empty` (`SetCell` or a box fill), digging space out of a mass. Needed before `AddFeature` and before passing through a solid. Applies to cells only.
- **Cut:** put an opening into a boundary: `AddOpening` stamps the opening's id into every face of its rect. The boundary type and finishes stay; a face is *already cut* when it carries an opening. Applies to faces only (openings are cut, never carved).
- **Stamp:** write an object's id into the grid: an opening into its faces, a feature into its cells.
- **Niche:** one carved cell behind a door or window "to nowhere", so the opening sits between two non-solid cells and the far face shows the mass.
- **Mount:** which face of a cell something hangs on or stands on (`EnMount`: floor, ceiling or one of four walls; `None` = free-standing).
- **Anchor:** the cell an entity belongs to; its area is the anchor cell's owner.

**Map objects**

- **Map object:** a record with an `int` id in one of the map's object lists (spaces, areas, openings, features, passages, portals, entities).
- **Table entry:** a record in a lookup table (`BoundaryTypes`, `Finishes`, `Strings`); its id is its index.
- **Entry 0:** the fixed "none" entry of each table (no boundary, theme default finish, `""`), present in every map.
- **Key:** the string id identifying a table entry; unique within its table and non-zero except for entry 0. Theme data maps keys to assets.
- **Tombstone / removed / live:** a removed object stays in its list with `Removed = true` (a tombstone), so ids are never reused; live objects are the others (`MapObjects.Live`).
- **Opening:** a hole cut into a boundary (doorway, window, hatch...); what passes through is fixed per kind.
- **Feature:** geometry spanning a box of cells that plain cells can't express (stairs, ramp, ladder, rope).
- **Portal:** a pair of face rects, possibly in different spaces, joined so that crossing one end comes out at the other.
- **Passage:** the map's record of a way between two areas (usually a graph edge); realized by openings, features or portals according to its kind.
- **Entity:** anything placed freely rather than snapped to the grid (furniture, props, spawns, markers, POIs).
- **Piece:** one mesh the consumer places (asset key and transform), generated from the geometry; output only.

**Area tree and building**

- **Area:** one node of the builder hierarchy (building, storey, flat, room; `LilMapArea`).
- **Leaf:** a live area with no live (not removed) children; only leaves own cells.
- **Owner:** the leaf area a cell belongs to (owner grid); 0 = unowned. An area's shape is the set of cells owned by its leaves.
- **Reserved:** an area role for deliberately empty, never playable space (e.g. a window niche).
- **Planned / Expanded / Finalized:** how far an area's builder got (`EnAreaState`).
- **Contract:** what a parent hands to a child before it is built: the graph nodes in a planned area's `GraphNodeIds`, or a passage's `Secret` and direction.
- **Default fill:** the rule that gives child areas their cells from the parent's; overlapping siblings are resolved by `Priority`, ties by lower id.
- **Realize / realization:** turning a plan into concrete things: a passage is realized by its openings, features or portals; a graph node by an area; the geometry by pieces (UNDERTAKING_06).
- **Raw writes:** the internal `LilSpace` writes (`WriteCell`, `FillCells`...) that check only coordinate limits; the editor builds its rules on top of them.

## Proposed data structures

Names follow existing conventions (`Lil*` result types, `En*` enums). All proposals; to be refined in review.

### Primitives (`Data/Utils/Geometry`)

- **Plain data:** `LilBox` and `LilFaceRect` (like `LilFaceRef` and `LilInset`) accept any values; they provide checks (`IsValid`: sizes > 0; `IsWithinLimits`: valid and within the coordinate limits, overflow-safe), which `LevelMapEditor` and the validator call. So a loaded out-of-limit box is reported by the validator, not rejected by the reader.
- `CoordinateLimits`: `MaxCoordinate`, `MinCell`, `MaxCell` and the checks `IsCellInLimits`, `IsPlaneInLimits`, `IsPositionInLimits` (see Coordinate limits).
- `LilBox(LilPoint Min, LilPoint Size)`: readonly record struct. `Contains` (cell or box), `Intersects` (sharing a cell; touching boxes don't), `Max`, `Volume` (`long`), `FromCell`.
- `LilFaceRef(LilPoint Cell, EnDimension Axis)`: readonly record struct addressing one face. `Plane`, `GetCell(side)` (A: `Cell − Axis`, B: `Cell`), `IsWithinLimits`. `LilPoint.Get(axis)` reads one coordinate.
- `LilFaceRect(EnDimension Axis, int Plane, int MinU, int MinV, int SizeU, int SizeV)`: a rectangle of faces on one plane: `Axis` (plane normal), `Plane` (coordinate along the axis), min and size along the in-plane axes U and V. `Contains` (face or rect), `Intersects`, `GetFace(u, v)`, `Faces()` (V outer, U inner, which is the grid's (Z, Y, X) order for every normal), `GetCells(side)` (the one-cell-thick box on that side), `FromFace`. Plane `p` is the boundary between cells `p - 1` and `p` along `Axis`, so its faces are the `(cell, Axis)` faces of the cells with coordinate `p` (same as face ownership). Used by openings, passages and portals. Works for vertical planes (walls) and horizontal ones (floors, ceilings).
- **In-plane axes U, V:** fixed order of the two axes lying in a face plane. Normal X: U = Y, V = Z. Normal Y: U = X, V = Z. Normal Z: U = X, V = Y. So on walls V is always up.
- `LilInset(float MinU, float MinV, float MaxU, float MaxV)`: readonly record struct. Margins in metres measured inwards from the four edges of a `LilFaceRect`, all ≥ 0. Describes the clear area inside the rectangle in any orientation. `IsValidFor(rect)`: finite, ≥ 0, and a clear area remains (`MinU + MaxU < SizeU`, `MinV + MaxV < SizeV`).
- `FaceAddressing`: `GetU`/`GetV`, `ToPoint`/`FromPoint` (point ↔ plane, U, V), `Opposite(side)`, `FaceOf(cell, mount)` (the face and the side facing the cell) and its inverse `MountOf(face, side)`.
- `EnFaceSide`: `A` (towards minus) or `B` (towards plus); see Conventions.
- `EnQuarterTurn`: `R0`, `R90`, `R180`, `R270`; an in-plane rotation, counter-clockwise when looking at the face from the side named alongside it.
- `EnMount`: one of a cell's six faces, or nothing: `None` (0), `Floor` (−Z), `Ceiling` (+Z), `XMinus`, `XPlus`, `YMinus`, `YPlus`. Names what something hangs on (entities, ladders, ropes); the side is always the one facing the cell itself.

### Map root

```
LilMap
  Strings:       List<string>            // interned strings; index 0 = ""
  Spaces:        List<LilSpace>
  Areas:         List<LilMapArea>        // whole tree, flat list, parent/child by id
  BoundaryTypes: List<LilBoundaryType>   // table indexed by LilFace.BoundaryType
  Finishes:      List<LilFinish>         // table indexed by LilFace.FinishA/B and LilCell.Material
  Openings:      List<LilOpening>
  Features:      List<LilFeature>        // no builder fills it in 01
  Passages:      List<LilPassage>        // no builder fills it in 01
  Portals:       List<LilPortal>         // no builder fills it in 01
  Entities:      List<LilEntity>
  Pieces:        List<LilPiece>          // realization layer; no builder fills it in 01
```

**Zero means "none".** Cells, faces and owner entries are plain structs in large arrays, so their reference fields can't be null. Every new chunk is zero-filled, and reads of missing chunks return zeros. So 0 must mean "nothing here" in every such field. Then a zeroed cell is empty, a zeroed face is open, a zero owner is void, and `StrId` 0 is `""`, with no fill pass and no nullable fields doubling the size. The rule has two parts:

1. **Lookup tables** (`BoundaryTypes`, `Finishes`, `Strings`) are indexed by position, and an entry's `Id` equals its index. Entry 0 always exists and is the fixed "none" entry: a boundary type of kind `None`, a "no finish" finish, and `""`.
2. **Object lists** (`Spaces`, `Areas`, `Openings`, `Features`, `Passages`, `Portals`, `Entities`) are referenced by `Id`. (`Pieces` are output only, never referenced, so they have no `Id`.) Ids start at 1, so id 0 means "none". There is no placeholder at position 0, and an empty list is valid. Nothing is ever deleted from these lists (see Removal), so ids have no gaps: an object's `Id` is its index + 1, which gives O(1) lookup, and the next id is `Count + 1`.

Enums used in these structs put their "nothing" member at value 0 (e.g. `EnCellFill.Empty = 0`, `EnBoundaryKind.None = 0`).

`Strings` is filled through an intern helper: a string gets the next index on first use, so order follows first use and is deterministic. In the sketches below, `StrId` means `int` index into `Strings`.

- **`LilMap.Strings` is plain data:** a `List<string>` with no hidden state, so equality, copying and serialization treat it like any other list. Reading (id → string) is a list index and needs no dictionary.
- **The interner lives in `LevelMapEditor`** (see Writing a map): it owns the string → id dictionary and is the only writer to `Strings`. The editor builds it from `map.Strings` when it is constructed, e.g. at the start or resume of the map phase (same list, same ids, so pause/resume stays deterministic); builders, morphers and the editor app intern through it.
- **String → id for consumers:** a public helper, `LevelMapQueries.GetStringIds(map)` (see Writing a map), returns a fresh `IReadOnlyDictionary<string, int>` built from `Strings` (O(strings), a few hundred at most). Read-only consumers call it once per world they receive and keep it; it is a detached copy, so it can't change the map, and it can't go stale because each received world is a private copy nobody else changes. A consumer that edits a map looks strings up through its editor (`TryGetStringId`), which stays current as it interns.
  - `StringComparer.Ordinal` (case-sensitive, culture-independent), same as the interner.
  - Duplicates (an invalid map) resolve to the lowest id, documented, so the editor can still load maps the validator rejected.
  - Its iteration order is unspecified; anything order-sensitive goes through `Strings` (id order).
  - `LevelMapEditor` builds its starting dictionary through the same helper, so generator and consumers never disagree. Id → string stays `Strings[id]`.
- Appending to `Strings` directly bypasses the interner and creates duplicates; the validator catches it (entry 0 is `""`, no string twice).

### Removal (tombstones)

Builders re-expand subtrees and morphers remove openings, entities and areas. Deleting a list entry would leave a gap, and renumbering would invalidate every owner cell, face `Opening`, `ChildIds` and other reference. So removed objects become tombstones:

- Every object in an object list (`LilSpace`, `LilMapArea`, `LilOpening`, `LilFeature`, `LilPassage`, `LilPortal`, `LilEntity`) has `Removed: bool`; `false` (the default) means live. One uniform field, not an `EnAreaState` member, so a removed area still shows the state it reached.
- A removed object keeps its position, `Id` and other fields (debug history: the editor can show what was there). Its fields are no longer validated beyond the rules listed under Validation.
- Nothing live refers to a removed object: no cell, face, owner entry or live object. The only exception is the parent's `ChildIds` (see Seed derivation).
- Not covered: lookup tables (`Strings`, `BoundaryTypes`, `Finishes`) never remove entries; an unused entry is harmless. `Pieces` are output only and nothing references them, so they are really deleted from their list; they do reference objects through `Source.Id`, so they are deleted together with the object they come from.
- No compaction. Lists stay small (thousands of objects at most), and stable ids help the editor and debugging. An explicit compaction pass with id remapping can be added later if tombstones ever bloat a map.
- **Consumers skip removed objects** when iterating object lists, through a live-enumeration helper rather than hand-written checks. Ids read from the grid or from live objects always name live objects, so lookups by id need no check.
- **Removal goes through `LevelMapEditor` methods** (see Writing a map) that first clear every live reference to the object, then set `Removed`:
  - `RemoveArea(id)`: removes the whole subtree, deepest first. Its cells become owner 0 through `SetOwner`, so all bounds stay tight and the removed areas' `Bounds` become `null`. Throws `InvalidOperationException` while a live passage (`AreaA`/`AreaB`) refers to the subtree: callers remove the passage first; nothing is deleted silently. Entities anchored in its cells are not checked (an anchor is a cell, not a reference, as with `SetOwner(…, 0)`; see Editor or validator). The parent's state is left alone (re-expansion calls `ResetArea` afterwards), and the parent keeps the ids in `ChildIds`.
  - `RemoveOpening(id)`: clears `Opening` on its faces (the boundary stays, so the wall closes up) and drops the id from its passage's `OpeningIds`; deletes pieces sourced from it. Throws `InvalidOperationException` while a live portal end lies on its faces (either side): remove the portal first.
  - A passage that loses an element (`RemoveOpening`, `RemoveFeature`, `RemovePortal`) goes back from `Realized` to `Planned`, so its builder re-realizes it and calls `MarkPassageRealized` again.
  - `RemoveFeature(id)`: turns its cells back to `Empty` (the faces inside its box stay empty; a builder rebuilds a slab there if it wants one), drops the id from its passage's `FeatureIds` and deletes pieces sourced from it.
  - `RemovePortal(id)`: drops the id from its passage's `PortalIds` and its ends from the portal index.
  - `RemovePassage(id)`: clears `PassageId` on its openings.
  - `RemoveEntity(id)`: deletes pieces sourced from it (nothing else refers to entities) and sets the flag.
  - `RemoveSpace(id)`: throws `InvalidOperationException` unless its grids hold only defaults and no live object refers to it; deletes the pieces in it.

### Space and grid

- `LilSpace`: one self-contained coordinate frame with its own grids (D3). Normal maps have one; non-Euclidean tricks add more, joined by portals.
- `LilChunkGrid<TChunk>`: generic sparse grid of 16×16×4 chunks (see Why 16×16×4). Owns chunk addressing, allocation on first write and ordering; knows nothing about what a chunk holds. Shared by both grids below, so the addressing code exists once.
- `LilGeometryChunk`: geometry layer of one chunk: cells and the faces they own.
- `LilOwnerChunk`: structure layer of one chunk: which leaf area owns each cell.

```
LilSpace
  Id:       int
  Removed:  bool                             // tombstone; see Removal
  Bounds:   LilBox?                          // tight box of cells in use; null = none
  Geometry: LilChunkGrid<LilGeometryChunk>   // what physically exists
  Owners:   LilChunkGrid<LilOwnerChunk>      // how builders divided the space

LilChunkGrid<TChunk>       // sparse, chunked
  ChunkSizeX = 16, ChunkSizeY = 16, ChunkSizeZ = 4 // 16×16×4 = 1024 cells per chunk
  ChunkShiftX/Y/Z = 4/4/2, ChunkMaskX/Y/Z = 15/15/3
  Chunks: Dictionary<LilPoint, TChunk>             // keyed by chunk coordinate; lookup only
  SortedKeys: LilPoint[]                           // cached (Z, Y, X) order; rebuilt when a chunk is added
  TryGet chunk, GetOrCreate chunk, local index helpers

LilGeometryChunk
  Origin: LilPoint         // chunk coordinate × chunk size, per axis
  Cells:  LilCell[1024]
  Faces:  LilFace[3 × 1024] // -X, -Y, -Z face of each cell

LilOwnerChunk
  Origin: LilPoint
  Owner:  int[1024]        // owning leaf area id; 0 = none
```

- `Bounds` is the tight bounding box of every cell *in use*: `Fill != Empty` or a non-zero owner (for canonical cells this equals "non-default cell"; see Canonical cells). Faces written past the max edge (the +X/+Y/+Z faces of the outermost cells) don't extend it, so face-only chunks lie outside it. It grows and shrinks with every write, so it always matches the current data; `null` when no cell is in use. Kept by `LevelMapEditor` (see Bounds tracking).
- **Why chunks** in a finite, mostly filled map: growth without knowing the final extent (a write outside allocates one chunk; nothing is copied), uniform addressing independent of history, and room for per-chunk bookkeeping later (dirty flags for editor redraws, copy-on-write copies, parallel realization). Saving empty space is a minor benefit. A single dense box per space and variable-size regions were considered and rejected.
- **Why 16×16×4** (16³ was the first choice): maps are wide and low (storeys of 3 m), and whole chunks are allocated, so the chunk height decides the padding. A dense 300×150×18 map allocates 304×160×32 cells with 16³ (~75 MB) but 304×160×20 with 16×16×4 (~47 MB; ~39 MB without padding). Flat chunks also bound the face-only roof layer (see below) and keep every per-chunk array below the 85 000-byte Large Object Heap threshold (cells 8 KB, faces 36 KB, owner 4 KB), so world copies never allocate large objects. 1024 cells keep per-chunk overhead (a dictionary entry, array headers) negligible; ~950 chunks for the example. A power-of-two height can't follow 3 m storeys anyway; 4 is the smallest height that keeps the overhead small.
- **Addressing:** per axis, chunk coordinate = `c >> ChunkShift`, local = `c & ChunkMask`, origin = `chunk << ChunkShift`, with that axis's shift and mask. `>>` on `int` is arithmetic, so it floors for negatives; never use division, which rounds towards zero (−1 would land in chunk 0 at local −1). Examples on X/Y (shift 4): −1 → chunk −1, local 15; −16 → chunk −1, local 0; −17 → chunk −2, local 15. On Z (shift 2): −1 → chunk −1, local 3; −4 → chunk −1, local 0; −5 → chunk −2, local 3.
- Index inside a chunk: `x + y·16 + z·256` (local coordinates; z < 4).
- **Order:** chunks compare by Z, then Y, then X (signed). Same order as cells inside a chunk (X fastest), so the whole grid reads in one consistent order, storey by storey. Every enumeration and serialization uses `SortedKeys`; dictionary order is never observed.
- **Lookup:** `Dictionary` gives O(1) access; the structure is hidden behind the API, so a dense chunk array can replace it if profiling asks. Hot loops avoid per-cell lookups through box helpers (fill / iterate a box chunk by chunk) and a small accessor struct that caches the last chunk itself. No read cache lives in the grid, because a published world may be read by several threads; the only cache, `SortedKeys`, is rebuilt eagerly by the internal write that allocates a chunk, never lazily on read.
- **Canonical form:** chunks are never freed during generation, so the allocated set depends on history. Serialization writes chunks in sorted order and skips chunks holding only defaults; structural comparison (`DeepAssert`, see phase 5; record equality compares the grid by reference) treats a missing chunk and an all-default one as equal. Two maps with the same content serialize identically.
- **Coordinate limits:** with `MaxCoordinate` = 2¹³ = 8192 (about ±8 km), per axis:
  - cell coordinates lie in [−`MaxCoordinate`, `MaxCoordinate` − 1], so a `LilBox` has `Min` ≥ −`MaxCoordinate` and `Max` ≤ `MaxCoordinate`;
  - face planes lie in [−`MaxCoordinate`, `MaxCoordinate`], so the max-edge faces of the outermost cells are valid (they are stored in the chunk of cell `MaxCoordinate`, which holds nothing else);
  - world-space positions (`Vector3`) lie in [−`MaxCoordinate`, `MaxCoordinate`] m, the space covered by valid cells.

   The limit comes from `float` precision, not integer overflow (any value far below 2³¹ would keep `LilBox.Max` and chunk arithmetic safe): positions are 32-bit floats, whose spacing grows with distance (0.125 m at 2²⁰, ~1 mm at 2¹³, ~0.03 mm at 300 m). At ±8 km the spacing stays ≤ ~1 mm, which also matches what engines (float transforms, physics) handle without jitter. Planned maps are ~300 m, and non-Euclidean tricks use extra spaces with their own frames, so no space needs larger coordinates: a bigger world grows by adding spaces. `CoordinateLimits`, `LilBox`, `LilFaceRef` and `LilFaceRect` provide the checks (the types accept any values); `LevelMapEditor` writes and the validator call them.
- Chunks are allocated on first write, independently in each grid. Reads of missing chunks return default (empty cell, no face, no owner).
- Ownership is usually written long before geometry: a planned area owns its volume while nothing is built there yet. Keeping it in its own grid means that costs only owner chunks (4 KB each), not geometry chunks.
- `LilOwnerChunk` starts as a plain `int` per cell. A compact encoding (single value for a chunk with one owner, or a small per-chunk list of owners plus short per-cell indices) can come later without changing the API.
- The +X/+Y/+Z faces of a box at its maximum edge live in the neighbouring chunk; writing them may allocate a geometry chunk that holds only faces. The common case is the roof slab: the ceiling of the top storey is the `(cell + Z, Z)` face of the top cells, so when the map height is a multiple of 4 the roof allocates one extra layer of face-only chunks (~9 MB for a 300×150 roof, geometry only at 44 bytes per cell; it was ~34 MB with 16³). Accepted.
- Reads go through public `LilSpace` helpers (get cell, face, owner, box iteration, cached accessor), so callers never touch chunks directly. Raw writes (set cell, face, owner) are `internal`, used only by `LevelMapEditor`, the deserializer and tests.
- **As implemented (phase 4):**
  - `LilChunkGrid<TChunk>`, `LilGeometryChunk`, `LilOwnerChunk` and `LilSpace.Geometry`/`Owners` are `internal`; addressing constants and helpers live in the internal static `ChunkAddressing`.
  - Public reads: `GetCell`, `GetFace`, `GetOwner`, `ForEachCell`/`ForEachOwner` over a box (missing chunks visited as defaults; chunk by chunk in (Z, Y, X) chunk order, (Z, Y, X) inside each chunk) and `CreateAccessor()` returning the `SpaceAccessor` struct (caches the last chunk it hit; never caches a miss). Reads accept any coordinates: a missing chunk or a coordinate outside the limits reads as default.
  - Raw writes: `WriteCell`, `WriteFace`, `WriteOwner`, `FillCells`, `FillFaces`, `FillOwners` (chunk by chunk). They check the coordinate limits (`ArgumentOutOfRangeException` for a cell or face, `ArgumentException` for a box or rect), but neither `Bounds` nor canonical cells. Writing a default value into a missing chunk allocates nothing.
  - Face index inside a geometry chunk: `cellIndex * 3 + axis` (a cell's three faces are adjacent).

### Writing a map (`LevelMapEditor`)

Keeping bounds tight needs write-side bookkeeping, and an ownership write must update areas that `LilSpace` can't reach (ancestors live in `LilMap.Areas`). Neither belongs in the data: the map stays plain data, as `Strings` does, so copying, comparison and serialization never meet hidden state. All writes therefore go through one object, shared by the generator and the editor app (which edits maps, not just generates them):

- `LevelMapEditor` (public, `Api/Editor/` with namespace `Api.Editor`, named like `LevelGenSession` and `LevelGraphValidation`) wraps one `LilMap` and is its only writer. `MapGenerator` creates one when the map phase starts or resumes and hands it to builders and morphers through the generation context; the editor app creates one on the world copy it edits.
- **Scope in 01: what generation needs.** Objects get all their fields when they are created (`Add*` take them), and only the transitions builders and morphers need exist besides creation and removal. Methods for editing existing objects (changing a theme, tags or locks, re-linking a passage, generic setters) are deferred to a later undertaking; see `MAP-NOTES.md` § Undecided.
- It holds:
  - the string interner: `Intern(string)` and `TryGetStringId(string)` (see Strings);
  - object creation: `AddSpace`, `AddArea`, `AddOpening`, `AddFeature`, `AddPassage`, `AddPortal`, `AddEntity`, and table entries (`AddBoundaryType`, `AddFinish`). Objects get `Id = Count + 1`; table entries get the next index (`Id = Count`) and deduplicate by key (see Tables). They keep links consistent: an area gets its `ParentId`, its place in the parent's `ChildIds`, its `Depth` and its derived `Seed` (see Seed derivation);
  - area state transitions (see Area states): `AddArea` with a `Planned` parent moves the parent to `Expanded`; `FinalizeArea(id)` turns a `Planned` leaf into `Finalized`; `ResetArea(id)` turns an area with no live children (its old children removed through `RemoveArea`) back into `Planned`, for re-expansion;
  - passage links: `AddOpening`, `AddFeature` and `AddPortal` take an optional `passageId` and insert the new id into that passage's `OpeningIds`, `FeatureIds` or `PortalIds` (kept ascending; an opening also gets `PassageId`); `MarkPassageRealized(id)` sets `State = Realized` once the passage's elements match its kind (see the realization table);
  - `SetOwner(spaceId, cell, areaId)`: the single ownership write; updates the bounds of the old and new leaf, their same-space ancestors and the space;
  - geometry writes (`SetCell`, `SetFace`, box fills): update space bounds when a cell starts or stops being in use;
  - filling child areas by the default rule, and the removal methods (see Removal);
  - adding an opening: `AddOpening` stamps `Opening = Id` into every face of the rect. It throws `InvalidOperationException` when a face of the rect has no boundary with `BlocksMovement`, the faces mix boundary types, the axis doesn't fit the kind (see the opening kind table), the rect lies outside its space's bounds, or a face is already cut by another opening; and `ArgumentException` when `Inset` has a negative value or leaves no clear area. With a `passageId`, it also throws when the passage is secret and the opening is not, or `PassableFrom` doesn't match the passage's direction (see One-way openings);
  - adding a feature: `AddFeature` requires every cell of the box to be `Empty` (carve first; it never stamps over a solid or another feature), sets the cells and clears every face inside the box, and throws `InvalidOperationException` when an opening has faces inside the box (an opening is never cut silently), or when a mounted ladder or rope has no support (a `Mountable` boundary or a solid cell behind the named face of every ladder cell on its mounted side, or of every cell of a rope's top layer);
  - adding a portal: `AddPortal` requires live spaces for both ends, sizes that match under `Turn`, faces under each end that are passable from its side (see Portals: open, or exactly one opening with that rect that passes movement and is passable from that side), non-solid and owned cells on each end's side, and no face side already used by a live portal end; otherwise it throws `InvalidOperationException`. With a `passageId`, the portal's direction must agree with the passage (see Passages);
  - adding a passage: `AddPassage` requires `AreaA` and `AreaB` to be live and different and `Direction` to be allowed for `Kind` (see the direction table); `Region`, if set, lies within the coordinate limits. A new passage is `Planned`;
  - the per-layer bounds counts (see Bounds tracking). It writes the stored `Bounds` fields, so they always match the counts;
  - the portal index (see Portals), kept current as portals are added or removed;
  - key → index dictionaries for `BoundaryTypes` and `Finishes` (rebuilt on construction, like the interner), behind the deduplicating `Add*` and `TryGetBoundaryType`/`TryGetFinish`.
- Construction takes the map and the world seed (`CnfGeneral.Seed`, needed for root area seeds) and rebuilds all bookkeeping from the map: the interner from `Strings`, the counts from the owner and geometry grids. It throws `ArgumentException` when a reference it indexes with is out of range (see Loading untrusted data). Cost O(cells in use), once per construction, not per step or publish. An editor rebuilt from the same map has the same ids, strings and counts, so pause/resume stays deterministic.
- Counts are arrays indexed by id (tombstones keep ids dense) of a small internal `LayerCounts` helper: per-axis layer counts plus the tight box they imply; add, remove, current box.
- The counts never enter `LilMap`, so `WorldCopy` is a plain deep copy, `DeepAssert` needs no special case for them, and loading needs no rebuild.
- **Public-API rules:**
  - Every method validates its input and throws `ArgumentException` / `ArgumentOutOfRangeException` (unknown or removed ids, coordinates beyond the coordinate limits, table indices out of range, non-canonical cells) or `InvalidOperationException` (a write that would break a structural rule the editor owns, e.g. owning a cell by a non-leaf area). A failed call changes nothing.
  - **Editor or validator.** The editor guarantees reference integrity (it never leaves a dangling id or a live reference to a removed object) and the rules it lists for each `Add*` method. Every other structural rule is the validator's. So a `Remove*` or `SetOwner` call may leave the map structurally invalid, e.g. a portal whose opening was removed, a boundary face with no owned cell left, an anchor in a cell that lost its owner, an `Expanded` area with no live child, or a `Realized` passage without the elements its kind needs. The caller repairs that in the same step (or the following ones); otherwise the validator reports it.
  - Deterministic: the same calls on the same map give the same result.
  - Not thread-safe; one editor per map at a time. Changing the map behind its back (object lists by hand, a second editor) makes it stale: construct a new one. Hand edits get no bookkeeping, and the validator reports what breaks.
  - Edits apply to the map the editor wraps; for a session's world that is a consumer's private copy (`LevelGenSession.World`), so they never reach the generator. Saving goes through `LevelGenWorldSerializer`.
- Read-only helpers stay outside it, in the public static class `LevelMapQueries` (`Api/`, named like `LevelMapValidation`), for consumers that only read: `GetStringIds(map)`, `GetPortalIndex(map)`, `ResolveTheme(map, areaId)` and `BlocksMovement(map, spaceId, faceRef)` / `BlocksSight(map, spaceId, faceRef)` (see Tables). The opening kind table is the extension method `EnOpeningKind.GetPasses()` (class `OpeningKinds`, see Openings), since C# enums cannot carry fields.

- **As implemented (phase 8):**
  - Strings in the API are plain strings, which the editor interns; object creation takes spec records in `Data/Edit/Map/` (`LilBoundaryTypeSpec`, `LilAreaSpec`), holding only caller-set fields.
  - Construction runs `MapIntegrity.ThrowIfBroken`, rejects parent cycles, and rewrites the stored `Bounds` of every area and space from the grids (removed objects get `null`), so bounds left stale by hand edits are repaired. On a consistent map it changes nothing.
  - `SetCell`/`FillCells` reject non-canonical and `Feature` cells (features are written only by `AddFeature`) and refuse to overwrite a feature's cell (`InvalidOperationException`; remove the feature first).
  - `SetFace`/`FillFaces` keep each face's `Opening`: the value must carry the face's current opening, so openings are stamped and cleared only by `AddOpening`/`RemoveOpening`. Face writes never change bounds.
  - `SetOwner`/`FillOwners` take 0 or a live leaf of that space.
  - Default fill is `FillChildren(parentId, claims)` with `LilOwnerClaim(AreaId, Box)`: every claimed cell goes to the winning claim whoever owned it (free void, the parent, or any other area: avoiding others' cells is the builders' and morphers' job); overlaps go to the higher `Priority`, then the lower `Id`; the parent's unclaimed cells become free. Independent of claim order.
- **Cancellation** (see `GENERATOR.md` § Cancellation):
  - Editor calls are atomic and take no token: a call cancelled halfway would break "a rejected call changes nothing". Bulk calls (default fill, `RemoveArea`) are linear in the cells they touch. Construction takes no token either; it costs O(cells in use), about one copy, once per editor.
  - Map steps plan, then write: a builder may check the token only before its first write through the editor (while choosing, measuring, searching); once writing, it finishes the step. Steps are small ("expand one area"), so a cancelled map phase never leaves a half-written step and, unlike the graph phase, needs no reset.

### Loading untrusted data

Saved worlds may be corrupt or hostile. Loading does not validate (failed maps are kept for debugging), so safety comes in three levels, each with its own guarantee:

1. **Reader: memory safety and shape.** Every failure is `InvalidDataException`, never another exception type or an out-of-memory error.
   - **Bytes bound every allocation:** before reading N elements, the reader checks N × (minimum element size) ≤ the section bytes left (`BoundedReadStream.Remaining`). Chunks are stored raw, so a chunk's arrays (geometry 38 KB: cells 8 bytes, faces 10 bytes on disk, 12 in memory; owner 4 KB) are backed by its bytes; if chunk compression is added later, the rule becomes a cap on the expansion ratio.
   - **Strings** go through a helper that checks the length prefix against the remaining bytes before allocating.
   - **Ids are not stored:** the reader assigns `Id = index + 1` to objects and `Id = index` to table entries, so dense ids hold by construction.
   - **Chunks are canonical:** keys within the chunk range of the coordinate limits (X/Y in [−`MaxCoordinate` >> 4, `MaxCoordinate` >> 4], Z in [−`MaxCoordinate` >> 2, `MaxCoordinate` >> 2]; the top key on each axis holds only faces on plane `MaxCoordinate`), strictly ascending in (Z, Y, X) order (no duplicates), no all-default chunk.
   - Table counts ≤ 65 536; enum and flag bytes defined (as for the graph already).
2. **`LevelMapEditor` construction: the fundamentals and the references it indexes with** (the validator's stages 1 and 2, see Running it). Before rebuilding its bookkeeping it checks non-null lists, dense ids (`Id == index + 1` for objects, `Id == index` for table entries), table sizes and chunk keys, then that every reference is in range and live: owner ids, cell `Feature` and face `Opening` ids, table indices and `StrId`s, `ParentId` and `ChildIds`, the `SpaceId` of areas, openings, features and entities, portal end `SpaceId`s, passage `AreaA`/`AreaB`, `OpeningIds`, `FeatureIds`, `PortalIds` and opening `PassageId`. It throws `ArgumentException` naming the first bad reference (and pointing to the validator). A broken map can be loaded and viewed through public reads; editing needs these references sound.
3. **Validator:** everything else (see Validation).

**Map section layout** (`MapBinaryWriter` / `MapBinaryReader`; lists are an `int` count then the items, nullables a presence flag then the value, ids never stored):

1. `Strings`; `BoundaryTypes` (kind, flags, thickness, key); `Finishes` (key). Entry 0 is written like any other entry.
2. Space headers (`Removed`, `Bounds`).
3. `Areas`, `Openings`, `Features`, `Passages`, `Portals`, `Entities`, `Pieces`: fields in declaration order, `Removed` first.
4. Grids, last, one block per space in list order: geometry chunks (key, then 1 024 cells and 3 072 faces), then owner chunks (key, then 1 024 owners); keys in (Z, Y, X) order, all-default chunks skipped. Keeping the bulk last puts all structure first.

The writer throws `ArgumentException` for what the reader could not restore: nulls, undefined enum values or flag bits, ids that are not dense (they would silently change on load) and tables over 65 536 entries. References and canonical cells are not checked, so broken maps can still be saved.

Reading, writing and copying (`LevelGenWorldSerializer`, `WorldCopy`) are not cancellable: they are linear and bounded by the memory budget (tens of milliseconds for the ~47 MB example). An optional token can be added later without breaking callers, if profiling shows loads the editor app should be able to abort.

### Cell and face

- `LilCell`: what fills one 1 m³ of space: air, solid mass (thick walls, pillars, rock) or part of a feature (D1).
- `LilFace`: thin boundary between two neighbouring cells: wall, slab, railing or nothing, with a finish on each side and an optional opening cut into it (D1). A boundary may be see-through (railing, glass) or passable (curtain); what it blocks comes from its type's flags (see Tables).

```
LilCell (struct)
  Fill:     EnCellFill    // Empty (0), Solid, Feature
  Shape:    EnCellShape   // Full (0) only, for now (D2); later non-Full only on Solid
  Material: ushort        // Solid only: finish of its surface, index into Finishes, 0 = theme default; 0 otherwise
  Feature:  int           // feature id when Fill == Feature; 0 otherwise

LilFace (struct)
  BoundaryType: ushort    // index into BoundaryTypes; 0 = open (no boundary)
  FinishA:      ushort    // side facing minus
  FinishB:      ushort    // side facing plus
  Opening:      int       // opening id cutting this face; 0 = none
```

**Canonical cells.** Each `Fill` uses exactly its own field, so equal content is always the same bits (canonical serialization, "in use" for bounds); `LilCell.IsCanonical` checks it:

- `Empty`: everything else 0, so an empty cell is exactly the default cell.
- `Solid`: `Material` (0 = theme default); `Feature == 0`. Later diagonal shapes (D2) use `Shape` on solid cells only.
- `Feature`: `Feature` is the feature id; `Material == 0`.
- `Shape == Full` for every cell in 01.
- `LevelMapEditor.SetCell` and box fills reject non-canonical cells; the validator catches them in loaded or hand-built maps (the reader doesn't reject them, so the editor can still open invalid maps).

**Faces next to solid cells.** "Non-solid" means `Empty` or `Feature`. Rules assume `Shape == Full`; diagonal shapes (D2) will revisit them.

- **Solid ↔ solid:** the face is inside a mass and stays fully empty: boundary 0, both finishes 0, no opening.
- **Solid ↔ non-solid**, two equally valid ways:
  - *boundary set:* drawn as usual (a wall, or a slab on rock); the solid's surface on that side is hidden, and the half of the boundary inside the solid is never seen. Only an opaque boundary (`BlocksSight`) may sit here, so a solid surface is never seen through a railing or glass; see-through boundaries stand only between two non-solid cells;
  - *no boundary:* the solid's surface is drawn from its `Material` (0 = theme default), or from the face's finish on the non-solid side when that is non-zero (cladding, e.g. tiles on the bathroom side of a brick mass).
  - Either way the finish on the solid side is 0, and the face has no opening (to pass through a solid, carve its cells first). One exception: a face under a portal end may carry the portal's opening even with a solid cell behind it (a locked portal door in a rock face); from the portal's side the destination is seen, and nobody stands inside the rock.
- **Doors and windows to nowhere** (a mild degeneration effect: the player opens a door or looks through a window and faces a wall) use a shallow niche, never an opening against a solid: carve one cell behind the opening to air, so the opening sits between two non-solid cells, and leave the niche's far face without a boundary so the rock or brick surface is drawn from the solid's `Material` (or give it an opaque boundary, e.g. a plain wall). A door niche is reachable, so it belongs to the room's leaf (and node); a window niche is unreachable and is owned by a `Reserved` leaf.
- **Non-solid ↔ non-solid with no boundary:** both finishes 0 (cladding exists only on solid surfaces).
- **Visible and hidden finish sides.** A face side is visible when it faces a non-solid cell and the face carries a boundary (both sides of a see-through boundary are visible; its finishes describe the boundary itself, e.g. painted metal). Hidden sides (facing a solid, or on a face without a boundary) are 0, with cladding as the one exception above.
- **Finish 0 on a visible surface means "theme default":** realization (UNDERTAKING_06) uses the resolved theme's default finish for that boundary type, or for the mass when it is a cell's `Material`. Builders that don't care leave 0; one that does (bathroom tiles) sets a finish.

![Solid ↔ non-solid face: Material, boundary set, cladding](img/solid-surface.svg)

**Floor height.** Every boundary, slabs included, is centred on its grid plane. A floor is a horizontal boundary that blocks movement (`BlocksMovement`, see Tables), see-through or not (a grating is a floor). So a floor on a slab lies at `z + Thickness / 2`, and a bare solid floor at `z`. Consequences, accepted knowingly:

- Different floor heights where different slab types (or a slab and bare solid) meet. Builders avoid steps by using one slab type, also on rock (boundary set on a solid ↔ empty face); remaining steps are filled by realization like wall jogs (thresholds, trims).
- Features (stairs, ramps, ladders, elevators) take their end heights from the floor at each end: the slab, if any, on the boundary face below the bottom and above the top (inside a feature box there is no slab).
- Entity positions stay on the grid plane: a floor-standing entity has `Position.Z == z` (see Entities), and realization adds half the boundary's thickness when placing the asset, reading the face it stands on (likewise for wall-mounted entities). So changing a slab type never invalidates entities.

![Floor height with centred slabs: step next to bare rock, no step with the same slab on rock](img/floor-height.svg)

Target sizes (with `byte` enums): `LilCell` 8 bytes (`Fill` 1 + `Shape` 1 + `Material` 2 + `Feature` 4), `LilFace` 12 bytes (three `ushort` + `int`, padded from 10), owner 4 bytes. Per cell with its three faces and owner: 48 bytes, so the ~810k cells of a dense 300×150×18 map take about 39 MB, and the allocated chunks (304×160×20 cells, padding included) about 47 MB; sparse chunks keep real maps below that. Field order may be tuned in code, but these sizes are the budget; a test pins them (`Unsafe.SizeOf<T>()`) and checks that `LilFace[3 × 1024]` stays below 85 000 bytes.

### Tables

- `LilBoundaryType`: describes one kind of structural boundary (what it is, how it behaves, how thick). Faces refer to it by index, so the grid stays small.
- `LilFinish`: describes one surface finish (plaster, tile, brick...). Used for face sides and solid cells.

```
LilBoundaryType
  Id:        ushort
  Kind:      EnBoundaryKind   // None, Wall, Slab, Railing (more later): what it is
  Flags:     EnBoundaryFlags  // BlocksMovement, BlocksSight, Mountable: how it behaves
  Thickness: float            // metres, centred on the grid plane (all kinds, slabs too)
  Key:       StrId            // semantic key, e.g. "wall.interior", "slab.concrete"

LilFinish
  Id:  ushort
  Key: StrId                  // semantic key, e.g. "plaster.white", "tile.bathroom"
```

These are semantic (geometry layer, D6), not mesh names. Theme data will later map them to asset keys.

- **`Key` is an entry's identity:** within a table every entry except entry 0 has a non-zero `Key`, and no two share one. Theme data maps keys to assets, so two `"wall.interior"` entries of different thickness could not be told apart; a different thickness or flag set needs a different key (`"wall.interior.thick"`). Entry 0 has key 0 (no boundary; theme default finish).
- **Adding deduplicates:** `LevelMapEditor.AddBoundaryType` and `AddFinish` return the existing index when the key exists with identical fields, so builders can add the same type in every room without bookkeeping; the same key with different fields throws `InvalidOperationException`. `TryGetBoundaryType(key)` and `TryGetFinish(key)` look an index up by key.
- **Size:** at most 65 536 entries per table (`ushort` indices 0–65535, entry 0 included); `Add*` throws `InvalidOperationException` past that. Real maps use dozens, so the limit only guards against bugs and corrupt data.

**What a boundary is vs how it behaves.** `Kind` names the family (mesh family for realization, colour in the editor). Behaviour is in `Flags` (`[Flags]` enum, `: byte`), and **rules read flags, never kinds**, so a new kind needs no rule change:

- `BlocksMovement`: players and monsters can't cross the face unless an opening that passes movement cuts it. On a horizontal face it means the face is a floor you can stand on (no separate "walkable" flag, which would only allow contradictions).
- `BlocksSight`: opaque. Decides which surfaces are visible, line of sight, light and occlusion.
- `Mountable`: entities, ladders and ropes can hang on it.

| Example type | Kind | BlocksMovement | BlocksSight | Mountable |
|---|---|---|---|---|
| plaster wall | Wall | ✓ | ✓ | ✓ |
| glass wall | Wall | ✓ | – | – |
| half-wall, parapet | Wall | ✓ | ✓ | ✓ |
| railing, fence | Railing | ✓ | – | – |
| curtain | Wall | – | ✓ | – |
| bead curtain | Wall | – | – | – |
| concrete slab | Slab | ✓ | ✓ | ✓ |
| grating floor | Slab | ✓ | – | – |
| entry 0 | None | – | – | – |

- **Orientation:** `Slab` only on Z faces; `Wall` and `Railing` only on X/Y faces (`EnBoundaryKind.FitsAxis(axis)`, class `BoundaryKinds`).
- **Railing in practice:** a ~1 m railing is the boundary on the face of a storey's bottom cell row; the faces above it stay open. Heights come from the 1 m grid, so no height field is needed; half-walls work the same way.
- **Movement and sight across a face** (used by UNDERTAKING_03 and consumers): a face blocks movement iff its type has `BlocksMovement` and no opening that passes movement cuts it; it blocks sight iff its type has `BlocksSight` and no opening that passes sight cuts it (see the opening kind table: a window passes sight, not movement). A horizontal face that doesn't block movement can be dropped through. Consumers read both through `LevelMapQueries.BlocksMovement` and `BlocksSight`.

### Openings

- `LilOpening`: a hole through a rectangle of faces in a wall, floor or ceiling, such as a doorway, window, arch, vent or trapdoor (D2). It is also where graph locks end up, since a locked door is an opening with conditions.

```
LilOpening
  Id:      int
  Removed: bool               // tombstone; see Removal
  SpaceId: int
  Rect:    LilFaceRect        // e.g. 1×2 door, 3×2 arch, 1×1 trapdoor in a slab
  Kind:    EnOpeningKind      // Doorway, Window, Arch, Hole, Vent, Hatch; what passes and allowed faces: see the kind table
  Inset:   LilInset           // clear area inside Rect; see below
  PassageId: int              // 0 = not linked yet
  Locks:   List<LilCondition> // conditions required (the graph's record); empty = open; sorted by Type, then RequiresPoi
  Secret:  bool               // concealed door, hatch...; how it is disguised is realization's choice
  PassableFrom: EnOpeningPass // Both (0), FromSideA, FromSideB; one-way door or grate
```

- `Locks` reuses the graph's `LilCondition` (`Type` + `RequiresPoi`), so new condition types need no format change here.
- `Locks` is the opening's own copy, not a reference resolved through the graph:
  - the game reads what a door needs from the door itself;
  - map-only locks (not in the graph, e.g. degeneration or a locked dead-end closet) are possible;
  - when one graph edge becomes several openings in a row, each can carry part of the lock.
- The copy can drift from the graph, so the map validator (UNDERTAKING_03) checks that for openings linked to a graph edge, their locks together equal the edge's conditions.
- `PassableFrom` is the opening's own copy of direction, like `Locks` and `Secret`: the game reads from the door which side opens it, and map-only one-way doors (degeneration: "it won't open from this side") are possible. It names a face side, so it works for walls and hatches alike. How one-way is presented (handle on one side only, a bolt, a door that closes behind you) is left to realization and game logic.
- `Secret` is the opening's own copy of secrecy, for the same reasons as `Locks`: the game reads from the door itself that it is concealed, and map-only secrets (a hidden closet from degeneration, not in the graph) are possible. An opening of a secret passage must be secret. How it is disguised (bookcase, painting, fake wall panel) is decided by realization later; a bool is enough until themes need a concealment kind.

- Every face of `Rect` has `Opening == Id`. The face keeps its boundary type, so the mesh layer knows it is a doorway in a wall or a hatch in a slab.
- **No minimum size:** any rect of at least one face is valid for every kind. A 1×1 doorway or arch is allowed on purpose (an unnaturally small door is a mild degeneration effect); sensible sizes are the builders' and themes' choice.
- Openings cut only boundaries that block movement (`BlocksMovement`): a gate in a railing or a glass door in a glass wall is fine, an opening in a curtain means nothing. An opening is a see-through hole; closeable occlusion comes with door leaves (a non-goal here).
- **What each kind lets through** is fixed per kind:

  | Kind | Movement | Sight | Faces |
  |---|---|---|---|
  | `Doorway` | ✓ | ✓ | vertical (X/Y) |
  | `Arch` | ✓ | ✓ | vertical (X/Y) |
  | `Window` | – | ✓ | any (on a slab: a skylight, `Inset` on all four edges) |
  | `Hole` | ✓ | ✓ | any (broken wall, hole in a floor) |
  | `Hatch` | ✓ | ✓ | horizontal (Z: trapdoor, attic hatch) |
  | `Vent` | ✓ (crawling) | ✓ (grate) | any (wall or floor vent) |

  Opening kinds are a closed set in the library, so a table derived from the kind (`kind.GetPasses()` and `kind.FitsAxis(axis)`, extension methods in `OpeningKinds`) is enough; per-opening flags like those of boundary types (which themes define) aren't needed. New behaviour comes with new kinds (a climbable window, a decorative grille you can't crawl through). The table gives what the hole allows; door leaves (open/closed) will later make doorways and hatches closeable.
- **One boundary type per opening:** every face of an opening's rect has the same boundary type. Realization builds one frame per opening, so "a doorway in what?" needs one answer. Finishes may differ per face (the wall around and inside the inset keeps its own surfaces).
- `Inset` examples: window sill and lintel are `MinV` and `MaxV`; door jambs are `MinU` and `MaxU` (0.1 each gives a 0.8 m door in a 1 m rectangle); a trapdoor frame uses all four.
- An opening only lets the player *through* a boundary. Climbing between levels needs a feature as well (ladder, rope); a floor opening without one can only be dropped through (see passages).

### Features (type only)

- `LilFeature`: geometry spanning a box of cells that a plain cell can't express: stairs or ramps with fractional height per cell, or climbing aids such as ladders and ropes (D2).

```
LilFeature
  Id:        int
  Removed:   bool             // tombstone; see Removal
  SpaceId:   int
  Kind:      EnFeatureKind    // Stairs, Ramp, Ladder, Rope (Pole etc. later)
  Box:       LilBox
  Direction: EnDir?           // Stairs, Ramp: direction of ascent, cardinal, required; null for other kinds
  Mount:     EnMount          // Ladder, Rope: what it hangs on; None for other kinds
```

- Every cell in `Box` has `Fill == Feature` and `Feature == Id`.
- `Mount` per kind, naming a face of each cell in the column (same vocabulary as entities; `kind.AllowsMount(mount)` and `kind.NeedsDirection()` in `FeatureKinds`, cardinality through `EnDir.IsCardinal()` in `Directions`):
  - `Ladder`: the wall it is attached to (e.g. `YPlus` = on the +Y face of the column), so `XMinus`, `XPlus`, `YMinus` or `YPlus`; `None` = free-standing.
  - `Rope`: `Ceiling` (tied to the slab above the top cell) or `None` (hangs free).
- Ladders and ropes are usually a column of cells (`Box` 1×1×N). Combined with a `Hatch` or `Hole` opening on the column's top or bottom boundary face they form a vertical passage, e.g. a ladder up into an attic; without an opening they reach a ledge or go down a shaft (an open shaft simply continues the box).
- **Faces inside and around the box:**
  - A face between two cells of the same feature is always empty: boundary 0, both finishes 0, no opening. The feature owns its whole volume; its shape (steps, ramp surface, rungs) comes from the feature, not from faces. So a staircase crossing a slab plane has no slab inside its box: the slab around it ends at the box's boundary, which is the stairwell hole, with no extra object. (A `Hole` opening there would only repeat what the box says and allow nonsense such as a slab with a door in the middle of a staircase.)
  - Faces on the box's boundary are ordinary faces: railings along a stair edge or around the stairwell, walls beside the stairs, the slab under the stairs.
  - A lid, lock, secret or one-way rule on a vertical crossing needs an opening, which can't lie inside the box. So the box ends below the slab and the opening sits on its boundary face: a ladder into an attic ends in the cell under the slab, with the `Hatch` on the column's top face, and the player climbs out through it; a staircase with a trapdoor at the top works the same way. An open stairwell lets the box continue through the slab plane instead.
  - A face between cells of two different features is a boundary face of both, so normal rules apply (e.g. a railing between a staircase and a ladder shaft).

### Area tree

- `LilMapArea`: one area (building, storey, flat, room...) in the builder hierarchy (D4). Carries theme, tags and graph links, and records which builder handles it and how far it got.

```
LilMapArea
  Id:          int
  Removed:     bool           // tombstone; see Removal
  ParentId:    int            // 0 = root
  Depth:       int            // 0 for roots
  Priority:    int            // resolves overlapping siblings; higher wins
  SpaceId:     int
  Role:        EnAreaRole     // Normal (0) or Reserved (deliberately empty, never playable)
  Bounds:      LilBox?        // tight box of cells owned by it and its same-space descendants; null = none
  Theme, Subtheme, Zone: StrId   // 0 = inherit from parent; see Theme inheritance
  Builder:     StrId          // builder that expanded / will expand it
  Seed:        long           // derived from parent seed and child index; see below
  Tags:        List<StrId>    // "storey", "stairwell", "flat", "bathroom", "entrance"...; sorted ascending
  GraphNodeIds: List<Guid>    // nodes this subtree realizes; finalized leaf: at most one; planned: contract; sorted ascending
  ChildIds:    List<int>      // ascending; removed children included; see Seed derivation
  State:       EnAreaState    // Planned (0), Expanded, Finalized; see Area states
```

- **Live children and leaves.** A *live child* is a child that is not removed. A *leaf* is a live area with no live children; every rule below that says "leaf" or "children" means live ones. A removed area keeps its `ParentId`, which may name a removed parent.
- **Area states** (`EnAreaState`):
  - `Planned` (0): not yet handled by its builder; no live children. `GraphNodeIds` is the contract for that builder and may name any number of nodes; cells it already owns belong to one of them, not decided yet.
  - `Expanded`: its builder split it into children; at least one live child. `GraphNodeIds` equals the union of its live children's lists.
  - `Finalized`: its builder is done and it stays a leaf (no live children). At most one node; its cells belong to that node, or to none when the list is empty.
  - Transitions: `Planned` → `Expanded` or `Finalized`. Re-expansion removes the children (see Removal) and sets the area back to `Planned` before its builder runs again; a morpher subdividing a finalized room goes `Finalized` → `Planned` → `Expanded` the same way.
  - After the last step no live area is `Planned` (final-step check, UNDERTAKING_03), so in the final map every leaf is `Finalized`.
- **Ownership is stored data and the source of truth** for an area's shape (D4). Each cell is owned by at most one leaf area, recorded in `LilSpace.Owners`. This allows non-box shapes (L-shaped flats, cut-off corners) and lets morphers change shapes cell by cell.
- **Unowned = free void.** Owner 0 means the cell is outside the playable map: no theme, no graph node, never reachable by the player. It is also *free*: any builder may claim it, e.g. to grow an area outwards. Allowed for empty space outside buildings, for gaps a builder left after expanding an area, and for filler mass nobody needs to keep. Required to be owned:
  - every entity's anchor cell;
  - at least one side of every face with a boundary, so every wall or slab has an area (and theme) on at least one side; an exterior wall takes the (resolved) theme of its owned side;
  - the cells on each portal end's side;
  - every cell the player can reach (checked in UNDERTAKING_03, where reachability lives).
- Walkable outdoor space (street, courtyard) is therefore a real area, not void.
- **Reserved void.** Space left empty on purpose (a duct or light well, rock around a cave that must stay, the gap between two buildings) is owned by a leaf area with `Role == Reserved`. It is never free: only its own subtree's builders or morphers change it, through normal ownership edits. It must never be reachable (checked in UNDERTAKING_03).
- Role is a typed field rather than a tag, so checks never depend on a magic string.
- **Default fill rule:** when a builder creates child areas from boxes, it fills ownership with the rule child overrides parent, siblings resolve by `Priority`, ties by lower `Id`. After that, builders and morphers may edit ownership directly; nothing recomputes it from the tree.
- When a leaf is expanded, its cells are reassigned to its new children, so only leaves ever appear in `Owners`. Cells no child takes become free void (owner 0), unless the builder gives them to a `Reserved` child.
- **Growth.** Builders and morphers may claim free void outside an area's current `Bounds`. All ownership writes go through `LevelMapEditor.SetOwner`, which keeps the bounds of the leaf, of every ancestor in the same space (ancestors in other spaces are skipped) and of the space tight (see Bounds tracking).
- **Tight bounds.** An area's `Bounds` is always the tight box of the cells owned by it and its same-space descendants: it grows when cells are claimed and shrinks when they are lost. It is `null` when the area has no such cells, e.g. a leaf fully overridden by a higher-priority sibling. The intended (planned) volume is not stored; a builder that needs it later gets a separate field.
- **Bounds tracking.** For each area and each space `LevelMapEditor` keeps per-layer counts: how many counted cells lie at each X, each Y and each Z inside the box. A write that changes whether a cell counts updates the counts (for an area: the leaf and its same-space ancestors; for a space: cells in use, i.e. owned or not `Empty`). Reaching a box edge extends the box; an edge layer whose count drops to 0 moves that side inwards past every empty layer. Cost per write is proportional to tree depth; memory is about (width + depth + height) ints per area. The counts live only in the editor: never in `LilMap`, never serialized or copied; the editor rebuilds them from the grids when it is constructed. Deterministic: only minima and maxima, independent of visit order.
- **Claim order.** When several builders can reach the same free cells, the result depends on which runs first. It stays deterministic because the builder framework (UNDERTAKING_04) fixes the expansion order, and pause/resume keeps it. Re-expanding one subtree removes its old children (tombstones, see Removal) and appends new ones; its siblings' seeds stay unchanged (see below), but the free space they find may change.
- A parent area owns no cells directly; its shape is the union of its descendants' cells.
- An area in state `Planned` is valid output: renderers may draw its bounds as a placeholder box (the extent it actually owns), even when its contract names several nodes.
- **Areas and graph nodes.** The map has wide leeway in what a node is: part of an area, one area, or several areas at any level (usually an sXarea somewhere in the middle). `GraphNodeIds` lists the nodes this area's subtree realizes:
  - a finalized leaf has at most one node, so cell → leaf → node is O(1); a node smaller than an area (e.g. a 1×1×3 tile) gets its own leaf;
  - an expanded area's list equals the union of its children's lists (a storey {A, B}, its locked closet {B}, every other leaf {A});
  - a planned area's list is the contract for the builder that expands it. A planned leaf may name several nodes; for its cells the lookup returns the contract, "undecided" when it names more than one (the editor can show it; graph checks run on the final map, which has no planned areas).
  - a `Reserved` area lists no nodes, in any state.
  - Reserved and void cells belong to no node. Transit space (corridors, stairwells) is part of some node, never node-less: otherwise it would connect nodes the graph does not connect.
- **Theme inheritance.** (`Theme`, `Subtheme`, `Zone`) is a path inherited by prefix; 0 means "inherit":
  - set only `Zone`: keep the parent's theme and subtheme (the normal case for rooms);
  - set `Subtheme` (and optionally `Zone`): keep the parent's theme;
  - set `Theme`: a theme switch (e.g. a castle torture room inside a home flat).
  - Setting a level resets every level below it: a castle room doesn't inherit the flat's subtheme or zone, so they stay unset until it sets them. A subtheme or zone only means something within its theme.
  - Effective values are read only through one resolving helper (`ResolveTheme(map, areaId)`: walk up to the nearest ancestor that sets a level, respecting the reset rule), never from the fields directly. Re-theming a subtree is one write. Consumers that read a lot (realization) cache the resolved value per leaf in one pass.
  - There is no explicit "no theme": an area inside a themed area always has its theme (a reserved duct in a flat resolves to the flat's theme, which is right for the wall next to it). An area resolves to nothing only when no ancestor sets a theme.
  - Not inherited: `Builder`, `Tags` (a "storey" tag must not leak into rooms; code asking "am I inside a storey?" walks up explicitly), `Role`, `Priority`, `Seed`. A future style (theme-related settings, `GENERATOR.md`) will likely use the same prefix inheritance.
- **Seed derivation** (existing `SeedDerivation`, SplitMix64):
  - root: `Derive(worldSeed, SeedChannels.Map, rootIndex)`, where `rootIndex` is the 0-based position among roots in creation order, removed roots included;
  - child: `Derive(parent.Seed, childIndex)`, where `childIndex` is the 0-based position in the parent's `ChildIds`.
  - Removed children stay in `ChildIds`, so removing one never shifts its siblings' indices or seeds. New children are appended after the tombstones, so a re-expanded subtree gets fresh seeds: re-expansion is a re-roll, not a replay.
  - Never derived from `Id`: ids are global creation order, so re-expanding one subtree with a different child count would shift the ids, and so the seeds, of every area created after it. With the index rule, a subtree's seeds depend only on its ancestors' seeds and positions.
  - Seeds are not validated: `AddArea` sets them, and a wrong seed only changes what a later re-expansion produces, not the map's structure.

### Passages (type only)

- `LilPassage`: a declared connection between two areas, planned by a parent builder and later realized by child builders (D5). It ties a graph edge to the openings, features or portals that implement it.

```
LilPassage
  Id:          int
  Removed:     bool           // tombstone; see Removal
  AreaA, AreaB: int
  Region:      LilFaceRect?   // in AreaA's space; null = anywhere on the shared boundary
  Kind:        EnPassageKind  // Door, Open, Stairs, Vent, Climb, Drop, Portal
  Direction:   EnPassageDirection  // Bidirectional or OneWay (AreaA → AreaB); reuses the graph enum
  Required:    bool
  Secret:      bool           // must be concealed; copied from the graph edge when linked
  GraphEdgeId: Guid?          // null = not from the graph (purely architectural)
  State:       EnPassageState // Planned, Realized
  OpeningIds, FeatureIds, PortalIds: List<int>  // what realized it; each ascending
```

- **Direction per kind** (`kind.AllowsDirection(direction)`, class `PassageKinds`). Only doors, vents and portals have a mechanism that makes them one-way; a drop is one-way by gravity:

  | Kind | Allowed `Direction` | What makes it one-way |
  |---|---|---|
  | `Door` | both | a door that opens from one side only (opening `PassableFrom`) |
  | `Vent` | both | a grate that opens from one side only (opening `PassableFrom`) |
  | `Open` | `Bidirectional` | — (nothing stops you on level ground) |
  | `Stairs` | `Bidirectional` | — |
  | `Climb` | `Bidirectional` | — (ladder or rope, usually through a `Hatch` or `Hole`) |
  | `Drop` | `OneWay` | gravity: `AreaA` above, `AreaB` below; fits one-way graph edges naturally |
  | `Portal` | both | one-way portals |

  One-way stairs or ladders (collapsing, broken) are degeneration features for later; they will get their own kind or mechanism rather than reuse `Stairs`/`Climb`.
- **One-way openings.** An opening of a `OneWay` `Door`, `Vent` or `Drop` passage is passable only from its `AreaA` side (`PassableFrom` names that face side); an opening of a `Bidirectional` passage is `Both`. (`Drop` included, decided 2026-12-01: gravity makes the drop one-way, and its hole is one-sided as well.)
- **Portals agree with their passage.** A portal's `Direction` equals its passage's: a `Bidirectional` passage uses only bidirectional portals; a `OneWay` passage only one-way portals with `From` on the `AreaA` side and `To` on the `AreaB` side. Mixing (a bidirectional portal behind a one-way door) is not needed now and is not allowed.
- **Realization per kind** (checked once `State == Realized`). A `Planned` passage may already list elements: builders link them one by one through `passageId` and call `MarkPassageRealized` at the end. In every state the links agree in both directions, each element is listed by one passage, and the direction, one-way and secret rules hold; only the table below waits for `Realized`.

  | Kind | Realized by |
  |---|---|
  | `Door` | ≥ 1 opening of kind `Doorway`, `Arch` or `Hole` on vertical faces (a `Hatch` is used only by `Climb` and `Drop`: going through a floor needs a climbing feature or a drop) |
  | `Vent` | ≥ 1 opening of kind `Vent` |
  | `Open` | no openings: in `Region`, faces between the two areas whose boundary doesn't block movement |
  | `Stairs` | ≥ 1 `Stairs` or `Ramp` feature |
  | `Climb` | ≥ 1 `Ladder` or `Rope` feature (plus optional `Hatch`/`Hole` openings) |
  | `Drop` | ≥ 1 `Hole` or `Hatch` opening on a horizontal face with the `AreaA` cell above and the `AreaB` cell below; no climbing feature |
  | `Portal` | ≥ 1 portal |
- When `GraphEdgeId` is set, the passage's areas realize the edge's nodes: `AreaA`'s `GraphNodeIds` contain one end of the edge and `AreaB`'s the other. `Direction` equals the edge's, and for `OneWay` the orientation matches too: `AreaA` holds the edge's `From`, `AreaB` its `To`. Planned areas qualify through their contract lists. Checked in UNDERTAKING_03 (graph consistency).
- `Secret` is the parent builder's contract to the builders realizing the passage: make it hidden. Every opening of a secret passage is secret (structural check, 01). UNDERTAKING_03 checks that `Secret` equals the edge's `Secret` when linked, and that a secret passage is realized by at least one opening, with every route through it crossing a secret opening: an open archway, or a portal or ladder without a secret opening, can't carry a secret edge. Secret nodes need no map field: their areas are found through `GraphNodeIds`.
- `AreaA` and `AreaB` may be areas at any level (e.g. storey ↔ stairwell); the passage is not rewritten as builders go deeper. Every opening realizing it lies on a face between a cell under `AreaA` and a cell under `AreaB` (same space, or across one of its portals).
- One passage serves at most one graph edge; one edge may have several passages (e.g. two doors between the same node regions), unless the edge is a `Chokepoint`: then it has exactly one passage, whose openings may follow each other in series (a corridor with two doors) but never stand side by side; blocking any one of them separates the two nodes across this edge (UNDERTAKING_03). Because every reachable cell belongs to a node, an edge is always a crossing between the cells of its two nodes.

### Portals (type only)

- `LilPortal`: a seamless link between two face rectangles, in different spaces or in distant parts of one space (D3). Used for non-Euclidean degeneration.

```
LilPortal
  Id:            int
  Removed:       bool           // tombstone; see Removal
  From, To:      LilPortalEnd
  Turn:          EnQuarterTurn  // in-plane rotation of To relative to From; seen from To.Side
  Direction:     EnPassageDirection  // Bidirectional or OneWay (From → To); same graph enum as passages

LilPortalEnd (readonly record struct)
  SpaceId: int
  Rect:    LilFaceRect
  Side:    EnFaceSide           // side of the face the player stands on at this end
```

- The player walks into `From.Rect` from `From.Side` and comes out of `To.Rect` on `To.Side`, moving away from it. With `Direction == Bidirectional`, the reverse also works.
- The two ends define a rigid transform (rotation + translation, no scaling or mirroring):
  - the direction into `From` (away from `From.Side`) maps to the direction out of `To` (towards `To.Side`);
  - `From`'s V axis maps to `To`'s V axis rotated by `Turn`;
  - the third axis follows from right-handedness, so the transform never mirrors.
- So the ends may face any directions: a door on a north wall can lead out of an east wall, a wall can lead to a floor hatch. With `R0` between two walls, up stays up.
- Sizes match under the turn: `To.Rect.Size` equals `From.Rect.Size`, with U and V swapped for `R90` and `R270`.
- **Translation:** the centre of `From.Rect` maps to the centre of `To.Rect`. With the sizes matching under the turn, the whole `From` rect maps exactly onto the `To` rect.
- **A portal acts only from its own side.** Crossing an end's faces from its `Side` goes through the portal; crossing them from the other side follows normal geometry. So a doorway can lead elsewhere when entered from the front and be an ordinary doorway from behind. A one-way portal's `To` end is an exit only: crossing it from `To.Side` is normal geometry too.
- **The faces under an end let the player through from its side:** either none of them has a movement-blocking boundary (a portal in open air, e.g. a corridor looping into itself), or one opening covers exactly the end's rect and its kind passes movement (a portal in a doorway, the usual case; never a window).
- **The cells on an end's side** (where the player stands before entering, or appears after leaving) are non-solid and owned. The cells behind the end can be anything, solid included (the portal's opening is the named exception to "no opening against a solid"): from the portal's side the destination is seen instead, so they are never seen through it.
- Two portal ends never share a face on the same side; on opposite sides of one face they may.
- **Locked, secret and one-way portals reuse the opening.** `Locks`, `Secret` and `PassableFrom` live on openings, so a portal needing any of them sits in an opening with exactly its rect, and that opening carries the data. A portal in open air can't be locked, like an `Open` passage. The opening must be passable from the portal's side (`PassableFrom` is `Both` or names that side).
- **Finding portals from the grid.** Faces hold no portal id (4 more bytes per face, +25 % memory, for a few dozen portals). Instead a portal index maps (space, face, side) to (portal, end): `LevelMapEditor` keeps one, rebuilt on construction like the bounds counts, and read-only consumers get a detached copy from `LevelMapQueries.GetPortalIndex(map)`, like `GetStringIds`. Reachability (UNDERTAKING_03) crosses portals through it.

### Entities

- `LilEntity`: anything placed freely rather than snapped to the grid, such as furniture, props, spawn points, markers and the physical form of graph POIs (D2).

```
LilEntity
  Id:        int
  Removed:   bool             // tombstone; see Removal
  Kind:      EnEntityKind     // Marker, Prop, Spawn, Poi (more later)
  Key:       StrId            // semantic key, e.g. "prop.bed.double"; realization picks the asset (D6)
  SpaceId:   int
  Position:  Vector3          // world space within the space, metres; on the mounted face's plane when Mount != None
  Rotation:  Quaternion       // full rotation (D2)
  Anchor:    LilPoint         // cell the entity is in (not solid); its owner is the entity's area
  Mount:     EnMount          // face of the anchor cell it hangs on; None = free-standing
  PoiId:     Guid?            // graph POI this entity realizes; set iff Kind == Poi
```

- `Anchor` answers "which room is it in": the entity's area is the anchor cell's owner, and its theme follows from that area. There is no stored `AreaId`: a copy would go stale on every `SetOwner` (expanding a room hands its cells to children, and the bed moves to the bedroom leaf by itself), and the lookup is O(1). The anchor cell is never solid: a clock on a brick wall is anchored in the air cell in front of it, with the wall's face as `Mount`. `Feature` cells are allowed (a lamp on a staircase); there an entity is free-standing (`Mount == None`) or mounted on the box's boundary faces, since the faces inside a feature box are empty. `Mount` (`EnMount`, see Primitives) answers "what does it hang on", naming one of the anchor cell's six faces. The side is implied (the side facing the anchor cell), so no extra coordinates are needed. Together they are D2's "anchor cell or face".
- **A mounted entity sits on its face:** with `Mount != None`, `Position` is the attachment point (the bottom of a standing object, the back of a wall-hung one, the top of a hanging one) and lies on the mounted face's grid plane within `PositionEpsilon`: `Floor` at `z`, `Ceiling` at `z + 1`, `XMinus` at `x`, `XPlus` at `x + 1`, likewise for Y. The boundary's thickness is not included: realization offsets the asset by half of it (see Floor height). Asset pivots in realization follow this convention (06). A free-standing entity (`Mount == None`) only has to lie in the closed anchor box.
- `Kind == Poi` exactly when `PoiId` is set, and at most one live entity realizes a POI, so POI ↔ entity traceability is unambiguous. Whether the POI exists in the graph and lies in an area realizing its node is checked in UNDERTAKING_03.
- `Key` is always set (`!= 0`): every entity needs a semantic key for realization, markers and spawns too (e.g. `"spawn.player"`).
- `AddEntity` validates all of the above. Cell writes (`SetOwner(…, 0)` or a solid fill under an anchor) are not refused by the editor, which keeps no anchor index for such a rare mistake; the validator catches them.
- Uses: morphers removing a wall know what hangs on it; degeneration mounts furniture on ceilings or walls explicitly, not just by rotation; validation rejects a clock on thin air.
- What a mount needs: `Floor` (standing) needs a floor below, i.e. a movement-blocking boundary on that face or a solid cell under it, so a crate may stand on a grating; wall and `Ceiling` mounts need a `Mountable` boundary or a solid cell behind the face, so nothing hangs on a railing or glass. Ladders and ropes follow the wall/`Ceiling` rule.
- `Position` may lie exactly on a cell's max plane (a clock on a brick mass at `x + 1`, a lamp on a rock ceiling at `z + 1`), so it is checked against the closed anchor box, not the half-open cell.
- A prop's footprint (a 2×1 bed crossing a wall) is not checked here: it needs asset sizes from the theme catalog (06) and grid collision checks (03).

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
  Source:    LilPieceSource   // geometry element it was generated from

LilPieceSource (readonly record struct)
  Kind:  EnPieceSource        // None, Cells, Faces, Opening, Feature, Entity
  Box:   LilBox?              // set iff Kind == Cells: the cells it covers (e.g. a solid pillar)
  Rect:  LilFaceRect?         // set iff Kind == Faces: the faces it covers (e.g. one 3 m wall straight)
  Id:    int                  // non-zero iff Kind is Opening, Feature or Entity: that object's id
```

- `None`: not tied to one geometry element (e.g. a transition piece the realization pass adds between themes). The source space is the piece's `SpaceId`.
- A piece spanning several cells or faces names all of them through `Box` or `Rect`, so editors can highlight its origin and morphers can find pieces to replace.
- **Source shape follows `Kind`** (like canonical cells, each kind uses only its own field):

  | `Kind` | `Box` | `Rect` | `Id` |
  |---|---|---|---|
  | `None` | null | null | 0 |
  | `Cells` | set | null | 0 |
  | `Faces` | null | set | 0 |
  | `Opening`, `Feature`, `Entity` | null | null | a live object of that kind in the piece's `SpaceId` |

  `Box` and `Rect` are coordinates in the piece's space, not references, so they are not checked against the current geometry.
- **Piece fields:** `AssetKey != 0`, `Variant ≥ 0`, `SpaceId` names a live space, and every `Scale` component is > 0 (zero collapses a mesh, a negative value mirrors it and flips its winding in engines).
- **Removal:** a piece references its source object through `Source.Id`, so removing an opening, feature or entity deletes the pieces sourced from it (pieces are output, so they are really deleted, not tombstoned).
- **Staleness is realization's concern:** after a geometry edit, pieces built from those cells or faces may no longer match. 01 guarantees only valid shapes and live references; detecting and regenerating stale pieces (dirty regions or a full re-run) belongs to UNDERTAKING_06.

Asset authoring conventions (D8): 1 m module, pivot at the minimum corner of the cell/face, Z up, +Y forward. Entity assets are the exception: their pivot is the attachment point (see Entities), because entities are placed freely rather than on the module grid.

## Validation in this undertaking

**Reporting.** Issues use the existing `LilIssue`; map checks need more from its subjects and codes:

- **`LilIssueSubject` addresses grid locations:** new fields `SpaceId: int`, `Box: LilBox?` (cells) and `Rect: LilFaceRect?` (faces); one cell is a 1×1×1 box and one face a 1×1 rect, so regions use the same fields. New `EnIssueSubjectKind` values (explicit, `: byte`): objects `Space`, `Area`, `Opening`, `Feature`, `Passage`, `Portal`, `Entity` (`MapId` = id); `Piece` (`MapId` = list index + 1, pieces have no id); table entries `BoundaryType`, `Finish`, `String` (`MapId` = index); locations `Cells` (`SpaceId` + `Box`) and `Faces` (`SpaceId` + `Rect`). The shape follows `Kind` (graph kinds only `GraphId`, object and table kinds only `MapId`, `Cells` only `SpaceId` + `Box`, `Faces` only `SpaceId` + `Rect`), enforced by the constructor; factories such as `Area(id)`, `Cell(spaceId, point)`, `Cells(spaceId, box)`, `Face(spaceId, faceRef)` and `Faces(spaceId, rect)` build them. The graph factories keep their signatures; the constructor change is breaking, which is fine before release.
- **One `EnIssueCode` per check** below, with explicit values in their own ranges (`EnIssueCode` changes from `: byte` to `: ushort` to fit them; it is a result enum, not map data): 200–399 for structural map checks (this undertaking: 200–219 fundamentals, 220–239 references, 240–269 geometry, 270–369 objects), 400–499 for map ↔ graph checks (UNDERTAKING_03). Names follow the graph style, e.g. `MapFaceInsideSolidNotEmpty`, `MapSpaceBoundsNotTight`, `MapOpeningMixedBoundaryTypes`.
- **Flood control:** `CnfValidMapOpt.MaxIssuesPerCode` (default 20, 0 = unlimited). Past the limit the validator emits one summary issue with the same code and severity ("… and N more") and no subjects. The validator scans in canonical order (objects by id, spaces by id, chunks by sorted (Z, Y, X) keys, cells in Z, Y, X order within a chunk), so the surviving issues are the same for the same map. Naturally regional checks report regions: a bounds mismatch names the expected and stored boxes as two `Cells` subjects, an opening check names the opening plus its rect as a `Faces` subject.

Structural checks only (graph consistency and reachability are UNDERTAKING_03). Checks apply to live objects; a removed object (tombstone) is checked only by the rules that name removed objects.

- Table indices on cells and faces are in range.
- Every `StrId` is in range of `Strings`; `Strings[0]` is empty and no string appears twice.
- All cell coordinates, boxes and face rects lie within the coordinate limits (cells in [−`MaxCoordinate`, `MaxCoordinate` − 1], face planes in [−`MaxCoordinate`, `MaxCoordinate`]); entity and piece `Position`s within [−`MaxCoordinate`, `MaxCoordinate`].
- Lookup tables have their "none" entry at index 0 and `Id == index`; object lists have `Id == index + 1`.
- In `BoundaryTypes` and `Finishes`, entry 0 has key 0, every other entry a non-zero key, and no key appears twice; each table holds at most 65 536 entries.
- Every id reference (`SpaceId`, `ParentId`, `ChildIds`, `PassageId`, `OpeningIds`, `FeatureIds`, `PortalIds`, `AreaA`/`AreaB`, cell `Feature`, face `Opening`, piece `SpaceId` and `Source.Id`) is 0 where allowed or names an existing live object. Only a parent's `ChildIds` may name removed children; a removed area's `ParentId` names an existing area, live or removed. Other references held by removed objects are not checked. Checks apply to every list, including those no builder fills in 01.
- No cell, face or owner entry references a removed object, and no live object does (except `ChildIds`, above).
- A removed area has no live descendants (its whole subtree is removed), and its `Bounds` is `null`.
- A removed space has grids holding only defaults and `Bounds == null`.
- Objects that refer to each other share a space: an opening's or feature's `SpaceId` is the space whose grid references it.
- Boundary types: `Kind == None` ⇔ entry 0; entry 0 has no flags; `Thickness` is 0 for entry 0, otherwise 0 < `Thickness` < 1 m (a boundary never swallows a whole cell).
- Every face's boundary kind fits its axis: `Slab` on Z faces, `Wall` and `Railing` on X/Y faces.
- Cells are canonical: `Shape == Full`; `Material == 0` unless `Fill == Solid`; (with the feature rule below) an `Empty` cell is the default cell.
- All floats are finite (no NaN or infinity): `Position`, `Rotation`, `Scale`, `Thickness`, `Inset`.
- Every `Rotation` is a unit quaternion within `RotationEpsilon` (see Conventions).
- `Fill == Feature` ⇔ `Feature != 0`, and the feature box contains the cell.
- Every cell in a feature's `Box` has `Fill == Feature` and `Feature == Id` (with the rule above: no cell outside the box references it).
- A face between two cells of the same feature is fully empty (boundary 0, finishes 0, no opening).
- Every face of an opening's rect references that opening and has a boundary type with `BlocksMovement`; no other face references it.
- Every face of an opening's rect has the same boundary type.
- The opening kind fits its rect's axis: `Doorway` and `Arch` on X/Y faces, `Hatch` on Z faces, the other kinds on any.
- A face between two solid cells is fully empty (boundary 0, finishes 0, no opening).
- A face between a solid and a non-solid cell has finish 0 on the solid side, no opening (except a portal end's opening, see Portals), and either no boundary or one with `BlocksSight`.
- A face with boundary 0 between two non-solid cells has both finishes 0.
- Space `Bounds` equals the tight box of every cell in use (`Fill != Empty` or owned) of that space; `Bounds == null` only when the space has none, and then no opening, feature or entity refers to it.
- An opening's `Rect` lies within its space's bounds (faces on the max edge count as inside).
- Opening `Locks` are sorted by `Type`, then `RequiresPoi`, with no duplicates.
- Every opening of a secret passage is secret (`Opening.PassageId == P` and `P.Secret` ⇒ `Opening.Secret`).
- Passage `Direction` is allowed for its `Kind` (see the direction table).
- Openings of a `OneWay` `Door`, `Vent` or `Drop` passage are passable only from the `AreaA` side; openings of a `Bidirectional` passage are `Both`.
- A `Realized` passage's openings, features and portals match its kind (see the realization table); a `Drop` opening has its `AreaA` cell above.
- A portal's `Direction` equals its passage's; for a `OneWay` passage, `From` on the `AreaA` side and `To` on the `AreaB` side.
- Opening `Inset` values are ≥ 0 and leave a positive clear area (`MinU + MaxU` < rect U size, `MinV + MaxV` < rect V size).
- Opening ↔ passage links agree in both directions: `Opening.PassageId == P` ⇔ the opening is in `P.OpeningIds`. Likewise for the features and portals a passage lists: each is listed by at most one passage.
- Feature `Direction` is set and cardinal for `Stairs`/`Ramp`, `null` otherwise. Feature `Mount` is a wall face or `None` for `Ladder`, `Ceiling` or `None` for `Rope`, `None` otherwise. A mounted ladder or rope has something to hang on at the named face of every cell in its column (ladder) or of its top cell (rope): a `Mountable` boundary, or a solid cell on the other side.
- Portal ends: sizes match under `Turn` (U and V swapped for `R90`/`R270`).
- Each portal end's faces are passable from its side: no face has a movement-blocking boundary, or one opening has exactly the end's rect, a kind that passes movement, and is passable from that side (`PassableFrom` is `Both` or that side).
- The cells on each portal end's side are non-solid and owned.
- No two portal ends share a face on the same side (the two ends of one portal included).
- Area tree: ids unique, parent/child links consistent, no cycles, `Depth` matches.
- `GraphNodeIds`: sorted, no duplicates; a `Finalized` area has at most one (a `Planned` one may have any number); a `Reserved` area has none; an expanded area's list equals the union of its live children's. (Whether the ids exist in the graph is UNDERTAKING_03.)
- Every opening of a passage lies on a face between a cell under its `AreaA` and a cell under its `AreaB`; for an opening at a portal end, the cell on the portal's side is under one of them and the cell on the other end's side under the other. When `Region` is set, every opening of the passage in `AreaA`'s space lies within it (for a passage across a portal, the openings at the end in `AreaA`'s space).
- Every owner id in `Owners` is an existing live leaf area of that space.
- Theme path: an area that sets `Zone` resolves to a non-zero subtheme, and one that sets `Subtheme` resolves to a non-zero theme (no level below an unset one). Whether the combination exists in the catalog is UNDERTAKING_06.
- A `Reserved` area is a leaf (it has no live children).
- Area states: `Planned` and `Finalized` areas have no live children; an `Expanded` area has at least one.
- Every area's `Bounds` equals the tight box of the cells owned by it and by its descendants in the same space (`null` when there are none). A child's `Bounds` lies within its parent's only when both are in the same space (a child may sit in another space, e.g. the inside of a room bigger on the inside).
- A leaf with no owned cells (`Bounds == null`) is allowed: usually a builder bug, but harmless. Reported as a warning (`EnIssueSeverity.Warning`, code `MapLeafWithoutCells`), which never fails validation.
- Every face with a non-`None` boundary type has an owned cell on at least one side.
- Entity anchors lie inside the space bounds and in an owned cell; `Position` lies in the closed anchor box `[x, x+1] × [y, y+1] × [z, z+1]` (with the named epsilon `PositionEpsilon` = 0.01 m for float noise: ~10× the float spacing at `MaxCoordinate`, far below anything visible).
- The entity anchor cell is not solid; `Key != 0`; `Kind == Poi` ⇔ `PoiId != null`; `PoiId`s are unique among live entities.
- An entity with `Mount != None` has its `Position` on the mounted face's plane (within `PositionEpsilon`).
- An entity with `Mount != None` has support at the named face of its anchor cell: for `Floor`, a boundary with `BlocksMovement` or a solid cell below; for wall faces and `Ceiling`, a `Mountable` boundary or a solid cell behind.
- Piece sources match their `Kind` (see the source table); `Source.Id` names a live object of that kind in the piece's space; `AssetKey != 0`, `Variant ≥ 0`, every `Scale` component > 0.
- All lists sorted by id; no gaps or duplicates (removed objects stay in place, so this holds after removals).
- Id lists inside objects are strictly ascending (sorted, no duplicates): area `Tags` and `ChildIds`, passage `OpeningIds`, `FeatureIds` and `PortalIds`.

**Running it.** The public entry point mirrors `LevelGraphValidation`:

```csharp
public static class LevelMapValidation   // Api/
{
  public static LilResult Validate(LilWorld world, CnfValidMapOpt validatorOpt,
                                   CancellationToken cancellationToken = default);
}
```

- It takes the world, not the map: in 01 only `world.Map` is read; UNDERTAKING_03 adds the map ↔ graph checks to the same entry point, so callers never change. The editor app calls it after hand edits and after loading.
- A fresh internal `MapValidator` per call; read-only, deterministic, warnings included. Not safe while another thread edits the map (one editor per map; validate between edits).
- **Gated stages**, like the graph validator: an error in a stage skips the later ones, which would index out of range or report thousands of follow-up errors.
  1. Fundamentals: non-null containers, dense ids, table sizes, chunk keys in range (strictly ascending keys need no check in memory: `LilChunkGrid` guarantees them by construction, and the reader enforces them for loaded bytes). All-default chunks are allowed here: generation never frees chunks, so maps in memory normally have them (only the reader rejects them).
  2. References: every id and index reference in range and live.

  Stages 1 and 2 are what `LevelMapEditor` construction needs (see Loading untrusted data), written once in an internal helper: the editor throws `ArgumentException` with the first issue's message, the validator reports all of them.
  3. Structure: the rest of the list above.
  Each stage reports everything it finds, subject to `MaxIssuesPerCode`.
- **Cancellation:** the token is checked between stages, between checks and once per chunk inside per-space and per-chunk scans (1024 cells of work per check, so it costs nothing; a full scan responds within about a millisecond). Cancelling throws `OperationCanceledException`; the validator only reads, so nothing needs undoing.
- **`Enabled` gates only the generators' runs** (graph validation after graph generation, map validation in the finalization phase). Public entry points and the validators themselves always validate; `GraphGenerator` and `LevelGenerator` check `Enabled` before running them (done 2026-11-30, so `LevelGraphValidation.Validate(world, CnfValidGraphOpt.Default)` no longer silently checks nothing).

## Phases

Each phase needs only the ones before it, with these exceptions: phase 3 needs nothing and can run alongside phase 2; phases 6 and 7 can swap; phase 11 needs only phases 5 and 7; phase 12 is easiest after phase 9 (test maps built through the editor), though hand-built maps work too.

1. **Review design.** Done 2026-11-30: point-by-point review and consistency pass; decisions mirrored in `MAP-NOTES.md`.
2. **Primitives.** Done 2026-11-30. `CoordinateLimits`, `LilBox`, `LilFaceRef`, `LilFaceRect`, `LilInset`, `EnFaceSide`, `EnQuarterTurn`, `EnMount`, face addressing and U/V axis helpers; compass mapping in `EnDir`'s XML docs (done early, 2026-11-30). Tests: containment, intersection, face/neighbour mapping, negative coordinates.
3. **Layer counts.** Done 2026-11-30 (`Internal/Generator/Map/Editor/LayerCounts.cs`). `LayerCounts` (per-axis layer counts and the tight box they imply; internal helper of `LevelMapEditor`, see Bounds tracking). Tests: the box grows when a cell beyond an edge is added, shrinks past every emptied layer when an edge layer empties, becomes empty when the last cell is removed, and matches a box computed from scratch after a seeded random sequence of adds and removes.
4. **Grid.** Done 2026-11-30. `LilChunkGrid<TChunk>`, `LilGeometryChunk`, `LilOwnerChunk`, `LilCell`, `LilFace`, public read helpers and internal raw writes on `LilSpace`, box helpers and the cached accessor. Struct sizes pinned (see Cell and face). Tests: the default `LilCell` is `Empty` and `Full`; sparse allocation, reads of missing chunks, chunk borders, negative coordinates (the floor-division examples on all three axes, Z with its own shift), (Z, Y, X) enumeration order independent of allocation order, coordinate limits (cell writes at −8192 and 8191 succeed, at −8193 and 8192 throw; a face write on plane 8192 succeeds, on 8193 throws; a box with any cell beyond the limit is rejected), face ownership at max edges, owner writes not allocating geometry chunks; a roof write on top of a 4-high box allocates exactly one layer of face-only chunks; `SortedKeys` is current right after a chunk is allocated.
5. **Map data model**, in four subphases (5b needs only phase 2; 5c and 5d need 5a). Done 2026-11-30.
   - **5a. Records.** Done. `LilMap` contents: every record (type-only ones included), string table, lookup tables (a new map holds entry 0 of each), `Removed` fields, live enumeration of object lists (`IMapObject`, `MapObjects.Live`). Records are mutable `sealed record`s like the graph's; enums without a "nothing" member start at 0 with their first listed member (see Conventions). Tests: enum values pinned; a new map holds exactly the entry-0 tables and empty object lists; `Live` skips tombstones and keeps order; record defaults (identity rotations, unit scale, empty lists).
   - **5b. Issue subjects.** Done. `LilIssueSubject` extended with `SpaceId`, `Box`, `Rect` and the map kinds (see Reporting); the constructor enforces the shape per kind. Issue subject tests (`LilIssueSubject` extended with `SpaceId`, `Box`, `Rect` and the map kinds; see Reporting): the shape is enforced per kind; each factory produces a valid subject; the graph factories are unchanged.
   - **5c. Queries.** Done. `LevelMapQueries` (`GetStringIds`, `GetPortalIndex` built from the map (`LilFaceSideRef` → `LilPortalEndRef`, lowest portal id wins on a shared face side), `ResolveTheme(map, areaId)` returning `LilThemePath`, with the prefix and reset rule (see Theme inheritance), `BlocksMovement`, `BlocksSight`; broken references throw `InvalidOperationException`); the opening kind table as `EnOpeningKind.GetPasses()` returning `LilOpeningPasses` (`Data/Result/Map/OpeningKinds.cs`). Tests: `GetStringIds` is ordinal, detached from the map, and maps duplicates to the lowest id; a window face blocks movement but not sight, a doorway face blocks neither (`LevelMapQueries.BlocksMovement`/`BlocksSight`, on a hand-built map); `GetPortalIndex` finds both ends of a portal.

     `ResolveTheme` tests: only `Zone` set keeps the parent's theme and subtheme; `Subtheme` set keeps the theme and drops the parent's zone; `Theme` set drops subtheme and zone; values inherit across several levels; an area with no theme-setting ancestor resolves to nothing; `Builder`, `Tags`, `Role`, `Priority` and `Seed` are not inherited (no helper reads them from ancestors).
   - **5d. Copy and test helpers.** Done. Extend `WorldCopy` to deep-copy the map (plain data, no caches to carry; spaces through the internal `LilSpace.DeepCopy`, which clones every chunk; brought forward into 5a so the existing copy tests stayed green). Test helpers (test project, shared, in `Tests/Helpers/`; `DeepAssert` with both modes done early, 2026-11-30; the grid special case added here):
     - `DeepAssert.Equal(expected, actual)`: reflection-based structural comparer walking public properties, lists, arrays and dictionaries, so new fields are compared without maintenance. Reports the path of the first difference (e.g. `Spaces[0].Geometry chunk (0,0,1) cell 17 Fill: Empty ≠ Solid`). Named special cases only: chunk grids compare the union of chunk keys with a missing chunk equal to an all-default one; the internal `SortedKeys` cache is ignored; floats compare exactly.
     - `DeepAssert.NoSharedReferences(source, copy)`: same walker, asserts no mutable reference object is shared; used for `WorldCopy`.
     - A fully populated fixture map: every field of every map type non-default at least once (type-only records included, nullable fields both set and unset, at least one removed object of each kind, negative coordinates, several chunks and spaces), plus a guard test that walks it by reflection and fails when some property is never non-default, so a new field must be added to the fixture. Since 2026-12-01 it is `TestMaps.FullyPopulated` in the tests' `Helpers/`, built through the editor and kept valid (see the next History line). Exempt from the guard until they can vary: `LilCell.Shape` and `LilCondition.Type` (single-member enums).

     Tests: a copied map shares no mutable state with its source (`NoSharedReferences`) and equals it (`DeepAssert.Equal`); a write to the copy's grid or records doesn't reach the source; a missing chunk equals an all-default one, a differing cell is reported with its chunk and cell, and chunk allocation order doesn't matter.
6. **Serialization.** Done 2026-12-01. Map section in the world binary format (layout: see Loading untrusted data); update the pinned-bytes test. `WorldBinaryFormat.FormatVersion` stays unchanged (no compatibility with old saves until Early Access). Tests: round trip of the fully populated fixture, an empty map and multiple chunks, compared with `DeepAssert.Equal`; re-serializing a loaded map gives identical bytes (`write(load(write(map))) == write(map)`); all-default chunks are skipped, so the same content written through different histories gives identical bytes. Hardening tests (see Loading untrusted data): the fixture's bytes cut at every offset before the grid region, and at a stride plus the last 64 bytes inside it (cuts within raw chunk bodies all fail the same way), throw `InvalidDataException` and nothing else; deterministic seeded byte flips throw `InvalidDataException` or load, never another exception or out-of-memory (the editor half of this test moved to phase 8); a hand-made section with count `int.MaxValue` is rejected before allocating; unsorted, duplicate or out-of-limit chunk keys and all-default chunks are rejected. Replace the hand-written `AssertSameWorld` in `LevelGenWorldSerializerTests` with `DeepAssert.Equal`, so the whole world (graph included) has one comparer (done early, 2026-11-30). Done early for the graph section (2026-11-30): bounded string reads, counts checked against the bytes left (`count × minimum element size ≤ Remaining`), and section lengths checked against a seekable stream's real length; the map section reuses these helpers.
7. **Validation: fundamentals and references.** Done 2026-12-01. Stages 1 and 2 live in the internal `MapIntegrity` (`CheckFundamentals`, `CheckReferences`, and `ThrowIfBroken` for phase 8's editor construction: stage 2 only after a clean stage 1, cap 1 per code, `ArgumentException` with the first issue); `MapValidator` runs them as gated stages (stage 3 empty until phases 11–12) with an `AfterStageHook` test hook. Codes: 200–219 fundamentals (`MapNull`, `MapListNull`, `MapEntryNull`, `MapIdNotDense`, `MapTableTooLarge`, `MapChunkKeyOutOfLimits`), 220–239 references (`MapStringIdOutOfRange`, `MapReferenceMissing`, `MapReferenceRemoved`, `MapTableIndexOutOfRange`, `MapGridReferenceMissing`, `MapGridReferenceRemoved`; grid references have their own codes so a capped flood of cell issues never hides object issues). Grids of removed spaces are checked too. Shared limits moved: `LilMap.MaxTableCount`, `ChunkAddressing.MaxKeyXY`/`MaxKeyZ`/`IsKeyInLimits`/`CellAt`. Earlier (2026-11-30): the public `LevelMapValidation.Validate(world, opts, cancellationToken)` entry point around the placeholder `MapValidator`, `CnfValidMapOpt.MaxIssuesPerCode` with the per-code cap and summary issue in `IssueCollector`, `EnIssueCode : ushort`, and the entry-point tests (null arguments throw `ArgumentNullException`, an already-cancelled token throws `OperationCanceledException`, repeated calls give identical results, a live token gives the same result as `CancellationToken.None`). Remaining: gated stages in `MapValidator` (see Running it), with stages 1 (fundamentals) and 2 (references) written once as the internal helper that `LevelMapEditor` construction reuses (phase 8), their `EnIssueCode`s (200 range), and cancellation between stages, checks and chunks. Tests: one per check of these stages on hand-made broken maps, each reporting its code with the expected subjects; an error in stage 1 skips stage 2; map `Validate` with default options still reports errors on broken data (the graph side is already covered); a token cancelled between stages (through a test hook, like `GraphCancellationTests`) stops the scan.
8. **Editor core.** `LevelMapEditor` (see Writing a map), in subphases: 8a construction, strings, tables, spaces (done 2026-12-01); 8b areas and states (done 2026-12-01); 8c geometry and ownership writes with bounds (done 2026-12-01); 8d default fill (done 2026-12-01). Done 2026-12-01. API style (decided 2026-12-01): `Add*` take plain strings, which the editor interns, and object creation takes spec records in `Data/Edit/Map/` (`LilBoundaryTypeSpec`, `LilAreaSpec`, …; caller-set fields only, the editor sets ids, links, seeds and states). `AddOpening`, `AddFeature`, `AddPassage`, `AddPortal` and `AddEntity` are created in phase 9 together with their rules, so no half-built object (an opening without stamps, a feature without cells) ever exists. The original phase text:
   - construction: runs the stage 1 and 2 checks, then rebuilds the interner, all counts, the table dictionaries and the portal index from a map;
   - `Intern`, `TryGetStringId`;
   - object creation (`Add*` without the per-kind rules of phase 9: ids, parent/child links, `Depth`, derived seeds), table deduplication and key lookups (`TryGetBoundaryType`, `TryGetFinish`);
   - `SetOwner` (bounds of leaf, same-space ancestors and space), geometry writes (space bounds);
   - filling ownership of child areas by the default rule (built on `SetOwner`);
   - area state transitions (`AddArea` expanding a `Planned` parent, `FinalizeArea`, `ResetArea`).

   Tests: interning is deterministic and deduplicates; an editor constructed on an existing map continues interning with the same ids; `TryGetStringId` sees strings interned through the same editor; construction on a map with a bad reference throws `ArgumentException`; an editor constructed on a loaded map keeps its bounds tight on later writes; an editor built on a loaded map with seeded byte flips (moved from phase 6) either works or throws `ArgumentException`.

   Editor, ownership and bounds tests: claiming a cell grows the bounds of the leaf, every same-space ancestor and the space; losing one shrinks them (to `null` for an area that loses its last cell); moving a cell between siblings updates both leaves and leaves the common parent unchanged; ancestors in another space are skipped; space bounds ignore face-only writes and writes that leave a cell's in-use state unchanged (e.g. one owner replaced by another), and become `null` when the last cell is cleared; bounds after a seeded random sequence of writes equal the tight boxes computed from the grids; an editor constructed on a copy, or on the map mid-sequence, continues exactly like the original editor (same bounds, ids and strings after the same further writes: pause/resume), and writes through it leave the source map untouched. Default fill: child overrides parent, higher `Priority` wins, ties go to the lower `Id`, cells no child takes become owner 0.

   Public-API tests: every method rejects unknown or removed ids, coordinates beyond the coordinate limits and out-of-range table indices with the documented exception, and a rejected call leaves the map unchanged (`DeepAssert.Equal` with a copy taken before); `AddArea` assigns `Count + 1`, appends to the parent's `ChildIds`, sets `Depth` and derives the seed from the parent seed and child index (roots from the world seed and root index); `AddArea` under a `Planned` parent makes it `Expanded`; `FinalizeArea` on an area with live children throws; `SetCell` with a non-canonical cell (e.g. `Empty` with a `Material`) throws and changes nothing; a boundary type added with flags reads back the same flags; the editor's portal index matches `GetPortalIndex`.

   Table tests: adding the same boundary type or finish twice returns the same index; the same key with different fields throws; `TryGetBoundaryType`/`TryGetFinish` find added entries on a newly constructed editor; adding the 65 537th entry throws (loop test).
9. **Editor rules.** In subphases (planned 2026-12-01): 9a passages and entities (done 2026-12-01); 9b openings and features (done 2026-12-01); 9c portals, the portal transform and `MarkPassageRealized` (strict realization: at least one required element, and every linked element of the kinds the table names fits the kind) (done 2026-12-01). The `Add*` rules (see Writing a map) for openings (stamping, movement-blocking boundary, one boundary type, kind and orientation, within bounds, no face already cut, inset, passage secrecy and direction), features (empty cells, inner faces), portals (sizes, passable faces, cells on each side, unused face sides, passage direction), passages (live distinct areas, direction per kind) and entities (anchor, mount plane, POI link); passage links (`passageId` on `AddOpening`/`AddFeature`/`AddPortal`, `MarkPassageRealized`).

   Tests: adding a portal on faces that block movement without a matching opening throws; a point at the centre of `From.Rect` maps to the centre of `To.Rect` for every `Turn`, and the transform maps `From`'s V axis as specified; `AddFeature` over a non-empty cell throws and changes nothing; `AddFeature` clears the faces inside its box (a staircase box across a slab plane leaves no slab inside); `AddFeature` over part of an opening throws; `AddEntity` with `Kind == Poi` but no `PoiId`, or a `PoiId` on another kind, throws; a wall-mounted entity off its face plane throws; an anchor in a solid cell throws; after `SetOwner` moves an anchor cell to a child area, the entity's area (owner lookup) is the child; `AddOpening` stamps its id into every face of its rect; `AddOpening` across two boundary types, on a face without a movement-blocking boundary (open face, curtain), over a face already cut by another opening, outside the space bounds, or with an inset leaving no clear area throws; `AddOpening` with a non-secret opening on a secret passage, or with `PassableFrom` not matching a `OneWay` passage, throws; a `Doorway` on a slab or a `Hatch` on a wall throws; a `Window` on a slab is accepted; `AddPortal` with sizes that don't match under `Turn`, with a solid or unowned cell on an end's side, or on a face side already used by another portal end throws; a one-way portal on a `Bidirectional` passage throws; `AddPassage` with `AreaA == AreaB`, or with a direction its kind doesn't allow (e.g. a `OneWay` `Stairs` passage), throws; passing `passageId` inserts the new id into the passage's list in ascending order (and sets the opening's `PassageId`).
10. **Editor removal.** In subphases (planned 2026-12-01): 10a openings, features, portals, passages, entities (done 2026-12-01); 10b areas and spaces (done 2026-12-01). Done 2026-12-01. The removal methods (`RemoveArea`, `RemoveOpening`, `RemoveFeature`, `RemovePortal`, `RemovePassage`, `RemoveEntity`, `RemoveSpace`; see Removal).

    Tests: `RemoveFeature` leaves empty cells and empty inner faces; `RemoveArea` with an entity anchored inside succeeds (the unowned anchor is then a validator error, phase 12); the portal index forgets a removed portal; `ResetArea` after removing all children returns the area to `Planned`.

    Removal tests: each helper clears every reference to its object and sets `Removed`; `RemoveOpening` deletes the pieces sourced from it and keeps the others; `RemoveArea` removes the whole subtree, turns its cells into owner 0 and shrinks the bounds of the remaining ancestors and the space (removed areas get `Bounds == null`); `RemoveArea` throws while a live passage refers to the subtree, and changes nothing then; `RemoveSpace` throws while its grids hold data; removed children stay in `ChildIds`, so siblings' seeds are unchanged and children added after a re-expansion get indices after the tombstones; the next id after removals is still `Count + 1`; live enumeration skips removed objects in id order.
11. **Validation: geometry checks.** Done 2026-12-01 (subphases 11a, 11b below). Stage 3 structural checks (see Validation in this undertaking) on the grid and tables: table entries and keys, boundary types and their axes, canonical cells, finite floats and unit rotations, features' cells and inner faces, faces next to solid cells, finishes on faces without a boundary, space bounds and coordinate limits. Tests: one per check, hand-made broken maps, each reporting its code with the expected subjects; a reference error skips the structure stage; the cap emits exactly `MaxIssuesPerCode` issues plus one summary; the reported issues are identical across runs.
    - 11a (done): tables, values and limits, canonical cells (`MapGeometryChecks`, codes from 240).
    - 11b (done): feature cells and inner faces, boundary axes, faces next to solid cells, finishes on open faces, space bounds, removed spaces.
    - Code ranges: 240–269 geometry (phase 11), 270–369 objects (phase 12; decided 2026-12-01, map ↔ graph checks moved to 400–499).
12. **Validation: object checks.** Done 2026-12-01 (subphases 12a–12c below). The remaining stage 3 checks: openings (faces, boundary type, kind and axis, bounds, locks, inset), passages (direction, one-way and secret openings, realization, links, `Region`), portals (sizes, passable faces, cells on each side, shared faces), the area tree (links, states, `GraphNodeIds`, roles, bounds, theme path), ownership (live leaves, boundary faces), entities (anchor, position, mount and support, POI link), pieces, and ordering of id lists. Tests: one per check, hand-made broken maps, each reporting its code with the expected subjects; a valid hand-made map gives `Success` with no issues; plus valid edge cases that must pass, e.g. a planned storey leaf whose contract names {A, B}.
    - 12a (done): openings (faces, boundary type, kind and axis, bounds, locks, inset) and features (direction, mount, support); undefined enum values (`MapEnumUndefined`).
    - 12b (done): passages (direction, secret and one-way openings, realization, links, opening places and `Region`) and portals (direction and sides, sizes, passable ends, cells on each side, shared faces).
    - 12c (done): areas (links, cycles, depth, roles and states, `GraphNodeIds`, theme path, bounds, removed areas, leaves without cells as a warning), ownership, entities, pieces, ordering of id lists.
13. **Docs.** Done 2026-12-01. Rewrite the Map section of `GENERATOR.md` to match; write the `MAP.md` overview (the file is empty so far).

## Done when

- A hand-made map (one room, a door, a window, a few entities) can be built in a test, validated, serialized and loaded back identically (`DeepAssert.Equal`, and identical bytes on re-serialization).
- The fully populated fixture round-trips, and its guard test passes.
- `dotnet build` and `dotnet test` pass with no new warnings.
- `GENERATOR.md` no longer describes the old Area/Room/Cell model.

## Open questions

None at the moment.

### Answered

- **Ids:** `int` per object type, in creation order.
- **Area states:** `Planned` (no children, list is a contract), `Expanded` (has children), `Finalized` (leaf, done); re-expansion goes back to `Planned`; no `Planned` area after the last step.
- **Removal:** removed objects stay in their list as tombstones (`Removed`), keeping ids dense and references valid; removal helpers clear live references first; removed children keep their `ChildIds` position, so sibling seeds never shift; no compaction.
- **Strings:** interned into `LilMap.Strings` from the start. The list is plain data; the interner (string → id dictionary) lives in `LevelMapEditor` and is rebuilt from the list whenever an editor is constructed.
- **Format version:** not bumped for now; compatibility of saved data matters only from Early Access on.
- **Rotation:** `Quaternion`, unit length within `RotationEpsilon` = 1e-4.
- **Chunk size:** 16×16×4 (was 16³): Z padding at most 3 cells, the face-only roof layer bounded, every per-chunk array below the Large Object Heap threshold.
- **Owner storage:** separate owner grid next to the geometry grid, both built on a generic chunk grid. Ownership is stored data and the source of truth for area shapes; the priority rule only fills it initially.
- **Locks on openings:** each opening keeps its own copy of the conditions (`LilCondition`) it requires.
- **Passage kinds and direction:** doors, vents and portals may be one-way; open ground, stairs and climbs are bidirectional; drops are one-way by gravity. Realized passages are realized by the elements their kind names; a `Door` by doorways, arches or holes in walls, never by a floor opening.
- **One-way openings:** `LilOpening.PassableFrom` (the opening's own copy of direction) says which side can open or pass it.
- **Entity area:** derived from the anchor cell's owner (no `AreaId`); anchor never solid; `Kind == Poi` ⇔ `PoiId`, one entity per POI; mounted entities' `Position` lies on the face plane.
- **Cancellation:** editor calls atomic (no token); map steps check the token only before their first write; validation cancellable per stage, check and chunk; serialization and copy not cancellable (linear; revisit if needed).
- **Public map validation:** `LevelMapValidation.Validate(world, opts, cancellationToken)` in `Api/`, gated stages (fundamentals, references shared with editor construction, structure); `Enabled` only gates the generator's run.
- **Issue subjects:** map objects, table entries, cell boxes and face rects (`SpaceId` + `Box`/`Rect`); one code per check (200–399; 400–499 for 03), capped per code, scanned in canonical order.
- **Loading untrusted data:** the reader bounds every allocation by the bytes present, checks string lengths, assigns ids and requires canonical chunks; the editor checks the references it indexes with on construction; the validator does the rest.
- **Tables:** `Key` identifies an entry (unique, non-zero except entry 0); `Add*` deduplicates identical entries and throws on a conflicting one; at most 65 536 entries per table.
- **Pieces:** source shape follows `Kind`; removing an object deletes the pieces sourced from it; stale pieces after geometry edits are UNDERTAKING_06.
- **Opening kinds:** fixed movement/sight behaviour per kind (windows pass sight only); one boundary type per opening; kind fits orientation.
- **Faces inside features:** always empty, so a stairwell needs no hole object; railings, walls and openings (hatch with lid, lock, secret) only on the box's boundary faces.
- **Edge properties:** `Secret` is copied to the passage (contract) and its openings (what the game reads); `Chokepoint` (exactly one passage, openings in series) and one-way orientation (`AreaA` holds `From`) are UNDERTAKING_03 rules, with no map field.
- **Space and area bounds:** nullable and always tight (grow and shrink with every write), kept by per-layer counts in `LevelMapEditor` (never stored in the map); cover cells in use, not face-only chunks.
- **Map writes:** all writes go through the public `LevelMapEditor` (`Api/Editor/`), used by the generator and the editor app alike; it holds the interner and the bounds counts, creates objects and validates every call. The map stays plain data with public reads and internal raw grid writes. Read-only helpers live in `LevelMapQueries` (`Api/`).
- **Portals:** each end names its side; a quarter turn plus the ends' orientations give a rigid transform (rect centre to rect centre), so ends may face any direction. A portal acts only from its side; its faces are open or exactly one opening that passes movement (allowed even against a solid behind it), which carries locks, secrecy and direction; found through a portal index, not a face field. `Direction` uses the graph's `EnPassageDirection`, like passages, and equals its passage's.
- **Area bounds across spaces:** containment is checked only between areas in the same space.
- **Unowned cells:** allowed and mean free void that any builder may claim. Entity anchors, at least one side of every boundary face, the cells on each portal end's side, and every reachable cell must be owned.
- **Reserved void:** deliberate gaps are owned by a leaf with `Role == Reserved`; never free, never reachable.
- **Faces next to solid cells:** solid ↔ solid faces are empty; solid ↔ non-solid faces either carry an opaque boundary (solid surface hidden) or none (surface from `Material` or cladding on the open side); never an opening, except a portal end's opening.
- **Boundary behaviour:** `Kind` names the family, `Flags` (`BlocksMovement`, `BlocksSight`, `Mountable`) the behaviour; rules read flags only. See-through boundaries stand only between non-solid cells; openings cut only movement-blocking boundaries; floors are movement-blocking horizontal boundaries; mounts need a floor below or a mountable boundary behind. Railing height comes from the grid.
- **Canonical cells:** each `Fill` uses only its own field; `Shape.Full = 0`; `Material` only on solid cells; "in use" = not `Empty` or owned.
- **Finish 0:** hidden sides must be 0; on a visible surface 0 means the theme's default finish (realization, 06).
- **Floor height:** all boundaries, slabs included, are centred on the grid plane; a floor is any movement-blocking horizontal boundary. Floor heights depend on the slab type; features read the slab at their ends, and entity positions stay on the grid plane (realization adds half the thickness).
- **Entities on faces:** cell `Anchor` plus `Mount` (which face of the anchor cell it hangs on); a mounted position lies on that face's grid plane, a free-standing one in the closed anchor box.
- **Chunks:** kept (growth, uniform addressing, per-chunk bookkeeping). `Dictionary` lookup plus cached (Z, Y, X) sorted keys; floor division by shift and mask; canonical serialization skips all-default chunks; coordinates within ±2¹³ (float precision of positions, ~1 mm).
- **Enums:** enums in map data declared `: byte` (others may be wider; `EnIssueCode` becomes `ushort`); grid struct sizes pinned (cell 8, face 12, owner 4 bytes).
- **Theme inheritance:** 0 = inherit; (`Theme`, `Subtheme`, `Zone`) is inherited by prefix, and setting a level resets the ones below; values read through one resolving helper. `Builder`, `Tags`, `Role`, `Priority`, `Seed` don't inherit.
- **Areas ↔ nodes:** `GraphNodeIds` lists the nodes a subtree realizes; finalized leaf at most one, planned leaf any number (its contract), expanded area = union of children, reserved area none. Transit space always belongs to a node.
- **Passages ↔ edges:** passages may join areas at any level; one passage serves at most one edge, one edge may have several passages (a chokepoint edge exactly one).
- **Area growth:** areas may claim free void; ownership writes go through one helper that keeps the bounds of the leaf, its same-space ancestors and the space tight. Expansion order (UNDERTAKING_04) keeps results deterministic.

## Notes

- Copying the whole world on every publish is accepted: in the game a map is generated once in one go, and the editor is an internal tool where a full copy per step is fine.
- The old `LilArea`/`LilRoom`/`LilCell`/`LilWall` model of `GENERATOR.md` was never implemented, so nothing needed migrating.

## History

- 2026-11-28: First draft, from the discussion recorded in `MAP-NOTES.md`.
- 2026-11-28: Openings work in floors and ceilings (`LilInset`, `Hatch`); ladders and ropes as features; passage direction with `Climb`/`Drop`.
- 2026-11-28: Answered open questions: `int` ids, interned strings, no format version bump, quaternions.
- 2026-11-28: Ownership is stored data in a separate owner grid; generic `LilChunkGrid<TChunk>` shared with geometry.
- 2026-11-28: Chunk size fixed at 16³.
- 2026-11-28: Openings keep their own copy of locks; all open questions closed.
- 2026-11-28: Unowned cells mean void; ownership requirements for entities, boundary faces and reachable cells.
- 2026-11-28: "Zero means none" split into lookup tables (fixed entry 0) and object lists (ids from 1).
- 2026-11-28: Validation gaps filled: reference integrity, same-space rule, boundary thickness, finite floats, unit quaternions, feature box coverage, opening rect within bounds, opening ↔ passage links.
- 2026-11-29: Nullable space bounds; `EnDir` compass mapping; locks as `LilCondition`; portal sides and quarter turn; `LilPieceSource`; area bounds containment only within one space.
- 2026-11-29: Free vs. reserved void (`EnAreaRole`); leftover cells after expansion become free void; areas may grow into free void, with bounds growing through the ownership helper; claim order note.
- 2026-11-29: Space and area bounds are tight (shrink as well as grow), kept by per-layer counts; area `Bounds` nullable; validator checks equality with the tight box.
- 2026-11-29: Meaning of `GraphNodeIds` (subtree contract, leaf ≤ 1 node, union rule); passages between areas at any level; one passage per edge at most.
- 2026-11-29: Theme inheritance: 0 = inherit, prefix rule with reset, resolving helper; reserved-area theme note dropped.
- 2026-11-29: Faces next to solid cells (empty inside masses; boundary or cladding on surfaces); slabs stay centred, with consequences for floor height, features and entities.
- 2026-11-29: Entities get `Mount` (face of the anchor cell they hang on); position checked against the closed anchor box.
- 2026-11-29: All enums `: byte`; target struct sizes stated and pinned by a test.
- 2026-11-29: Chunks kept and specified: dictionary lookup with cached (Z, Y, X) order, floor-division addressing, box helpers and accessor, canonical serialization, coordinate limits.
- 2026-11-29: String interner moved to the generator side (`MapStringInterner`); `LilMap.Strings` is plain data; public `TryGetStringId` by linear scan.
- 2026-11-29: `TryGetStringId` replaced by `GetStringIds` (detached ordinal dictionary, shared with the interner).
- 2026-11-29: Round-trip equality: test-only `DeepAssert` (structural compare, no-shared-references mode), fully populated fixture with guard test, byte-identical re-serialization; `AssertSameWorld` replaced.
- 2026-11-29: Review nits: `EnMount` shared by entities and features (ladders and ropes get `Mount`, `Direction` only for stairs and ramps); `LilFaceRect.Plane` defined; chunk equality attributed to `DeepAssert`; entity `Key` is semantic.
- 2026-11-29: Phases cover bounds tracking (space in phase 3; areas, rebuild and copy in phase 4; rebuild on load in phase 5), the ownership-write helper and `ResolveTheme`, with tests; `MAP.md` is written, not updated.
- 2026-11-30: Tombstones for removed objects: `Removed` flag on every object type, removal helpers, live children and leaves, seeds stable under removal (re-expansion re-rolls), validation of removed objects.
- 2026-11-30: Area states defined (`Planned`, `Expanded`, `Finalized`, transitions); the one-node limit applies to finalized leaves only, so a planned leaf's contract may name several nodes; reserved areas list no nodes.
- 2026-11-30: Map writes go through an internal `MapEditor` (interner, `SetOwner`, geometry writes, stamping, default fill, removal, bounds counts); `LilSpace` keeps public reads and internal raw writes; counts never enter the map, so copying and loading need no rebuild; `MapStringInterner` folded into the editor; `LayerCounts` helper in phase 3.
- 2026-11-30: Map editor made public (`LevelMapEditor` in `Api/`) because the editor app edits maps: object creation (`Add*`), `TryGetStringId`, world seed for root seeds, input validation with no partial changes, one editor per map, public-API tests.
- 2026-11-30: Chunk size changed from 16³ to 16×16×4: memory budget counted with chunk padding (~47 MB instead of ~75 MB for the 300×150×18 example), roof face-only layer named and bounded, per-chunk arrays below the LOH threshold; per-axis shift and mask.
- 2026-11-30: `MaxCoordinate` lowered from 2²⁰ to 2¹³ (±8 km) because of `float` precision of positions (spacing ≤ ~1 mm); positions limited too; anchor check uses `PositionEpsilon` = 0.01 m.
- 2026-11-30: Boundary behaviour as flags (`BlocksMovement`, `BlocksSight`, `Mountable`) separate from `Kind`; see-through boundaries only between non-solid cells; openings only in movement-blocking boundaries; floors and mounts defined by flags; railing height from the grid; canonical cells; finish 0 on a visible surface = theme default.
- 2026-11-30: Graph edge properties: `Secret` on passages and openings (own copy, like locks), chokepoint and one-way orientation rules for UNDERTAKING_03.
- 2026-11-30: Passage direction per kind (table), one-way openings (`PassableFrom`), realization per kind, portals agree with their passage's direction; all structural checks in 01.
- 2026-11-30: Portals and the grid: acts only from its side, faces open or exactly one opening (which carries locks, secrecy, direction), cells on its side non-solid and owned, no shared face sides, translation centre to centre, portal index in the editor and `GetPortalIndex`.
- 2026-11-30: Faces inside a feature box are always empty; openings and railings only on its boundary faces (ladder hatch on the column's top face); `AddFeature` requires empty cells, clears inner faces, never cuts an opening.
- 2026-11-30: Opening kinds: fixed movement/sight behaviour and allowed faces per kind (windows pass sight, not movement); movement/sight rule counts only openings that pass; one boundary type per opening; `AddOpening` and validation check both.
- 2026-11-30: Entities: `AreaId` dropped (area = anchor cell's owner), anchor not solid, `Key` set, POI link (`Kind == Poi` ⇔ `PoiId`, unique), mounted `Position` on the face plane; `RemoveArea` checks anchors.
- 2026-11-30: Pieces: source shape follows `Kind`, field rules (`AssetKey`, `Variant`, `Scale`), removal deletes pieces sourced from the object, staleness after geometry edits left to UNDERTAKING_06.
- 2026-11-30: Tables: keys unique and non-zero (entry 0 excepted), deduplicating `AddBoundaryType`/`AddFinish` with conflict check, `TryGet*` by key, at most 65 536 entries.
- 2026-11-30: Loading untrusted data: reader bounds allocations by bytes present, checks string lengths, assigns ids (not stored), requires canonical chunks; editor construction checks index references (`ArgumentException`); hardening tests in phase 5.
- 2026-11-30: Issue reporting: `LilIssueSubject` addresses map objects, table entries, cells and faces; one `EnIssueCode` per check (200 range); `MaxIssuesPerCode` cap with summary issue and deterministic scan order.
- 2026-11-30: Public `LevelMapValidation.Validate(world, opts, cancellationToken)` mirroring the graph API; gated stages with the reference stage shared by editor construction; `Enabled` moves out of the validators into the generator (phase 6).
- 2026-11-30: `Enabled` moved out of `GraphValidator`/`MapValidator` into `GraphGenerator`/`LevelGenerator` (code change done now, with tests); public validation always validates.
- 2026-11-30: Cancellation: editor calls atomic, map steps plan then write (no reset needed), validation checks per stage, check and chunk, serialization and copy not cancellable for now.
- 2026-11-30: Consistency pass: entity positions on the grid plane (realization adds half the boundary thickness); a portal end's opening may border a solid; a portal's opening must pass movement; passage openings across portals in validation; "type only" redefined (editor methods and validation exist, no builder); status, goals, phase 1 and phase 4 list updated; small wording fixes.
- 2026-11-30: Doors and windows to nowhere (degeneration) modelled as a shallow niche: opening between two non-solid cells, solid surface or wall 1 m behind.
- 2026-11-30: Review fixes: `: byte` only for enums in map data (`EnIssueCode` becomes `ushort` for the 200/300 ranges); validator stage 1 allows all-default chunks; editor API limited to what generation needs (state transitions, passage links at creation; editing existing objects deferred to `MAP-NOTES.md` § Undecided); editor guarantees reference integrity and its `Add*` rules, everything else is the validator's (`RemoveArea` no longer checks anchors); `Door` realized by doorways, arches or holes in walls, not hatches; `AddOpening` (stamps its faces), `AddPortal` and `AddPassage` rules; `ResolveTheme(map, areaId)`; editor construction runs validator stages 1 and 2 with the full reference list; tighter coordinate limits (cells [−8192, 8191], face planes and positions [−8192, 8192], chunk key ranges); ordering checks for `Tags`, `ChildIds` and passage element lists.
- 2026-11-30: Review nits: Scope and non-goal wording; -ize spelling (realize, realization) throughout; `RotationEpsilon` named; table ids `Count`, object ids `Count + 1`; passage `Region` in `AreaA`'s space and checked against openings; `Planned` passages may list elements (kind table only once `Realized`); `LilPortal.Direction` (`EnPassageDirection`) replaces `Bidirectional`; duplicate portal-end check merged; entity asset pivots at the attachment point; 16³ roof figure corrected (~34 MB); read-only helpers in `LevelMapQueries` (with `OpeningPasses`, `BlocksMovement`, `BlocksSight`); seeds not validated.
- 2026-11-30: Done ahead of phase 2: `EnIssueCode : ushort` (enum guard test lists wider enums explicitly); `EnDir` compass docs; reader hardening of the graph section (bounded strings, count and section-length checks); test helper `DeepAssert` (`Equal`, `NoSharedReferences`) replacing `AssertSameWorld`; public `LevelMapValidation` entry point; `MaxIssuesPerCode` cap in `IssueCollector`.
- 2026-11-30: Phases split from 7 to 13: layer counts on their own, map data model without the editor, serialization moved up, validation stages 1–2 before the editor (its construction reuses them), editor split into core, rules and removal, structural checks split into geometry and object checks.
- 2026-11-30: Phase 2 done: primitives in `Data/Utils/Geometry` as plain data with check methods (`IsValid`, `IsWithinLimits`; not throwing constructors), `LilFaceRect` fields named (`MinU`, `MinV`, `SizeU`, `SizeV`), `CoordinateLimits`, `FaceAddressing`, `LilPoint.Get`, `LilInset.IsValidFor`.
- 2026-11-30: `Lil` prefix kept for data structures only: helpers renamed `CoordinateLimits`, `FaceAddressing`, `WorldCopy` (was `LilWorldCopy`).
- 2026-11-30: Phase 3 done: `LayerCounts` in `Internal/Generator/Map/Editor/` (per-axis growable count arrays, multiset semantics, `Remove` of an uncounted cell throws `InvalidOperationException` and changes nothing; no bulk box add until the editor needs one).
- 2026-11-30: Phase 4 done: grid types in `Data/Result/Map`; chunk grid, chunks and `LilSpace.Geometry`/`Owners` internal (public surface: `LilSpace` reads, `ForEachCell`/`ForEachOwner`, `SpaceAccessor`); `ChunkAddressing`; raw writes `Write*`/`Fill*` check limits, never allocate for defaults; reads outside the limits return defaults; face index `cellIndex * 3 + axis`; `LilCell.IsCanonical`.
- 2026-11-30: Phase 5 split into 5a–5d and done: map records as mutable `sealed record`s (`IMapObject`, `MapObjects.Live`, entry 0 of each table in a new map); enums without a "nothing" member start at their first member; `LilIssueSubject` with `SpaceId`/`Box`/`Rect` and shape check; `LevelMapQueries` with `LilFaceSideRef`, `LilPortalEndRef`, `LilThemePath`, `LilOpeningPasses`; `WorldCopy` deep-copies the map (`LilSpace.DeepCopy`); `DeepAssert` grid special case; `MapFixture` with its guard test.
- 2026-11-30: `LevelMapQueries.OpeningPasses(kind)` moved to the extension method `EnOpeningKind.GetPasses()` (class `OpeningKinds`): C# enums cannot carry fields, and an extension reads like one while the enum stays a byte.
- 2026-11-30: Per-kind rules as extension methods beside their enums: `OpeningKinds.FitsAxis`, `BoundaryKinds.FitsAxis`, `FeatureKinds.NeedsDirection`/`AllowsMount`, `PassageKinds.AllowsDirection`, `Directions.IsCardinal`/`GetOffset`, `Mounts.IsWall`; `FaceAddressing.GetU`/`GetV`/`Opposite` callable as extensions. The realization table stays in the validator.
- 2026-12-01: `EnDir` stays planar (no Up/Down): vertical directions use `EnDimension`, `EnMount` or `EnFaceSide`.
- 2026-12-01: Glossary added (grid and geometry, map objects, area tree); carve (cells, solid to air) vs cut (openings into faces) defined.
- 2026-12-01: Openings have no minimum size per kind (a 1×1 doorway is valid, e.g. as degeneration).
- 2026-12-01: Phase 6 done: Map section (strings, tables, space headers, objects, then grids last; faces 10 bytes on disk), writer rejects non-dense ids, flag bits and oversized tables; reader hardening tests (truncation strided inside chunk bodies); the editor fuzz test moved to phase 8; read/write primitives shared in `BinaryReadPrimitives`/`BinaryWritePrimitives`.
- 2026-12-01: Phase 7 done: map validator stages 1 (fundamentals) and 2 (references) in the shared `MapIntegrity` helper, codes 200–239, `ThrowIfBroken` ready for editor construction; in-memory chunk key order needs no check.
- 2026-12-01: Phase 8 split into 8a–8d; 8a done: `LevelMapEditor` construction (integrity check, interner, table key dictionaries, portal index), `Intern`/`TryGetStringId`, `AddBoundaryType` (spec record)/`AddFinish` with deduplication and the 65 536 cap, `TryGetBoundaryType`/`TryGetFinish`, `AddSpace`; the byte-flip test now also builds an editor on every map that loads. Strings in the editor API are plain strings; object creation takes spec records; the other `Add*` move to phase 9.
- 2026-12-01: 8b done: `AddArea(LilAreaSpec)` (ids, `ChildIds`, `Depth`, position-derived seeds, interned strings, sorted tags and node ids, `Planned` parent → `Expanded`, `Finalized` parent rejected), `FinalizeArea`, `ResetArea`; empty tags and empty or repeated graph node ids are rejected.
- 2026-12-01: 8c done: `SetCell`/`FillCells` (canonical, never a feature cell, never over one), `SetFace`/`FillFaces` (table indices in range, the face's opening kept: openings are stamped and cleared only by opening methods), `SetOwner`/`FillOwners` (0 or a live leaf of that space); internal `BoundsTracker` keeps area and space bounds tight. Construction rebuilds the counts from the grids, rewrites every stored `Bounds` (repairing stale ones) and rejects parent cycles with `ArgumentException`.
- 2026-12-01: 8d done, so phase 8 is done: `FillChildren(parentId, claims)` with `LilOwnerClaim` (child over parent, higher priority, then lower id; free void taken, strangers untouched, unclaimed parent cells freed); "Writing a map" gained an "As implemented (phase 8)" list.
- 2026-12-01: `FillChildren` claims take any cell, also one owned by an area outside the family; managing that (e.g. making it less likely) is up to builders and morphers.
- 2026-12-01: 9a done: `AddPassage` (`LilPassageSpec`) and `AddEntity` (`LilEntitySpec`); `LevelMapEditor` split into partial files (`LevelMapEditor.Objects.cs` holds the object `Add*`). `AddEntity` also requires the anchor cell owned and the mount supported (`Floor`: movement-blocking boundary type or solid below; walls and `Ceiling`: mountable boundary type or solid behind; openings not considered), and keeps a POI index rebuilt on construction. New public `MapTolerances` (`RotationEpsilon`, `PositionEpsilon`).
- 2026-12-01: 9b done: `AddOpening` (`LilOpeningSpec`; locks stored as a sorted copy; a space without bounds takes no opening; on a one-way `Door`/`Vent` passage `PassableFrom` names a side whose cells are all under `AreaA`) and `AddFeature` (`LilFeatureSpec`), in `LevelMapEditor.OpeningsFeatures.cs`; internal `AreaTree.IsUnder`. Decided 2026-12-01: `AddFeature` also checks the support of mounted ladders and ropes (wall/`Ceiling` rule, as for entities), not only the validator.
- 2026-12-01: 9c done, so phase 9 is done: `AddPortal` (`LilPortalSpec`, in `LevelMapEditor.Portals.cs`; updates the editor's portal index), public `LevelMapQueries.GetPortalTransform(portal)` returning `LilPortalTransform(Rotation, Translation)` with `TransformPoint`/`TransformDirection`, and `MarkPassageRealized` backed by internal `PassageRealization.FindProblem` (for the phase 12 validator too). Realization is strict (decided 2026-12-01): at least one required element, and every linked element of the type the table names fits the kind: `Door` openings all `Doorway`/`Arch`/`Hole` on X/Y faces; `Vent` openings all `Vent`; `Open` no openings and an unblocked face between cells under `AreaA` and `AreaB` (in `Region`, or else around the cells in `AreaA`'s bounds); `Stairs` features all `Stairs`/`Ramp`; `Climb` features all `Ladder`/`Rope` and openings all `Hatch`/`Hole`; `Drop` openings all `Hole`/`Hatch` on Z faces with `AreaA` above and `AreaB` below, and no `Ladder`/`Rope` feature; `Portal` at least one portal (openings allowed).
- 2026-12-01: 10a done: `RemoveOpening`, `RemoveFeature`, `RemovePortal`, `RemovePassage`, `RemoveEntity` in `LevelMapEditor.Removal.cs`. Decided 2026-12-01: `RemoveOpening` refuses while a portal lies in the opening; a passage losing an element goes back to `Planned`; `RemoveArea` (10b) will leave the parent's state alone. `RemoveEntity` frees its POI in the editor's POI index; `RemovePortal` drops its ends from the portal index.
- 2026-12-01: 10b done, so phase 10 is done: `RemoveArea` (live subtree; refused while a live passage refers to it; frees owned cells in every space through the bounds bookkeeping; flags deepest first; parent state untouched) and `RemoveSpace` (refused while a chunk of either grid holds non-default data or a live area, opening, feature, portal end or entity lies in it; deletes its pieces).
- 2026-12-01: 11a done: stage 3 starts with internal `MapGeometryChecks` (strings, table keys, boundary type kind/flags/thickness, finite floats, unit rotations, positions and shapes within the limits, canonical cells; a `Feature` cell with feature 0 counts as non-canonical). Codes `MapStringZeroNotEmpty` = 240 … `MapCellNotCanonical`. Stage 1–2 tests now assert no code below 240 instead of `Success`, since their minimal map is not structurally sound.
- 2026-12-01: 11b done, so phase 11 is done: feature cells in their box and boxes filled, empty faces inside a feature, boundary kind vs axis, faces between solids, faces against a solid (no finish on the solid side, no opening unless a live portal end lies on the face, boundary blocks sight), no finishes on open faces, tight space bounds (internal `TightBounds`, for phase 12's area bounds too), no opening/feature/entity in a space without cells in use, removed spaces hold only default chunks and no bounds. A cell beyond the coordinate limits (behind a face on plane `MaxCoordinate`) counts as empty. Codes up to `MapRemovedSpaceNotEmpty` = 263.
- 2026-12-01: 12a done: internal `MapObjectChecks` (stage 3 after `MapGeometryChecks`) checks openings (rect faces reference the opening, block movement and share one boundary type; no face outside the rect or in another space references it; kind vs axis; rect within space bounds; locks strictly ascending; inset) and features (direction, mount allowed, mount support). New `MapEnumUndefined` (270) for undefined enum values of objects (opening kind, `PassableFrom`, lock type, feature kind/mount/direction), which skip the rules that depend on them. Shared editor/validator rules moved to internal `MapRules` (rect in bounds, mount support, mounted layer, lock order, anchor box); `MapGeometryChecks` uses `BoundaryKinds.FitsAxis`. Decided 2026-12-01: structural codes use 200–399, map ↔ graph codes (UNDERTAKING_03) 400–499.
- 2026-12-01: 12b done: `MapObjectChecks` checks passages (enums; direction allowed for the kind; openings of secret passages secret; opening `PassableFrom` by the editor's rule: one-way doors and vents from the AreaA side only, one-way portal passages judged by the portal, all others `Both` (later the same day: one-way drops follow the door/vent rule); `Realized` passages through `PassageRealization.FindProblem`; opening ↔ passage links both ways and no element listed by two passages; every opening between cells under `AreaA` and `AreaB`, across the portal for an opening at a portal end; openings in `AreaA`'s space within `Region`) and portals (enums; sizes under `Turn`; passable ends; non-solid owned cells on each end's side; no face side shared by two ends; direction equal to the passage's, `From` under `AreaA` and `To` under `AreaB` for one-way passages). Codes `MapPassageDirectionInvalid` = 281 … `MapPortalEndFaceShared` = 292. The portal-end, opening-side and area rules moved into `MapRules`, shared with the editor. `AreaTree.IsUnder` now stops after as many steps as there are areas, so a cyclic tree (reported in 12c) can't hang the validator.
- 2026-12-01: Decided: openings of a one-way `Drop` passage follow the one-way door/vent rule (passable only from the `AreaA` side; previously `Both` only). Changed in the shared rule (`MapRules.FindOpeningSideProblem`), so `AddOpening` and the validator agree.
- 2026-12-01: 12c done, so phase 12 is done: `MapObjectChecks` (second file `MapObjectChecks.Areas.cs`) checks the area tree (state and role enums; parent ↔ child links; parent cycles, reported for every area on the cycle; `Depth`; `Reserved`, `Planned` and `Finalized` areas without live children, `Expanded` ones with; `GraphNodeIds` strictly ascending and non-empty, at most one when `Finalized`, none when `Reserved`, the children's union when `Expanded`; theme path through `ResolveTheme`, skipped for areas on or under a cycle; tight bounds through `TightBounds.OfAreas`; removed areas list no live child and have no bounds; a live leaf without cells is the warning `MapLeafWithoutCells`), ownership (owners are live leaves of the cell's space, one issue per space and owner; every face with a boundary has an owned cell beside it), entities (enums; key; POI link with a non-empty id; unique POIs; position in the anchor box; anchor inside the space bounds, owned and not solid; mount plane and support), pieces (source shape per kind; source object in the piece's space; asset key, variant, scale) and strictly ascending id lists. Codes `MapAreaTreeInvalid` = 293 … `MapIdListNotAscending` = 312. The mount-plane rule moved into `MapRules` (shared with `AddEntity`).
- 2026-12-01: phase 13 done, so UNDERTAKING_01 is done: the Map section of `GENERATOR.md` describes the real data model, the editor, queries, validation and saving (the old Area/Room/Cell model and the nonexistent builder classes are gone); `MAP.md` gives the overview (goal, approach, layers, data tour, working with a map, undertakings); the scratchpad points to it. A hand-made room test (`MapSerializationTests`) builds a map through the editor, validates it and round-trips it identically.
- 2026-12-01: every hand-made map the tests start from moved into `TestMaps` (test project, `Helpers/`): the validator base maps, the editor test setups (the two hall/garden/cellar/annex setups merged into `TwoSpaceHouse`) and the fully populated map, now built through the editor and valid. `TestMapsTests` requires every map to validate with exactly its listed warnings; when new validation rejects one, the map is fixed, never the check. `MapValidatorTests` start from the fully populated map instead of the raw `SoundMap`.
- 2026-12-01: the `LevelMapEditor` partial files moved to `Api/Editor/` (namespace `LostInLimbo.LevelGen.Api.Editor`); their tests moved to `Tests/Api/Editor/` to match.
