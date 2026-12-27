# UNDERTAKING_02: Placeholder builder and first realization

One hardcoded room hovering in void, generated through the real map pipeline and realized into `debug.*` pieces. This is the library half of the first end-to-end path from config to 3D; the editor app that spawns the room in Stride is `UNDERTAKING_03.md`.

Design background and decisions: `MAP-NOTES.md` (D1..D10). Entity collision is D10.

## Status

- Designed 2026-12-02. Done 2026-12-03: Part A (C1–C5) and the library phases P0–P9.
- The editor app, designed here as Part D, moved to `UNDERTAKING_03.md` on 2026-12-04.

## Goals

- **Entity types and collision (D10).** Entities get a box and slots; overlapping entities are refused.
- **A minimal builder framework.** Map steps expand one area at a time, deterministically.
- **`MapBuilderPlaceholder`.** One room with a door, windows, a light and a few props, built through `LevelMapEditor`, with D10 keeping props apart.
- **A very simple realization.** Pieces with `debug.*` keys.
- **Map validation passes** on the result.

## Non-goals

`MapBuilderPlaceholder` never supports:

- **The graph.** It ignores it completely. A simple builder has to be made and tested before builders that care about the graph. Map-vs-graph validation doesn't exist yet (04); once it does, a config that forces this builder must turn it off (see Config).
- **Theming.** Areas set no theme; a separate, more advanced test builder will do that later.
- **Degeneration.**

Also out of scope:

- the full builder framework (planned passages, builder selection per area beyond a name lookup), which is 05;
- the theme catalog and real realization, which is 04;
- the editor app, which is `UNDERTAKING_03.md`.

## Decisions

- **Realization is included, kept very simple** (Part C). The editor app (`UNDERTAKING_03.md`) spawns pieces by key, which tests the real data path early.
- **`outside` keeps its volume.** Expanding an area returns the parent's unclaimed cells to free void, so `outside` is expanded into `inside` plus a second leaf `outside.rest` that claims the whole outside box at a lower priority. The default fill gives the room its cells and the rest to `outside.rest`. `outside` keeps its 10×10×6 bounds, and the door leads into owned space.
- **The start marker is a Spawn entity** (`debug.ent.spawn.start`, no `PoiId`). A POI entity must name a real graph POI, and this builder ignores the graph.
- **`debug.geo.window` and `debug.geo.door` are piece keys for openings, not boundary types.** Openings have no key (only `Kind`) and are cut into faces of one boundary type: here `debug.geo.wall`. Slabs need their own type, `debug.geo.slab`.
- **`debug.fin.facade` is added** for the outside of walls and the underside of the floor, both visible from the void.
- **No door leaf.** The door is a static mesh (a frame) that does nothing: it doesn't open or close and has no state. Door leaves stay undecided (UNDERTAKING_01).

## Part A: entity types and collision (D10)

Phases, stop after each:

- **C1. Data (done 2026-12-03):**
  - `LilEntityType`, `EnOccupancy`, `LilMap.EntityTypes`;
  - `LilEntity.Type` (replaces `Key`);
  - `LilEntityTypeSpec`, `LevelMapEditor.AddEntityType`, `TryGetEntityType`; `LilEntitySpec` takes the type;
  - serializer section, `WorldCopy`;
  - validator: the usual table checks (`MapEntryNull`, `MapIdNotDense`, `MapTableTooLarge`, `MapTableKeyInvalid`, `MapTableKeyDuplicate`, `MapStringIdOutOfRange`; `MapTableIndexOutOfRange` for an entity type past the table), plus `MapEntityTypeBoxInvalid` and `MapEntityTypeOccupancyInvalid`; `MapEntityKeyMissing` renamed `MapEntityTypeMissing` (type 0).
- **C2. Footprint (done 2026-12-03):** `EntityFootprint.WorldBox`, `Cells` (a `LilBox`) and `Slots` (the claimed slot set as `LilSlotRef`), `MapTolerances.WallContactDistance`.
- **C3. Editor (done 2026-12-03):**
  - occupancy index (slot → entity id; since 2026-12-06 any number of reservations per slot), conflict checks in `AddEntity`;
  - `FindEntityConflicts`;
  - `RemoveEntity` frees slots;
  - the index is rebuilt when an editor is built on a loaded map.
- **C4. Validator (done 2026-12-03):** wire `MapEntityFootprintInvalid`, `MapEntityCrossesBoundary`, `MapEntityBlocksOpening` (shared `EntityPlacementRules`) and `MapEntityOverlap` (local slot map) into the objects stage. The codes and the placement rules came in C3, the type table checks in C1.
- **C5. Docs (done 2026-12-03):** Map section of `GENERATOR.md`, `MAP.md`.

Required tests (hand-made maps):

- carpet + lamp in one cell is allowed;
- refused: carpet + carpet, lamp + chair, wardrobe + painting behind it, bed across a wall, lamp through a slab, wardrobe in front of a window, painting over a door;
- paintings on opposite walls of a 1 m corridor are allowed;
- slots follow the mount (furniture on walls and ceilings):
  - a carpet on the ceiling claims ceiling surfaces, not floor ones; a carpet on the floor and a stain on the ceiling of the cell below don't conflict;
  - a wardrobe hung on the ceiling over a ceiling stain is allowed; one that reaches the floor refuses a carpet under it;
  - a wardrobe hung on the ceiling against a wall refuses a painting behind it;
  - free-floating furniture claims every face it touches;
  - a wardrobe hung on the ceiling and a ceiling lamp in the same cell conflict;
  - a carpet over a hatch is refused; `Surface` without a mount is refused;
- a rotated wall item whose box leaves its anchor cell is refused;
- a `Surface` + `Body` item claims both kinds of slot: a ceiling lamp mounted on the floor (surreal) refuses both a carpet in its cell (floor surface) and a chair (volume);
- the slot set doesn't depend on map contents: removing the wall behind a wardrobe changes nothing it claims, and removing the wardrobe afterwards frees exactly its slots;
- removing an entity frees its slots; the index is rebuilt after load;
- `FindEntityConflicts` agrees with `AddEntity`, in a deterministic order.

## Part B: placeholder builder (library)

### Builder framework (minimal; 05 extends it)

- **`AMapBuilder`** (`Internal/Generator/Map/Builders/`), an internal abstract class:
  - `Name`: string, stored in `LilMapArea.Builder`;
  - `BuildRoot(MapBuildContext)`: creates the space and root area of an empty map;
  - `ExpandArea(MapBuildContext, LilMapArea)`: works on one pending area: expands it, finalizes it, or finishes one stage of it (see multi-step areas below);
  - virtual `IsComplete` and `EstimateProgress`, asked only of the root builder; the defaults are the area rules below;
  - virtual `AreaSteps(MapBuildContext, LilMapArea)`: how many steps the builder expects an area to take (default 1); only for progress, never enforced.
- **`MapBuilderRegistry`:** name → builder. Holds the placeholder (the default root builder) and the test builder (only when forced), and picks the root builder.
- **`MapBuildContext`:** the map, the config, the world's stats, a `LevelMapEditor` created on first use, and a `SeededRandom` from the area's step seed (the root step and realization use the world seed). Never an unseeded `Random`.
- **Multi-step areas.** Builders stay stateless; an area worked on over several steps keeps its progress in the map, so pause, resume, world copies and saved worlds continue where it left off:
  - `EnAreaState.Building`: a leaf its builder has started but not finished; no live children; its graph node list is still the contract;
  - `LilMapArea.Stage` (serialized): progress of a `Building` area, counted from 1, defined by each builder; 0 in every other state;
  - `LevelMapEditor.AdvanceArea(id)`: `Planned` → `Building` at stage 1, or stage + 1; returns the new stage. `FinalizeArea` also accepts `Building`; `FinalizeArea` and `ResetArea` set the stage to 0; `AddArea` refuses a `Building` parent;
  - step seed: the area's `Seed` at stage 0, otherwise derived from it and the stage (`SeedChannels.AreaStage`), so every stage has its own random sequence;
  - after `ExpandArea` the area must be `Expanded`, `Finalized`, or `Building` at a higher stage; otherwise the step fails with `BuildFailed`;
  - one area may take at most `AMapBuilder.MaxAreaSteps` = 1000 steps: a step that leaves it `Building` at that stage fails with `BuildFailed`, so a builder that keeps advancing an area can't run forever;
  - the validator checks that `Building` areas have no live children and that the stage is ≥ 1 exactly when `Building`; partially built areas are otherwise valid.
- **`MapBuilderTest`** (name `test`): only steps and sleeps, writes nothing; complete after `CnfDebug.TestBuilderSteps` steps. Keeps the timing tests (pause, cancel, status) working; `TestConfigs.WithDebug` forces it.
- **One map step** (`MapGenerator.ExecuteStep`), in this order:
  1. If the map has no space, the root builder (forced or default) builds the root.
  2. Otherwise, hand the first live pending area (`Planned` or `Building`), ordered by `Depth`, then `Id`, to the builder named in its `Builder` field. A `Building` area keeps its turn until it is finished.
  3. Otherwise, the step does nothing (the map is complete).

  Realization is not a step (from P8): the generator realizes whenever it stops (Part C).

  A step plans first and writes afterwards, so cancellation is checked only at step boundaries (as today).
- **Completion (default):** a live space and a root area exist and no live area is pending (`Planned` or `Building`). The root builder decides it.
- **Progress (default):** the mean over live areas of: 1 for expanded or finalized, 0 for planned, `Stage / steps` for building, where `steps` is the `AreaSteps` of the area's builder (1 when unknown), raised to `Stage + 1` so a building area never counts as done; 0 with no live area. The generator never publishes a value lower than its last one.
- **Placeholder settings renamed:**
  - `CnfDebug.PlaceholderSteps` and `PlaceholderSleep` became `TestBuilderSteps` and `TestBuilderSleep`, used only by `MapBuilderTest`; the sleep moved into that builder;
  - `EnRunKind.Area` still behaves like `Step` (a step expands one area), and its doc comment is updated.

### Config

New `CnfMapDebug` as `CnfMap.DebugOpts`, with `ForcedBuilder: string?`:

- `null` lets the generator choose;
- otherwise it must be a registered builder name, and `Validate` throws for an unknown name.

Note for 04: the map-vs-graph check switch goes into this record, and forcing `placeholder` will require it off.

### Steps of `MapBuilderPlaceholder`

Namespace `LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder`. It is standalone: it never calls another builder, and real builders never call it. All names are hardcoded with the `debug.` prefix; all numbers are named constants.

1. **Root (empty map):**
   - `AddSpace`;
   - area `outside`: tag `outside`, builder `placeholder`, `Planned`;
   - `FillOwners` of the box at origin `(-4, -6, -1)`, size 10×10×6.

   The box crosses the chunk planes x = 0, y = 0, z = 0 and z = 4 (chunks are 16×16×4), so it is deliberately not aligned with chunk borders on any axis, and the editor's chunked drawing gets exercised. The origin is chosen so the centred room of every size (step 2) also crosses x = 0, y = 0 and z = 0.
2. **Expand `outside`:**
   - child `inside`: tag `inside`, priority 1. Size X, Y ∈ [4, 8] (random, inclusive), Z = 3; centred in X/Y (rounded down), on the bottom layer of `outside`;
   - child `outside.rest`: tag `outside.rest`, priority 0, claims the whole outside box and is finalized at once (it stays empty);
   - one `FillChildren` call; `outside` becomes `Expanded`.

   The margin is at least 1 cell on every side.
3. **Expand `inside`**, in two steps:
   - **step A (geometry and reservations):** tables, shell, door and windows, then the door clearance reservation while the door is still known (`PlaceholderFurnishing.Reserve`), then `AdvanceArea` (stage `GeometryBuiltStage` = 1);
   - **step B (entities):** the other entities below (`PlaceholderFurnishing.Furnish`), which need only the room box (the area's bounds), then `FinalizeArea`. Nothing is read back from the map. Step B is seeded with the stage seed, so it doesn't replay step A's random sequence.

   Contents:
   - **Tables:**

     | Boundary type | Kind | Flags | Thickness |
     |---|---|---|---|
     | `debug.geo.wall` | Wall | BlocksMovement, BlocksSight, Mountable | 0.15 m |
     | `debug.geo.slab` | Slab | BlocksMovement, BlocksSight, Mountable | 0.2 m |

     Finishes: `debug.fin.wallpaper`, `debug.fin.ceiling`, `debug.fin.floor.wood`, `debug.fin.roof`, `debug.fin.facade`.
   - **Shell:**
     - floor slab on the room's bottom plane: side A (below) `facade`, side B `floor.wood`;
     - ceiling slab on the top plane: side A `ceiling`, side B (above) `roof`;
     - four walls, 3 faces high: `wallpaper` inside, `facade` outside. Side A faces minus, so on the minus-plane walls the inside finish is side B, and on the plus-plane walls it is side A.
   - **Door:** one `Doorway` 1×2 on a random wall column, bottom two rows, inset 0.1 m at the sides and top.
   - **Windows:**
     - `Window` 1×1 on the middle row (1 m sill), inset 0.2 m;
     - every wall column except the door's gets one with probability `WindowChance` = 0.35;
     - at least one window: if none rolled, one goes on a random free column;
     - windows in neighbouring columns of one wall are joined into one wide window (Joined object link, MAP-NOTES D12) with JoinChance = 0.5 per pair; a run of three or more rolls per pair. The join rolls come after the fallback window.

     Openings never overlap: the door uses rows 0–1, windows row 1, and windows skip the door's column.
   - **Entities.** All types are added with `AddEntityType`; keys below drop the `debug.ent.` prefix. Boxes are local, in metres, pivot at the attachment point (D10).

     | Key | Kind | Mount | Box | Occupancy | Light |
     |---|---|---|---|---|---|
     | `spawn.start` | Spawn | Floor | 0.6×0.6×1.8 | Body | – |
     | `lamp.standing` | Prop | Floor | 0.4×0.4×1.7 | Body | yes |
     | `lamp.ceiling` | Prop | Ceiling | 0.5×0.5×0.4 | Surface, Body | yes |
     | `lamp.wall` | Prop | wall, row 1 | 0.3×0.2×0.3 | Surface, Body | yes |
     | `chair` | Prop | Floor | 0.5×0.5×0.9 | Body | – |
     | `table` | Prop | Floor | 1.6×0.8×0.75 | Body | – |
     | `wardrobe` | Prop | Floor, back to a wall | 1.0×0.6×2.0 | Body | – |
     | `reserve.clearance.wardrobe` | Reserve | none | the column in front of a wardrobe, rows 0–1, inset 0.15 | Body | – |
     | `carpet` | Prop | Floor | 2.0×2.0×0.01 | Surface | – |
     | `wallclock` | Prop | wall, row 1 | 0.3×0.05×0.3 | Surface | – |
     | `painting` | Prop | wall, row 1 | 0.8×0.05×0.6 | Surface | – |
     | `reserve.clearance.door` | Reserve | none | the door's column, rows 0–1, inset 0.15 | Body | – |

     Placement order:
     1. **Door clearance** (step A): a `Reserve` entity (MAP-NOTES D11) of type `debug.ent.reserve.clearance.door` keeps the two room cells in front of the door (rows 0 and 1) clear; collision then keeps every `Body` out.
     2. **Spawn** (step B, first) at the room's centre cell (ties: lower X, then lower Y), so it sits exactly in the middle in free space and props avoid it. It faces one of 8 compass directions (45° steps about Z) at random; its 0.6 m box turned 45° still fits its cell. A room is at least 4 cells wide, so the centre cell never touches a wall and never meets the clearance. Since 03a (W1) a walking path may cross the centre cell, so the spawn takes the free floor cell nearest the centre (fewest cells along X plus Y, then (Y, X)). Beside a wall, turned 45° it claims the wall's face (refused under a window), so a cell that refuses the drawn facing is tried facing north; unturned, it fits any cell no reservation covers, and the reservations leave at least half the floor free, so the spawn is always placed.
     3. **Guaranteed floor furniture,** placed before anything else crowds the floor: a key picked from the floor furniture of `PropWeights` (chair 3, table 2, wardrobe 1; `FloorFurnitureWeights`), then the other two keys in that order, each with `PlacementTries` tries (a wardrobe only with its front clearance, see below); if all fail, a chair at rotation 0 on the first free floor cell in (Y, X) order. Its floor area counts towards the prop budget.
     - **Wardrobe clearance** (with every wardrobe, guaranteed or prop): a `Reserve` entity of type `debug.ent.reserve.clearance.wardrobe` keeps the cell column in front of the wardrobe (rows 0 and 1) clear, so it can be opened. Per try the clearance is checked first, then the wardrobe; both are added only when both fit, then bound with a `Bound` entity link (wardrobe first; MAP-NOTES D12), so removing either removes both. Reservations never conflict with each other (MAP-NOTES D10), so it may overlap the door clearance or another wardrobe's clearance. It counts no floor area and uses no random draws.
     4. **Light:** one from the three lamp keys. With probability `SecondLightChance` = 0.15, a second light with a different key. The lamp keys are equally likely.
     5. **Props, budgeted by floor area** (cells a footprint covers: chair 1, wardrobe 1, table 2, carpet 4), so bigger props use more of the budget and the minimum grows with the room too. Target area random in [floor cells / `FloorCellsPerMinPropArea` (at least 1), floor cells / `FloorCellsPerMaxPropArea`]: 4×4 → 2–4, 8×8 → 8–16. Keys are picked by `PropWeights`; a floor prop that would exceed the maximum is skipped. Wall items (painting, wall clock) take no floor and are capped at wall columns / `WallColumnsPerWallItem`. The loop stops at the target or after `PicksPerAreaCell` × maximum area picks; each prop gets at most `PlacementTries` tries.

     Positions:
     - pivots: floor items (and the wardrobe) at the bottom centre, wall items at the back centre with depth towards +Y, the ceiling lamp at the top centre;
     - floor items: a random quarter turn, centred in the cells they cover (a table spans 2 cells);
     - wall items: on the wall plane, column centre, middle of row 1; local +Y into the room (−90° on −X, +90° on +X, 0° on −Y, 180° on +Y);
     - wardrobes: the same turn, back flush with the wall;
     - the ceiling lamp: centre of a top-layer cell.

     The light falls back through the other lamp keys when the picked one finds no spot (the ceiling lamp always fits).

     Constants (`WindowChance` and `JoinChance` in `PlaceholderRoom`, the rest in `PlaceholderFurnishing`):

     | Constant | Value | Meaning |
     |---|---|---|
     | `WindowChance` | 0.35 | chance of a window per wall column (except the door's) |
     | `SecondLightChance` | 0.15 | chance of a second light with a different key |
     | `FloorCellsPerMinPropArea` | 8 | floor cells per cell of minimum prop area |
     | `FloorCellsPerMaxPropArea` | 4 | floor cells per cell of maximum prop area |
     | `WallColumnsPerWallItem` | 4 | wall columns per allowed wall item |
     | `PicksPerAreaCell` | 4 | prop picks per cell of maximum area (ends the loop in a crowded room) |
     | `PlacementTries` | 20 | tries per entity before it is skipped |
     | `PropWeights` | chair 3, table 2, carpet 2, painting 2, wardrobe 1, wallclock 1 | relative odds of each prop key (lamps and spawn not included) |

     Every candidate is checked with `FindEntityConflicts`. D10 already refuses a wardrobe in front of a window and anything against the door face, so solid pieces never block windows or the door. A prop that finds no spot after `PlacementTries` tries is skipped (not an error).
4. **No pending areas remain;** the map is complete. The placeholder takes 4 map steps: root, `outside`, room geometry, room entities; every stop realizes.

Final effect: a single room hovering in void. The lamp lights whatever the windows don't.

## Part C: simple realization (library)

- **When:** at every stop of generation in the map phase (`LevelGenerator.RunMap`): finished, the `Step`/`Area` budget used up, a pause request, the debug `EndAtPhase` stop. Not on a failed step or a cancellation. Realization is not a map step and completion does not wait for it. A stepped run in the editor shows the room's geometry after its step, then the furniture after the next one.
- **`MapRealizerPlaceholder`** (`Internal/Generator/Map/Realizers/Placeholder/`), incremental:
  - dirty chunks: per live space, `ChunksChangedSince(LilMap.RealizedRevision)`; none means nothing to do (the revision is not raised either);
  - a source is redone when any of its chunks is dirty: a face, its chunk (cell on side B); an opening, every chunk of its faces; an entity, its footprint grown by one cell towards minus and two towards plus on each axis (the cells its offset reads and those owning the faces it reads, `DrawnFit.DependencyCells`);
  - its old pieces are deleted (`RemovePieces`, keeping the others in order), new ones appended in the full order restricted to dirty sources (faces of dirty chunks in key order, openings by id, entities by id), then `MarkRealized`;
  - the result is the same set of pieces as a full realization; stepped and full runs differ only in piece order, revisions and stamps. Nothing in generation reads piece order.
  - Its own keys (`debug.geo.door`, `debug.geo.window`, `debug.geo.window.left`, `.middle`, `.right`, `debug.geo.filler`, `debug.geo.filler3`) are interned at the root step, so the string table does not depend on where generation stops.
- **Editor API:** `LevelMapEditor.AddPiece(LilPieceSpec)` (validates as the validator's piece checks do), `RemovePieces(predicate)`, `ClearPieces()` and `MarkRealized()`.
- **Realized revision:** `LilMap.RealizedRevision` (serialized, −1 = never) replaces the `Realized` flag. `MarkRealized` sets it to the current revision and begins a new one, so the pieces it wrote are not stale and every later write is newer, even without `BeginRevision`.
- **Pieces** (variant 0; scale 1 unless stated):

  | Source | Pieces | Key | Notes |
  |---|---|---|---|
  | Face | one per non-empty face not cut by an opening | boundary type key (`debug.geo.wall`, `debug.geo.slab`) | source `Faces`, a 1×1 rect |
  | Notch filler | one per gap where panels meet at a grid edge or vertex (MAP-NOTES D7, `NotchFillers`); also over free wall tops and under free wall feet along missing blocks of a platform (`MissingBlocks`, added 2026-12-17), and at slab rims and wall ends along missing wall blocks (`MissingWallBlocks`, added 2026-12-17) | `debug.geo.filler` (all three finishes equal) or `debug.geo.filler3` (they differ) | unit box from its pivot (min corner), scale = box size, no rotation; `Finishes` per axis; source `Cells` (cells owning the faces it was computed from); an opening's strip fillers (below) use the same keys with source `Opening` |
  | Opening | one per opening | `debug.geo.door` (Doorway); a window: `debug.geo.window` alone, or as a part of a wide window (joined openings) `debug.geo.window.left` (joined at its max-U side only), `.middle` (both sides), `.right` (min-U side only) | the rect less the strips perpendicular boundaries cover (`OpeningTrims`, added 2026-12-16): pivot moved in by the min-U and min-V trims, scale (SizeU − U trims, 1, SizeV − V trims); a doorway's bottom is never trimmed; source `Opening`. Then its strip fillers (`OpeningFillers`, added 2026-12-17): filler pieces, source `Opening`, closing what a trim leaves open on a side no perpendicular panel covers |
  | Entity | one per entity except `Reserve` | its type key | source `Entity` |

- **Panel convention** for the debug face and opening assets:
  - local X = U, local Z = V, local Y = face normal;
  - thickness centred on Y = 0;
  - pivot at the rect's min corner (D8).

  Rotation per normal maps local X/Z onto the `FaceAddressing` U/V axes:

  | Face normal | Rotation |
  |---|---|
  | Y | identity |
  | X | +90° about Z |
  | Z | −90° about X |

- **Entity transform:** the entity's rotation; its position moved away from the boundary it is mounted on and, for a `Body` type, from every boundary its box touches (within the position epsilon), by half the thickest boundary on that side of its footprint. So a wardrobe flush with a wall does not sink into the wall panel.
- **Finishes:** pieces carry no finish. The editor reads each side's finish through the piece's source face.
- **Chunk revisions:** `LilMap.Revision` (serialized) is raised once at the start of every map step that does work (root, area step; not an idle step) and by `MarkRealized` after a realization. Every successful editor write stamps the chunks it changes with the current revision, per space:
  - cells and owners: the chunk of each changed cell;
  - faces: the chunk of the face's cell on side B (where the face belongs);
  - openings, features, portals (both ends): their faces and cells;
  - entities: their footprint cells (reservations included);
  - pieces: the cell holding their position.

  Area-only writes, table additions and passages stamp nothing. `LilSpace.ChunksChangedSince(r)` lists the chunks stamped after revision `r`; `LilSpace.ChunkKeyOf`/`ChunkBox` give the public chunk addressing; `LevelMapEditor.BeginRevision` starts a revision for hand edits. In the placeholder, the geometry step stamps every chunk of the room, the entity step only the chunks its entities sit in.

## Library phases

After C1–C5. Stop after each phase.

0. **P0. Config and framework, with a test builder (done 2026-12-03).**
   - Work:
     - `CnfMapDebug.ForcedBuilder`;
     - `AMapBuilder` (with virtual completion and progress), `MapBuilderRegistry`, `MapBuildContext`;
     - `MapGenerator` step loop; completion and progress from the root builder;
     - `MapBuilderTest` as the only (and default) builder; `PlaceholderSteps`/`PlaceholderSleep` renamed `TestBuilderSteps`/`TestBuilderSleep`;
     - `TestConfigs.WithDebug` forces the test builder.
   - Tests: forcing an unknown builder throws; registry lookups; test builder steps, completion and progress; expansion order and seeding, unknown builder and an area left planned fail the step; default completion and progress; existing tests pass with only the rename.
1. **P1. Placeholder root (done 2026-12-03).**
   - Work: the placeholder registered as the default root builder with only its root step (`ExpandArea` finalizes the area until P2).
   - Tests:
     - an empty map gets a root area;
     - Step runs advance one area each;
     - cancellation before a step leaves the map unchanged.
2. **P2. Areas (done 2026-12-03):** root step and `outside` expansion.
   - Tests:
     - the outside box crosses a chunk plane on each axis;
     - `inside` is centred, sized within range, on the bottom layer;
     - `outside.rest` owns the rest;
     - `outside` keeps its 10×10×6 bounds.
3. **P3. Room geometry (done 2026-12-03):** tables, shell, door, windows.
   - Tests:
     - every perimeter face has a boundary with the right finish on each side;
     - exactly one doorway and at least one window;
     - no openings overlap;
     - the map validator passes.
4. **P4a. Reservation entities (done 2026-12-03):** `EnEntityKind.Reserve` (MAP-NOTES D11), the warning `MapEntityReserveClaimsNothing`.
   - Tests: a reservation overlaps like any entity; a reservation claiming nothing warns; flat items beside an inset reservation are allowed; the kind round-trips.
4. **P4b. Entities (done 2026-12-03):** the type list and the placement order; the door clearance is a reservation.
   - Tests:
     - the spawn is at the centre cell;
     - at least one light, and a second light has a different key;
     - `FindEntityConflicts` finds no conflicts among the placed entities;
     - the door clearance is reserved and holds no other `Body`;
     - the prop area is within bounds for a 4×4 and an 8×8 room.
5. **P5. Realization (done 2026-12-03):** `AddPiece`, `ClearPieces`, `MarkRealized`, `LilMap.Realized`, `RealizerPlaceholder`; completion requires realization.
   - Tests:
     - piece count = visible faces − faces under openings + openings + entities (reservations excluded);
     - panel rotations map U/V correctly;
     - running it again gives identical pieces;
     - removing an entity drops its piece.
6. **P6. Multi-step areas (done 2026-12-03):** `EnAreaState.Building`, `LilMapArea.Stage`, `AdvanceArea`, stage seeds, the no-progress check; `inside` built in two steps (geometry and reservations, then the other entities).
   - Tests:
     - `AdvanceArea` transitions and refusals; `FinalizeArea`/`ResetArea` from `Building` reset the stage;
     - a building area keeps its turn until finished; later stages get their own seeds; a builder that makes no progress, or reaches `MaxAreaSteps` unfinished, fails the step (finishing on the last allowed step succeeds);
     - completion counts `Building` as pending; progress credits its stage (since 2026-12-06; before, it counted 0);
     - after step 3 `inside` is building with geometry and the door clearance as its only entity, and the map validates clean; after step 4 it is finalized with the other entities;
     - a world paused after step 3, copied or saved and loaded, continues to the same map as an uninterrupted run;
7. **P7. Chunk revisions (done 2026-12-03):** `LilMap.Revision`, per-space chunk stamps (`ChunksChangedSince`, `TryGetChunkRevision`, `ChunkKeyOf`, `ChunkBox`), `BeginRevision`, editor writes stamping chunks, one revision per working map step, serialized.
   - Tests:
     - stamps across chunk planes with negative coordinates; `ChunksChangedSince` filters and orders;
     - each editor write stamps exactly its chunks (a face on a chunk plane stamps the chunk of side B, an entity across two chunks both, a piece the chunk of its position); area-only writes, tables and refused writes stamp nothing; a later write overwrites a stamp;
     - a working step raises the revision by 1, an idle step doesn't;
     - placeholder: step 3 stamps every chunk of the room; step 4 stamps exactly the chunks of its entities; realization stamps the chunks of all pieces;
     - stamps round-trip and copy without sharing; the reader refuses unsorted, out-of-limit and out-of-range stamps.
8. **P8. Realization at every stop (done 2026-12-03):** no realization step; `LevelGenerator.RunMap` realizes at every stop; incremental `RealizerPlaceholder` over dirty chunks; `LilMap.RealizedRevision` replaces `Realized`; `RemovePieces`; realizer keys interned at the root step.
   - Tests:
     - after any sequence of edits with a realization after each, the pieces equal a full realization as a set; a clean map realizes nothing; a face edit redoes only the pieces touching its chunk (the others stay the same instances); a thicker wall in the neighbouring plus chunk moves an entity's piece;
     - `RemovePieces`, `MarkRealized`, stale chunks after writes; tables, areas and rejected writes leave nothing stale;
     - completion and progress without realization; the placeholder completes in 4 steps;
     - a `Step` run realizes at every stop (geometry pieces after step 3, entity pieces after step 4); a stepped and a full run give the same map up to piece order, revisions and stamps;
     - `RealizedRevision` round-trips; the reader refuses values outside −1..`Revision`.
9. **P9. End to end (done 2026-12-03):** tests through the public API only (`LevelGenSession`, `LevelGenWorldSerializer`, `LevelMapValidation`); the seed sweep checks maps; docs.
   - Tests:
     - the placeholder forced by name with map validation on finishes with no issue at all (errors or warnings): three done areas, face, door, window and entity pieces, nothing stale;
     - the same seed gives identical bytes, for whole runs and at every stop of stepped runs; different seeds give different rooms;
     - every stop of a stepped run publishes a realized world, the bare room before the furniture; the end equals a whole run up to piece order and revisions;
     - the bare room saved and loaded validates clean.
   - Seed sweep: `RunAnalyzer.AnalyzeMap` reports map validator errors and warnings, stale chunks, and, after the map phase, pending areas and a map without pieces; `MapAreas`, `MapEntities`, `MapPieces` in the CSV and a "Map (means)" report section. Skipped for runs without a map (`--end-at-phase graph`).
   - Docs: `GENERATOR.md` (config, map builders, realization, progress), `MAP.md` status.

Tests check hand-verified properties, not full-pipeline snapshots (AGENTS.md).

## Done when

- `dotnet build` and `dotnet test` pass.
- A config forcing `placeholder` with map validation on finishes without errors, and the same seed gives the same world.

## Open questions

- None currently.

## History

- 2026-12-02: designed. Collision (D10) folded in as Part A; realization included; `outside.rest`, the Spawn start marker and the piece keys for openings decided. No door leaf: the door is a static frame. Constants fixed (window and second-light chances, props per floor cell, tries, prop weights). D10 slots made relative to the mount (`Surface` + `Body`); slot key, occupancy index and "claims depend only on entity and type" written down.
- 2026-12-03: C1 done. `MapEntityTypeInvalid` split into `MapEntityTypeBoxInvalid` and `MapEntityTypeOccupancyInvalid`, with the reused table codes; the `MapEntityKeyMissing` → `MapEntityTypeMissing` rename moved from C4 into C1. Box rule made precise: `Body` needs volume, other boxes may be flat or a point.
- 2026-12-03: C2 done. Footprint is a `LilBox`; a collapsed (flat) axis on a grid plane takes the anchor's cell; contact claims only the footprint's outer faces; slot key is `LilSlotRef`; `WorldBox` added.
- 2026-12-03: C3 done. `FindEntityConflicts` returns `LilIssue`s with the validator's codes, so the four collision codes and the shared placement rules moved from C4 into C3. Any `BlocksMovement` face blocks crossing, openings included.
- 2026-12-03: C4 done. Validator checks collision only for entities whose anchor, position, rotation and type are sound; overlap subjects are entity, holder, cell; editor and validator share `EntityPlacementRules.FindOverlaps`.
- 2026-12-03: C5 done; Part A complete. `GENERATOR.md` Map section (entity types, `EntityFootprint`, collision in the editor and validator) and `MAP.md` (entities bullet, 02 status) updated.
- 2026-12-03: P0 inserted and done. The builder framework came first with `MapBuilderTest` (steps and sleeps only), so the timing tests stay unchanged: the placeholder settings were renamed `TestBuilderSteps`/`TestBuilderSleep` instead of removed, and the root builder decides completion and progress (virtual on `AMapBuilder`, area rules by default). P1 shrunk to the placeholder root.
- 2026-12-03: P1 done. `MapBuilderPlaceholder` is the default root builder (registry order: placeholder, test); its root step builds the space and the planned `outside` area owning the 10×10×6 box; `ExpandArea` only finalizes until P2. A default-config run now ends after 2 map steps with that one area.
- 2026-12-03: P2 done. `outside` expands into the planned `inside` (builder `placeholder`) and `outside.rest` (no builder, finalized at once); the room sits on the bottom layer, so its floor slab will face free void below (allowed: one owned side suffices). `inside` expansion only finalizes until P3. An area naming the placeholder without an `outside` or `inside` tag throws.
- 2026-12-03: P3 done. Room geometry lives in `PlaceholderRoom` (tables, shell, door, windows); window selection is `PickWindowColumns` (one roll per column, uniform fallback when none succeeds). Random draws in order: door wall (−X, +X, −Y, +Y), door column, window rolls (walls in that order, columns ascending), fallback. The doorway has no passage. The map validator reports no issues on the finished room.
- 2026-12-03: Outside origin moved from (-3, -6, -1) to (-4, -6, -1) so the room crosses a chunk plane on every axis for every size (a 4-wide room used to sit at x 0..3, inside one chunk column). Room box computed by `MapBuilderPlaceholder.InsideBox`; tests check all 25 sizes.
- 2026-12-03: P4 split into P4a and P4b. P4a done: reservation entities (`EnEntityKind.Reserve`, MAP-NOTES D11) instead of a builder-local door clearance or a `_` key prefix; the door clearance becomes a reservation in P4b, and realization skips reservations.
- 2026-12-03: P4b done. Entities live in `PlaceholderFurnishing`; `PlaceholderRoom.Build` returns the room box and door (`RoomLayout`). Props are budgeted by floor area instead of a count (min floor cells / 8, max floor cells / 4; wall items capped separately at wall columns / 4). Pivot, rotation and position rules made concrete (see Positions); the first light falls back through the other lamp keys. Random draws in order: first lamp key, its tries (floor: quarter turn, then cell; wall: column; ceiling: cell), second-light roll and key, prop area target, then per pick the weighted key and its tries. The map validator reports no issues on the furnished room.
- 2026-12-03: P5 done. Realization state is the serialized `LilMap.Realized`, cleared by every editor write except table additions and pieces (stale pieces are known). The realization step runs when no area is planned and the map is not realized; the placeholder now takes 4 map steps. Entity pieces also move off every boundary a `Body` touches, not only the mounted one. Pieces in order: faces (spaces by id, chunks in key order, face index), openings by id, entities by id. Non-doorway, non-window openings make the placeholder realizer throw.
- 2026-12-03: P6 inserted (end to end moved to P7) and done. Multi-step areas: builders stay stateless, progress lives in the map as `EnAreaState.Building` plus a serialized `LilMapArea.Stage` (`AdvanceArea`); the generator keeps handing a building area to its builder, seeds stage n from the area seed and n, and fails a step that leaves a building area at the same stage or unfinished after `MaxAreaSteps` = 1000 steps. Tests run generators to completion through `MapRunHelpers.RunToCompletion`, capped at 100 steps, so a builder bug fails a test instead of hanging it. The placeholder builds `inside` in two steps (geometry, then entities) and reads the layout back from the map instead of storing it; it now takes 5 map steps.
- 2026-12-03: P6 fix: the door clearance reservation moved into the geometry step, where the door is known, so the entity step needs only the room box; `PlaceholderRoom.ReadLayout` removed.
- 2026-12-03: P7 inserted (end to end moved to P8) and done. Chunk revisions instead of dirty flags: the editor app only receives world copies and may skip some, so nothing can be cleared on its behalf; it remembers the `Revision` it last drew and redraws `ChunksChangedSince` it. Stamps are serialized and copied with the map.
- 2026-12-03: P8 inserted (end to end moved to P9) and done. Realization runs at every stop instead of as the last step, incrementally over chunks stamped after `LilMap.RealizedRevision` (which replaces `Realized` and the editor's clearing of it). New pieces are appended, so stepped and full runs hold the same pieces in a different order; the realizer's own keys are interned at the root step, so their string tables match. Areas are shown by the editor app as overlays, not pieces.
- 2026-12-03: P9 done: end-to-end tests through the public API; the seed sweep checks maps (10 000 runs clean: 3 areas, about 8 entities and 82–246 pieces each). Library part of 02 done.
- 2026-12-04: the room always gets one piece of floor furniture (chair, table or wardrobe), placed right after the spawn, counting towards the prop budget. Random draws now start with its key and tries. Prompted by the seed sweep's walkable-surface stat: 561 of 10 000 rooms had no furniture on the floor.
- 2026-12-04: the editor app (Part D) moved to its own undertaking, `UNDERTAKING_03.md`; the later undertakings were renumbered (+1). With it gone, 02 is done.
- 2026-12-06: the spawn faces a random compass direction (one of 8) instead of always +Y. Random draws now start with its facing.
- 2026-12-06: wardrobes keep the cell column in front of them clear with a `reserve.clearance.wardrobe` reservation, placed together with the wardrobe or not at all. Reservations may now overlap each other (MAP-NOTES D10, D11), so the clearances of a wardrobe and the door can share a cell.
- 2026-12-06: entity links (`LilMap.EntityLinks`, MAP-NOTES D12). Each wardrobe is bound to its clearance; `RemoveEntity` removes bound entities together and returns their ids.
- 2026-12-06: map progress credits building areas: a builder says how many steps an area takes (`AMapBuilder.AreaSteps`; the placeholder room takes 2), and a building area counts `Stage / steps`. The placeholder run now shows 5 → 65 → 80 → 100 % instead of staying at 65 % during the room's first step.
- 2026-12-06: notch fillers. The realizer adds `debug.geo.filler` box pieces (`debug.geo.filler3` when the finishes differ between axes) closing the gaps where panels meet at room corners, wall–slab edges and openings (MAP-NOTES D7). Pieces gained `Finishes` (one finish per axis); fillers next to a floor or roof take the slab's finish, others continue each wall's. The placeholder room now has about 68 fillers; mean generation time in the seed sweep rose from 21.6 to 24.5 ms.
- 2026-12-27: `MapEntityBlocksOpening` counts the real outline of an opening instead of its whole faces (05, P2.1b).
- 2026-12-27: hung things count the outline too, and a reservation can keep only its box clear instead of whole cells (`EnOccupancy.Exact`) (05, P2.1b).
