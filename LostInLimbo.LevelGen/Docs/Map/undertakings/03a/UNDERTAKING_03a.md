# UNDERTAKING_03a: Map work before 04

This undertaking collects self-contained work on the map layer and its builder helpers that needs no theme catalog, so it can be built before `UNDERTAKING_04.md`. Each part has its own phase letter. Stacking comes first, as phases S1–S2 (one level), then bodies clear of boundary thickness, B1, then stacks of any depth, S3. Stair shapes (R1) and walking paths (W1) are independent of the rest. Exact placement on cell surfaces (G1) builds on S3's contact rule. Drawn boxes (C1) follow G1: where things are drawn, how far they may clip, and what they may not clip into. C2 then holds reservations to drawn boxes, so a spill can't close a doorway or a path. C3 lets builders try a feature spot without exceptions, as they already can for entities. C4 fits pictures and carpets between the walls around them, as furniture is, and C5 keeps everything clear of door and window frames that stand out of their wall. Opening trims (O1) then draw doors and windows only where no perpendicular wall or slab covers them, and strip fillers (O2) close the recess a trim can leave beside them. Openings too small (O3) are then reported as errors: a window must keep some glass, and a passable opening must fit the player. Notch fillers (O4) then treat a hole as a missing face, closing the gaps it left. Missing blocks (O5) then keep a wall's top level where a block of the platform on it is missing, and missing wall blocks (O6) do the same for rims, thresholds and wall ends beside a gap in a wall.

Design background:
- `MAP-NOTES.md` D10 (entity types and collision), D11 (reservations) and D12 (object links);
- `UNDERTAKING_01.md`: Features (boxes, end heights) and floor height;
- `UNDERTAKING_05.md`: its decision 13 and open question 8, where stacking was decided.

---
## Status

- Designed 2026-12-14; stacking, then stair shapes and walking paths, moved here from `UNDERTAKING_05.md`. Do not execute without an explicit command.
- S1 built 2026-12-14.
- S2 built 2026-12-14 (library, and the editor app on package 0.0.25); confirmed in the app 2026-12-14.
- B1 built 2026-12-14 (library, and the editor app on package 0.0.26).
- S3 built 2026-12-14 (library, and the editor app on package 0.0.28).
- R1 built 2026-12-15 (library, and the editor app on package 0.0.28, together with S3's part); confirmed in the app 2026-12-15.
- W1 built 2026-12-15 (library; the editor app needs nothing, since reservations are never realized).
- G1 built 2026-12-15 (library, and the editor app on package 0.0.30).
- C1 designed 2026-12-15; built 2026-12-16 (library, and the editor app on package 0.0.30).
- C2 designed 2026-12-16; built 2026-12-16 (library, and the editor app on package 0.0.30).
- C3 designed 2026-12-16; built 2026-12-16 (library, and the editor app on package 0.0.30).
- C4 designed and built 2026-12-17 (library only; the editor app draws entities where their pieces say).
- C5 designed 2026-12-17; step 1 (library) and step 2 (editor app, package 0.0.36) built 2026-12-17; not yet looked at in the running app.
- C6 designed and built 2026-12-17 (library only).
- C7 designed and built 2026-12-17 (library only).
- O1 built 2026-12-16 (library, and the editor app's reader; the app's part waits for a pack).
- O2 built 2026-12-17 (library only; the editor app draws the strip fillers as notch fillers, by key).
- O3 designed 2026-12-17; built 2026-12-17 (library only; the editor app lists issues generically).
- O4 built 2026-12-17 (library only; the editor app draws fillers by key).
- O5 designed 2026-12-17; built 2026-12-17 (library only; the editor app draws fillers by key).
- O6 noted 2026-12-17; designed and built 2026-12-17, gap length raised from 3 to 4 blocks 2026-12-17 (library only; the editor app draws fillers by key).
- O7 designed and built 2026-12-17 (library only; the editor app draws fillers by key).
- O8 designed and built 2026-12-17 (library only; the editor app draws fillers by key).
- M1 designed 2026-12-17; step 1 (library) and step 2 (editor app) built 2026-12-17; not yet looked at in the running app.
- Stop after every phase.

## Goals

- **Stacking:** things stand on furniture, such as a lamp on a nightstand or keys on a table.
- **Shelves:** one prop carries things on several boards, each compartment limited in height.
- **The placeholder room shows it:** small items on its tables and in a bookcase, visible in the editor app.
- **Bodies clear of boundaries:** entities are never drawn into walls or slabs, which matters in low, degenerated storeys; builders can ask how much room is above a surface.
- **Stacks of any depth:** a vase on a pile of books, crates on crates; a support lying on its side carries things on the surfaces listed for that side.
- **Stair shapes:** a staircase says its shape (straight, U-turn, spiral), and the validator checks its box against the rise between its floors. The placeholder room sometimes has stairs or a ladder onto its roof, so the editor app shows features.
- **Walking paths:** paths between doors stay clear of furniture, through one shared helper that 05's rooms use as well.
- **Exact placement on cell surfaces:** grid entities that opt in share cells and are tested box against box, so several small pictures fit on one wall face; a mounted entity rests on its floor, wall or ceiling by the same 80% contact rule as stacked items; builders can nudge furniture off a thick wall into the next cell.
- **Drawn boxes:** everything is drawn clear of walls and of each other, clipping into walls only as far as its inner box allows. Reservations keep their boxes clear of spills too, entities and stairs alike, so a doorway or a path can't be closed by things pushed off thick walls.
- **Openings drawn where they are visible:** door and window pieces stop at perpendicular walls and slabs, insets describe the real clear area, no recess is left beside a trimmed opening, and an opening too small to see through or pass is an error.
- **Features of their own size:** stairs and ladders say in metres how much of their cells they take, so stairs beside a thick wall are narrower instead of being pushed into the room.

## Non-goals

- The catalog side of stacking: `ThmAsset.Surfaces`, the `AddToMap` copy and its catalog check. These stay in 04, as 05's feedback F6.
- Anything hanging from a support (a coat on a hook, a lamp under a shelf).
- Closed storage, such as drawers or a fridge: a container holds things, a surface carries them.
- Non-rectangular surfaces: a round table uses one or more rectangles inside its top.
- Theme builders that place stacked items (05).
- Real feature assets and their realization (05's F5): the placeholder draws a debug staircase only. Builders that make stairs (05's P6).
- Paths across several areas: a path stays in one area.

---
## Stacking

*(Decided in 05: 2026-12-13 that stacking is designed, 2026-12-14 its mechanism, open question 8. Moved here 2026-12-14.)*

- **Surfaces in the data:**
  - `LilEntityType.Surfaces` (and its spec): an array of `LilEntitySurface(Min, Max)`. Each is a box in the type's local frame, the space where things may stand: they stand on its bottom (`Min.Z`, the surface height) and must fit inside it.
  - A flat box (`Max.Z == Min.Z`) is open above, as on a table top or the top of a bookcase: the type sets no limit there, the room does (see Boundary thickness and its headroom query).
  - A bookcase has one surface per compartment, each as high as the gap to the board above, plus its open top. Empty means nothing stands on the type.
  - Surfaces lie within the type's box. Only types with `Body` occupancy may have surfaces, so a rug carries nothing.
  - Set through `LilEntityTypeSpec` until 04, whose `AddToMap` copies them from `ThmAsset.Surfaces` (05's feedback F6). Surfaces are part of the type's identity, like its box.
- **Rest faces:** `LilEntityType.RestFaces: EnRestFaces` (and its spec), the faces of the type's box that a carried item may rest on:
  - a new flags enum (`: byte`): `None`, `Bottom`, `Top`, `XMinus`, `XPlus`, `YMinus`, `YPlus`;
  - the spec defaults to `Bottom`, so every type stands upright unless told otherwise; `None` means it is never carried;
  - examples: a vase `Bottom`; a book `Bottom | XMinus` (lying flat, or standing on its bottom edge); a bowl on a drying rack `Bottom | Top`;
  - part of the type's identity, like its surfaces. They apply only to carried items: an entity on the grid keeps its free rotation.
- **Root:** the entity on the grid at the bottom of a carried entity's chain of supports (`Support`, below). In S1–S2 chains are one level, so the root is always the support. The rules that name the root (claimed and shared slots, the exact overlap test, the `Slots` overload, the realization offset, the support index) need no change when S3 allows deeper chains.
- **The supported entity:** `LilEntity.Support: int` (and its spec): the id of the entity it stands on, 0 = none (on the grid, as now). A supported entity:
  - has a live support with a lower id (it had to exist first, and ids are never reused, so chains can't loop and the validator needs one pass in id order);
  - may have a support that is itself supported (from S3, see Stacks of any depth; until then one level), whose chains need no new field on the entity;
  - neither it nor its support is a `Reserve`;
  - has no `Mount`. Its anchor is a footprint cell of the support, so its area is the support's. Its position lies in the closed box of its own footprint, not of its anchor cell, since its pivot may rise past the support's cells (`img/carried-anchor-conflict.svg`);
  - rests on one of the support's surfaces, tested in the support's local frame: its rotation relative to the support turns one of its rest faces down (that face's outward normal goes to −Z, within tolerance), followed by any turn about the vertical; its turned box's bottom is at the surface's `Min.Z` (within `MapTolerances`); on a surface open above, at least `StackingRules.MinContactFraction` (80%) of the face in contact (the box face turned down) lies on the surface in plan, so it may overhang and take any yaw (centre of mass is ignored; the placeholder's pile depth keeps stacks believable); in a compartment its turned box lies wholly inside, since walls allow no overhang. So the rule holds for any orientation of the support, including furniture on a ceiling (degeneration), and the realizer needs nothing new: it keeps the entity's rotation (S3 refines which face a support rests on, see Which way is up);
  - claims no slot in its root's footprint cells, neither volumes nor face surfaces: a book on a shelf against a wall doesn't claim the wall the shelf already holds. Its `Body` still claims every other cell its box reaches, so a TV taller than its stand claims the cell above, and a ceiling lamp can't hang into it;
  - shares those other slots with the other items on the same root: they are tested against each other exactly (below), so two photo frames on a dresser may both rise into the cell above it. Anything else conflicts with each item holding such a slot;
  - doesn't overlap another item on the same root (an exact world-box test; touching is allowed);
  - obeys the placement rules over its whole box, like any entity (footprint, crossing, openings, and from B1 boundary volume): an item rising through the ceiling is refused with `MapEntityCrossesBoundary`, or with `MapEntityFootprintInvalid` when the cell above is void or solid.
- **Removal.** `RemoveEntity` on a support also removes what it carries and returns it, like `Bound` (D12). The editor keeps an index from each support to what it carries, which also gives each carried entity's root; like `SlotOccupancy`, it is rebuilt on construction and never stored.
- **Shared slots in the occupancy index.** `SlotOccupancy` keeps one non-reservation holder per slot, except slots shared by items on one root, which keep a set of holders (like reservations):
  - `FindOverlaps` reports every holder that isn't carried by the same root as the proposed entity;
  - releasing an item keeps the slot for the others;
  - the validator's one-pass `MapEntityOverlap` applies the same rule.
- **Checks:**
  - `AddEntityType` throws `ArgumentException`, and the validator's table stage reports `MapEntityTypeStackingInvalid` (next to `MapEntityTypeBoxInvalid`), for a surface with a non-finite corner, with min > max on an axis, with an empty standing area, outside the type's box, or on a type without `Body`, and for rest faces with undefined bits.
  - `FindEntityConflicts` and the validator report `MapEntitySupportInvalid`, `MapEntityNotOnSurface` and `MapEntityStackOverlap`.
  - `MapEntityNotOnSurface` covers the pose: a box bottom not at a surface's height, a box outside every surface at that height, or a rotation that doesn't rest the item on one of its rest faces.
  - `MapEntitySupportInvalid` covers: a supported support (until S3); a support id not lower than the entity's; a support in another space; a support without `Body` or surfaces; a `Reserve` at either end; a carried entity with a `Mount`, with an anchor outside the support's footprint, or whose type has no rest faces. With it, nothing later is checked, and the entity claims nothing (editor index and validator alike).
  - A missing or removed support is a reference error, like `SpaceId`: `AddEntity` and `FindEntityConflicts` throw `ArgumentException`; the validator's stage 2 reports `MapReferenceMissing` or `MapReferenceRemoved`, and the editor refuses to load the map.
  - The placement rule "the footprint covers the anchor" doesn't apply to a carried entity, whose anchor is a footprint cell of its support instead: an item on a surface lying on a grid plane (the top of a 1 m dresser) covers only the cell above.
  - The exact overlap test compares only `Body` items; the pose test is skipped by the validator while either type's stacking data is invalid.
  - D10's principle holds in its purpose: a claim set can be recomputed at any time and never goes stale. Its exclusivity doesn't hold for items sharing a support (see Shared slots). A carried entity's claims depend on its fields, its type and its root, and no support below it can change or disappear while the entity lives (removal cascades).
- **Public API.** A carried entity's slots depend on its root, so:
  - `EntityFootprint.Slots` gains an overload that also takes the root entity and its type (the support, at one level);
  - the existing `Slots(entity, type)` throws `ArgumentException` for a carried entity;
  - its callers switch to the new overload: `LevelMapEditor.Objects`, `EntityPlacementRules` and the validator's `MapObjectChecks.Areas`.

  The change is not breaking for existing data, where every `Support` is 0.
- **Realization:**
  - A carried entity's piece takes its root's offset (its support's, at one level), not its own. The realizer moves a body off every boundary its box touches, by half that boundary's thickness. So a table rises off the slab, while the keys on it touch no boundary; with their own offset they would sink into the table.
  - A carried entity's chunks include its root's, so the pieces are remade together.
  - The same rule holds for 04's realization pass.
- **Builders** (05) use it for tabletop items, POIs on tables, books on shelves, a TV on its stand, and a lamp on a nightstand.
- **Why a field rather than a D12 link** (the form named when 05 first decided stacking):
  1. `AddEntity` must know the support before it claims slots, but a link can only be added after both ends exist.
  2. Claims must never go stale (D10). A field can't change after the entity is added, and its support can't go first. A link can be removed on its own (`RemoveLink`), which would change the carried entity's claims behind the occupancy index's back.
  3. `Bound` is symmetric, so removing the keys would remove the table. A link would need a new directed kind with a one-way cascade, as well as claims that read links.
  4. The cost is one int per entity, usually 0.
- **Rejected:**
  - a `Top` slot per cell: only one item per table cell;
  - composite assets with items baked in: no variety, and POIs couldn't lie on tables;
  - a geometric relation with no reference (items claim nothing, and the validator finds the support by geometry): removal couldn't cascade without a spatial search, and nothing would record the relation;
  - one entity type per pose (`book.lying`, `book.standing`): duplicated assets, and a POI item would need a type per pose;
  - free orientation with only the box bottom checked: nothing stops an upside-down vase;
  - a list of arbitrary rest rotations: more general (a leaning book), but hard to author and validate. A tilted photo frame is just its asset's box resting on `Bottom`.

## Placeholder demo

The placeholder room (`UNDERTAKING_02.md`) puts small items on its tables and in a bookcase, so stacking is seen end to end, compartments included.

- **Surfaces on debug types:** `ItemDef` gains `Surfaces`, passed to the type spec. The debug table (1.6 × 0.8 × 0.75 m) gets one surface, its whole top at 0.75 m, open above.
- **Bookcase:** a new `debug.ent.bookcase`, 0.8 × 0.3 × 1.8 m (so it keeps a 0.1 m margin to a side wall in a corner cell, more than the wall's 0.075 m half-thickness), placed like the wardrobe (`WallFloor`, with its own front clearance, `reserve.clearance.bookcase`), with weight 1 in the prop weights. Its surfaces:
  - four compartments, 0.76 × 0.28 m and 0.4 m high, standing at 0.05, 0.47, 0.89 and 1.31 m;
  - its open top at 1.8 m.
- **New debug items:** small `Body` props with a new placement `EnItemPlacement.OnSurface`:
  - `debug.ent.book`, 0.25 × 0.18 × 0.05 m (its local X is its height), rest faces `Bottom | XMinus`: lying, or standing on its bottom edge;
  - `debug.ent.vase`, 0.15 × 0.15 × 0.45 m: rest faces `Bottom`; too tall for a compartment, so it stands only on a table or on the bookcase's top.
- **Placement:** `PlaceholderFurnishing` runs a step after the furniture. Each surface of each placed table or bookcase gets up to `MaxItemsPerSurface` (2) items, each only with chance `SurfaceItemChance` (0.5), so many surfaces stay bare:
  - each item is picked among the items that fit the surface's height in some pose, then gets a seeded rest face among those whose turned height fits, so a bookcase gets standing and lying books;
  - it gets a seeded quarter turn relative to the support plus a seeded twist of up to `MaxSurfaceItemTwist` (±20°), then a seeded spot where its turned box fits on the surface, widened on an open surface by the share that may overhang (a spot overhanging too far is a refused try);
  - its anchor is the cell holding its position, clamped into the support's footprint (an item on a top at a grid plane would otherwise name the cell above);
  - up to `SurfaceItemTries` (6) spots per item, each tried through `FindEntityConflicts`; an item without a free spot is skipped;
  - the items are outside the prop budget, since they take no floor.
- **Editor app** (sibling repository `lil-level-editor`):
  - `DebugAssetCatalog` gets colours for the new keys, with the usual facing tab: teal for the book, lavender for the vase, pale tan for the bookcase. Without them they show as magenta error boxes.
  - A type with surfaces below its top is drawn as an open shelf, not a solid box: back, sides, and a 2 cm board under each surface, all from the type in `map.EntityTypes`. Otherwise its contents would be hidden inside the box.
  - 03's "Pieces by key" table gains the three rows.
- **For 04:** T4's `DebugThemeCatalog` holds today's debug look, so it must carry the table's surface, the bookcase with its compartments, and the two items (through F6); from S3 on, also the book's cover surface.
- **From B1 on,** items are picked by `FindSurfaceHeadroom` instead of the surface's own height, so a low room gets nothing it can't hold.
- **From S3 on, piles of books:**
  - `debug.ent.book` gets one surface for `Bottom`: its cover, open above. A standing book carries nothing;
  - each lying book that was placed gets a seeded 0 or 1 item on top, picked by `FindSurfaceHeadroom` on its cover, and so on up the pile, to `MaxPileDepth` (3) items above the furniture, each with up to `SurfaceItemTries` spots. A vase ends a pile; in a compartment, the board above does;
  - the editor app needs nothing new: the book's surface is its top, so it is still drawn as a box.

## Boundary thickness

Entity collision runs on the grid planes: positions lie on them, and the realizer then moves a body off every boundary it touches by half that boundary's thickness. A body that doesn't touch a boundary isn't moved, so it can be drawn into one:
- in a degenerated storey 1 cell high with 0.25 m slabs, the clear height is 0.75 m. A 0.75 m table is drawn from 0.125 to 0.875 m and fits. A 0.2 m book on it passes the checks (its top at 0.95 m is under the 1.0 m plane) but is drawn from 0.875 to 1.075 m, 20 cm into the ceiling slab;
- the same happens without stacking: a 0.9 m dresser in that storey, or a body as wide as a corridor between two walls (its offsets cancel).

The fix, phase B1:
- **The rule:** for every `Body` entity except a `Reserve`, carried or not, its drawn box doesn't reach into any movement-blocking boundary:
  - the drawn box is the logical box plus the realization offset; a carried item uses its root's offset (see Stacking, Realization);
  - a boundary's volume is its face's rectangle, half its thickness on each side of the plane;
  - touching is allowed (within `MapTolerances.PositionEpsilon`);
  - the faces tested are those of the footprint grown by one cell, since an offset can move a box just past its footprint;
  - openings don't remove volume (conservative, as in the offset);
  - boundaries that don't block movement are ignored, as the crossing rule ignores them.
- **Code:** `MapEntityHitsBoundary`, from `FindEntityConflicts`, `AddEntity` and the validator. It is checked only when no crossing is reported, since a crossing body hits the boundary anyway. Placement order: footprint, crossing, boundary volume, openings. Geometry written after placement (a thicker slab type) isn't refused, as before; the validator catches it.
- **Shared offset.** `MapRealizerPlaceholder.EntityOffset` moves into shared internal code next to `EntityPlacementRules`, used by the realizer, the placement rules and 04's realization pass. So what is checked is exactly what is drawn.
- **Headroom query:** `LevelMapEditor.FindSurfaceHeadroom(supportId, surfaceIndex)`, in metres, the room above one surface of a live support:
  - for a compartment, its height;
  - for an open surface, the distance from the surface as drawn (its `Min.Z` plus the offset the support is drawn with) up to the underside of the first movement-blocking boundary above (its plane minus half its thickness), measured along the support's up axis, the smallest over the cell columns under the surface. A void, solid or out-of-limits cell counts as a ceiling at its plane;
  - 0 for a support whose up axis isn't a grid axis (a tilted table), so builders plan nothing on it;
  - entities are ignored; `FindEntityConflicts` still settles those (a wall shelf above the table, a ceiling lamp).

  Builders (05) and the placeholder pick only items whose turned height fits the headroom.
- **Effect:** entities that were drawn clipped are now refused. The placeholder keeps its margins (wall half-thickness 0.075 m against margins of at least 0.1 m), so its rooms should change little; the seed sweep confirms it.

## Stacks of any depth

Phase S3 lifts the one-level limit: a vase on a pile of books, crates on crates, a book on a crate lying on its side. It comes after B1 and extends B1's rule and headroom query to chains. S1–S2 are written against the root, so most rules carry over unchanged.

- **Chains.** A support may itself be carried. Supports have lower ids, so chains can't loop, and the validator's one pass in id order sees every support before what it carries. There is no depth limit in the map layer: ids bound the chains, and each check reads only the support, the root and the compartments below. Builders limit their own piles.
- **Surfaces per rest face.** `LilEntitySurface` gains `Face: EnRestFaces` (and its spec), exactly one face, default `Bottom`: the face the type rests on while the surface holds things.
  - The box stays in the type's local frame. Its up is opposite that face's outward normal: things stand on its side toward the face (for `Bottom`, at `Min.Z`) and fit inside it; a box flat along that axis is open above.
  - A crate lists its top for `Bottom` and a side for `XMinus`; a book lists its cover for `Bottom` and nothing for standing on its edge.
  - The face needn't be among the type's rest faces: those say how the type may be carried, while a root may stand any way. A table with rest faces `None` keeps its top.
- **Which way is up.** A support offers only the surfaces of the face it rests on:
  - a carried support rests on the rest face its pose turns down;
  - a root mounted on a floor or a ceiling rests on the face of its box turned toward that face: a crate on its side on the floor rests on its side, and a nightstand fixed to a ceiling, upside down, still rests on `Bottom`;
  - any other root rests on `Bottom`, in its own frame whatever its orientation: a wall shelf, or furniture standing on a wall by degeneration;
  - a root mounted on a floor or a ceiling with no face turned toward it (a tilted one) carries nothing.

  The pose test runs in the support's frame turned so that its resting face is down, so up is the same all along a chain. Compared with S1, only roots mounted on a floor or a ceiling that don't rest on `Bottom` change: on their side they carry by the surfaces of that side, tilted they carry nothing.
- **Compartments below.** A carried item stays under the top of every compartment its supports stand in, so books piled in a compartment don't pass through the board above. In plan it already lies within every surface below it, since each surface lies within its type's box.
- **Shared slots and overlap.** Items with one root share the slots outside the root's footprint, as in S1, and are tested exactly against each other, except against the supports below them, which they rest on or stand inside.
- **Removal** cascades up the chain: removing a book removes the pile and the vase above it, and removing the table removes all. The walk is iterative, so a tall pile needs no deep recursion; `Bound` groups mix in as today.
- **Realization and B1.** Every carried piece takes its root's offset, and its chunks include its root's; the supports between don't matter, since the offset reads only the root's boundaries. B1's drawn box uses the same offset, so a pile reaching a low slab is refused with `MapEntityHitsBoundary`.
- **Headroom.** `FindSurfaceHeadroom`:
  - on a carried support, measures from the surface as drawn up to the first blocking boundary, as for a root, and gives no more than the room left under the compartments below;
  - on any support, gives 0 for a surface of a face it doesn't rest on, such as a standing book's cover or a crate's top while it lies on its side.
- **Codes.** No new codes:
  - `MapEntitySupportInvalid` no longer covers a carried support;
  - `MapEntityNotOnSurface` also covers an item on a support whose resting face has no surface that holds it, and an item rising above a compartment below;
  - `MapEntityTypeStackingInvalid` also covers a surface whose face isn't exactly one defined face.
- **Rejected:**
  - surfaces for `Bottom` only, so a support on its side carries nothing: a crate used as a shelf would need its own type;
  - sharing slots by the direct support: a frame on a table and a vase on a book on that table, both rising into the cell above, would conflict;
  - every root resting on its own `Bottom`: a crate on its side on the floor would carry things sideways;
  - the face toward any mount: a wall shelf would rest on its back;
  - a depth limit in the map layer.

## Stair shapes

*(Moved from `UNDERTAKING_05.md` 2026-12-14; its Features keep how the builders use each shape.)*

![Stair shapes on the 1 m grid: a straight flight crossing the slab, stacked U-turn flights in a shaft, and a spiral](../05/img/stairwell.svg)

- **Data:** `LilFeature.Shape: EnFeatureShape` (`: byte`, and its spec): `None` (ladders, ropes, ramps), `Straight`, `UTurn`, `Spiral`. Stairs need a shape other than `None`; other kinds need `None`. The existing `Direction` is the way the first flight climbs.
- **Rise:** from the floor under the box's bottom layer at its near end to the floor of the arrival cell. Floor heights follow 01's rule: the grid plane plus half the slab.
- **Risers and run:** n = ceil(rise / `MaxRiser`) risers, `MaxRiser` 0.18 m; a flight of k risers needs (k − 1) × `Tread` of run, `Tread` 0.28 m. A 3 m storey needs 17 risers and about 4.5 m of run; a 4 m storey (a mansion's ground storey) 23 risers and about 6.2 m.
- **Per shape** (the box builders use for a 3 m storey; for 4 m in brackets):
  - **`Straight`:** its long side lies along `Direction`, at least the run of n risers long. It reaches from the lower floor to one layer above the upper floor: that layer gives headroom over the top steps, and the box is the stairwell hole (01, Features). It arrives in the cell beyond its far end, in its top layer. W × 5 × 4 (W × 7 × 5).
  - **`UTurn`:** two flights side by side across the long side, each half the box's width. The first climbs along `Direction`; the second returns from a half landing at the far end, as deep as a flight is wide. Its length is at least the run of ceil(n / 2) risers plus the flight width, and its height is the storey. It arrives beyond its near end, in the layer above the box. 2W × 4 × 3 (2W × 5 × 4).
  - **`Spiral`:** a 2 × 2 footprint and one full turn per storey, as high as the storey. It arrives beyond its near end, in the layer above the box. 2 × 2 × 3 (2 × 2 × 4).

  Which way a U-turn or a spiral turns comes with the feature assets (05's F5).
- **Checks:**
  - `MapFeatureShapeInvalid`: a shape that doesn't suit the kind, a `Direction` not along the long side, a `UTurn` of odd width, a `Spiral` whose footprint isn't 2 × 2, or a `Straight` under 2 layers. `AddFeature` throws `ArgumentException`, and the validator reports it.
  - `MapFeatureRiseUnfit`: no floor at either end, a rise of 0 or less, or a box too short for its rise. Only the validator reports it: floors may be written after the stairs, so (as in B1) later geometry isn't refused.
  - A box too low for its storey needs no check of its own: the arrival cell follows from the box, so it then lies below the upper floor and has no floor, which `MapFeatureRiseUnfit` reports.
  - The arithmetic lives in one internal helper, `StairRules`, used by the validator and later by 05's `StairFlight`, so builders size a box exactly as it is checked.
- **Placeholder demo,** so the editor app shows features before 05:
  - A room gets at most one way onto the roof, added by `PlaceholderRoom` after the doors and before the windows: stairs, or else a ladder. Nothing more: no passage, no railing, no door on the roof, just a way up. The windows then skip every wall column beside the climb's reservation (the stairs box and landing, or the ladder and its approach). The random draw order is doors, climb, windows, joins.
  - **Stairs** come in a room with a side of at least `StairsMinRoomLength` (7: a landing cell, the 5-cell box, and a cell under the arrival), with the seeded chance `StairsChance` (0.5).
  - It is a `Straight` staircase 1 wide, sized by `StairRules` for the room's 3 m rise: 1 × 5 × 4, against a wall, along a side of 7 or more. Its box reaches from the floor to the layer above the roof, which lies in `outside.rest`'s cells (the outside box has three free layers there). `AddFeature` clears the roof slab inside the box, which makes the hole; the arrival cell is on the roof, over the room, so its floor is the roof slab.
  - Its spot is seeded among those where the wall beside the box has no opening and neither the box nor its landing (the room cell before its near end) lies in front of a door. A room without such a spot gets no stairs.
  - In the `Reserve` step, a `reserve.clearance.stairs` reservation covers the box's cells in the room and its landing, bound to the feature (D12), since furniture may otherwise stand in feature cells (D10). Reservations don't conflict with each other, so the door rule above is what keeps the stairs out of the door clearances. With W1, the landing is also a path target.
  - The realizer emits one piece per live staircase, key `debug.feat.stairs.<shape>` (`debug.feat.stairs.straight` for now): pivot at the middle of the near end's bottom edge, on the lower floor; local +Y along `Direction`; scale (box width, box length, rise). Its chunks are its box grown by one cell, since its rise reads the floors at both ends.
  - The editor app draws that key as ceil(rise / 0.18) solid steps filling the scaled box, stone grey; 03's "Pieces by key" table gains the row.
  - **Ladder:** a room without stairs that is 5 × 5 or bigger gets a ladder onto the roof with the seeded chance `LadderChance` (0.5). Stairs are tried first, so no room gets both.
  - The ladder is a `Ladder` feature (shape `None`), a 1 × 1 × 3 column from the floor up to under the roof slab, mounted on the wall behind it; the shell walls are mountable, so `AddFeature`'s support rule holds.
  - Its spot is seeded among the room cells along a wall where that wall has no opening behind the column, and neither the column nor its approach (the room cell in front of it) lies in front of a door. A room without such a spot gets no ladder.
  - On top, no trapdoor: a `Hole` opening on the column's top face, in the roof slab, as 01 has it (the box ends under the slab, the opening sits on its boundary face). It is 1 × 1 with inset 0, has no passage and is passable both ways. The player climbs out onto the roof.
  - In the `Reserve` step, a `reserve.clearance.ladder` reservation covers the column only: a ladder is thin and stands against its cell's wall side, so a climber fits in its cell. The hole and the reservation are bound to the ladder (D12), so they go with it. The approach is a path target (W1), and every room has a door, so a path always keeps it clear, 2 cells high.
  - The realizer emits one `debug.feat.ladder` piece: pivot at the bottom middle of the column's wall face, moved off the wall by half its thickness, on the lower floor; local +Y away from the wall; scale (1, 1, the height to the roof's floor), so its rails reach through the hole. A `Hole` opening gets no piece: the missing slab face is the hole (the realizer's rule "doorways and windows only" gains `Hole`).
  - The editor app draws that key as two rails with a rung every 0.3 m, steel grey; 03's "Pieces by key" table gains the row.
  - **For 04:** its `MapRealizerCatalog` (T5) replaces this realizer, so it must realize features as well: 05's F5 becomes required in 04, and T4's `DebugThemeCatalog` carries `debug.feat.stairs.straight` and `debug.feat.ladder` as `Feature` assets. T5 also realizes a `Hole` opening, without an asset.

## Walking paths

*(Moved from `UNDERTAKING_05.md` 2026-12-14, where it was one line among the furnishing sub-builders.)*

MAP-NOTES D11 gives the mechanism: "a path is a chain of reservations, one per straight run of cells. How to route a path is the builder's rule." `PathKeeper` is that rule, shared by every builder.

- **Where:** a builder part (`Builders/Parts/PathKeeper`), used by the placeholder now and by 05's room builders later. It works in one area.
- **Walkable cells:** cells of the area that are neither solid nor a feature, with a movement-blocking floor below (a slab, or a solid cell; a `Hole` passes movement, so it is no floor), whose volume no non-reservation entity holds (so a rug doesn't block a path). A path's column is that cell plus the area's empty cells above it, reached through faces that don't block movement, up to `ClearanceHeight` (2 cells), as for the door clearances; in a storey one cell high, one cell.
- **Targets:** the cells to join: the room cell in front of each doorway, plus any the caller adds (05: its POIs). The first is the root: in 05 the entrance, in the placeholder the door with the lowest id.
- **Route:** each further target, in the given order, joins the network built so far (a target already on it adds nothing) by the shortest route over walkable cells, searched from the target to the nearest network cell (a Dijkstra over cell and heading, so turns count):
  - fewest cells, then fewest turns; ties by a fixed direction order (−X, +X, −Y, +Y), then by cell order. No randomness;
  - the route's cells join the network, so the paths form a tree. They may cross other reservations, such as door clearances.
- **Reservations:** one `Reserve` entity per straight run: a `Body` box filling the run's columns, inset 0.15 m (D11), so it claims volume and no faces: a rug on the path and a painting beside it stay allowed. A type has one box, so each run size has its own type, `reserve.path.len<L>.z<H>` (L cells long, H cells high, always 1 wide), added on first use under the caller's key prefix (the placeholder's `debug.ent.`). The box lies along the run, its pivot at the run's centre on its floor. Runs overlap at their corner cells, which reservations allow; a run also ends where the column height changes, and the next starts at the cell that changes. A route is added only when all its runs fit (`FindEntityConflicts`), as D11 asks for an item and its reservations. Paths aren't bound to doors.
- **Failure:** a target without a route gets no path. `PathKeeper` returns the targets it couldn't join, and the caller decides (05 moves the POI). In the placeholder it doesn't happen, since its paths come before its furniture.
- **Placeholder:** in its `Reserve` step, after the door and climb clearances, `PathKeeper` joins the room cells in front of its doors (in door order, so the first door is the root), then the stairs' landing or the ladder's approach (`RoomClimb.Approach`). The room is still empty then, so an unjoined target is a bug (`InvalidOperationException`). Furniture then avoids the paths, so a room with several doors holds a little less; the seed sweep confirms its rooms stay furnished. A path may cross the centre cell, so the spawn now takes the free floor cell nearest the centre (fewest cells along X plus Y, then (Y, X)), facing north on a cell that refuses its drawn facing (turned 45° beside a wall it claims the wall's face). Unturned it fits any cell no reservation covers, and over every room size the reservations leave at least half the floor free, so the spawn is always placed. The editor app needs nothing new: reservations are never realized.

![PathKeeper's real output for a 12 × 9 room: five targets joined by seven runs around a partition, furniture and a hole, with a run breaking under a low ceiling](img/path-keeper-example.svg)

## Exact placement on cell surfaces

Stacked items may stand anywhere on a surface while 80% of their contact face lies on it (S3, `StackingRules.MinContactFraction`). G1 treats a cell's floor, wall or ceiling the same way, for the entities that opt in. Two cases drive it:
- several small pictures on one 1×1 wall face;
- a 1×2 bed beside a thick outer wall: it doesn't fit in what the wall leaves of its cells, but it fits if it reaches into the next cell.

**Where the rules stand today.**
- The bed case is already legal: a floor-mounted entity's pivot must lie in its anchor cell, and its footprint may cover any cells. Pushed off the wall, the bed covers a third cell and passes every rule. Two things are missing: it claims the whole third cell (no other entity may use the rest of it), and no builder moves an item off a wall.
- The pictures case is refused by design: one non-reservation holder per slot (MAP-NOTES D10), so two pictures on one wall face conflict (`MapEntityOverlap`). Only entities carried by the same root share slots and are tested exactly.
- A mount's support is checked at the anchor face only (`MapRules.HasSupport`): a 2-wide picture half over a cell without a wall is not caught, unless that face has an opening.

**Exact sharing, opted in per type.**
- A new flag `EnOccupancy.Exact` (a bit of the existing byte enum; no format change). Two grid entities that both have it share slots and are tested against each other box against box. Every other pair conflicts on a shared slot as now: reservations, carried entities, entities without the flag. So existing data, overlap tests and clearances keep their meaning.
- `SlotOccupancy` generalizes its carried holder ("a group on one root") into an exact group; carried behaviour is unchanged.
- The exact test:
  - **bodies:** the separating-axis test of S3 (`StackingRules.BoxesOverlap`), each body's box first grown to a movement-blocking face it comes within `MapTolerances.WallContactDistance` of. A wardrobe near a wall still takes that wall, so no painting hides behind it;
  - **flat entities on the same plane** (a `Surface`-only box with no depth along its mount's axis: carpets, flat pictures): their rectangles are tested for overlap in the plane, since a 3D test would call them touching;
  - touching is allowed, within `MapTolerances.PositionEpsilon`, as for stacked items.
- The code stays `MapEntityOverlap` (subjects: the entity, the holder, the first shared cell), in the editor and the validator through `SlotOccupancy`.
- W1's walkable cells ("no non-reservation entity holds the volume") stay cell-based: a shared cell is still held, so a bed reaching 0.3 m into a cell blocks a path through it.

**Contact rule for mounts** (shared with stacking).
- The face of a mounted entity's box turned most toward its mount (its back on a wall, its bottom on a floor, its top on a ceiling) is projected onto the mount plane, and at least `MinContactFraction` of that projection must lie over **supported faces** of the plane: faces where `HasSupport` holds and that have no opening. There is no flatness check: a tilted crate on the floor passes, and an entity hovering off its mount is `MapEntityMountOffPlane`.
- `StackingRules.ContactFraction` sums over a list of rectangles: a stacked item gets its one surface, a mounted entity the supported unit faces its footprint touches in the plane. They don't overlap, so the clipped areas add up.
- A picture can't hang in the air, and a bed may reach partly over a hole, but not far. Entities at today's default positions cover 100%, so nothing existing changes.
- A new code, `MapEntityMountContactLow` (the grid twin of `MapEntityNotOnSurface`): checked with the other placement rules (`EntityPlacementRules`), once the footprint is known; its subjects are the entity and the first unsupported face it touches. `MapEntityMountUnsupported` keeps its narrow meaning (no support at the anchor's mounted face, checked first, for features too), and when it fires the contact check is skipped, so one cause gives one issue. It is skipped too after a footprint problem or `MapEntityBlocksOpening`.

**Nudging off a wall** (for builders).
- An internal builder part, `PlacementNudge`: for a spec refused only by `MapEntityHitsBoundary`, it moves the entity along that face's normal, away from the face toward the box's centre, by the reported depth plus `PositionEpsilon`, then re-anchors it to the footprint cell holding the moved pivot. It repeats this for at most one move per axis (a corner takes two) and keeps the first spec `FindEntityConflicts` accepts; it gives up on any other code, a second hit on a moved axis, or after the last move. The editor gains an internal `FindBoundaryHit` for it.
- Editor users place pictures by `Position` directly; the editor needs no new API. A public snapping query can come later if the editor app wants one.

**What stays separate.** Anchors and chunk ownership, mounts, slots and reservations, crossings, boundary volumes and openings belong to the grid; `SupportFrame`, compartments and headroom belong to stacking. The two share the contact maths, the flat overlap test and the placeholder's spot sampling with overhang (from `TryPlaceOnSurface`). Treating the floor as a support of carried entities would merge more, at the cost of a large refactor for little gain.

**Placeholder.**
- Its wall items and the furniture placed against walls become `Exact`. A wall face may get up to `MaxPicturesPerFace` (3) small pictures, placed at random spots on the face through the contact rule: a placed picture tries for up to 2 more on its face, each with chance `PictureGroupChance` (0.5); a group counts as one wall item. *Since C7 only pictures get random spots; lamps, paintings and clocks hang in the middle of their face again.*
- One of its four walls, picked by a seeded draw, is an outer wall `ThickWallThickness` (0.5 m) thick; the other three stay at `WallThickness` (0.15 m). Floor furniture by the thick wall is nudged into the next cell, so the app shows the nudge. Doors and windows in that wall work as before.
- Stairs by a thicker wall shift off it, as the ladder does, at full width (user decision): the placeholder realizer moves the piece by half of the thickest movement-blocking boundary on that long side of the box, so the steps start at the wall's surface and reach as far past the box's other side. With such walls on both sides, a full-width piece can't clear both, so it sits midway between their surfaces. *Superseded by M1 (Custom feature dimensions): the placeholder's stairs are as wide as the walls leave of their cells;*

## Drawn boxes: shift, clip and spill

**The problem.** Every rule runs on an entity's logical box and cells. The shift off boundaries (B1's `EntityDrawOffset`, the stairs' shift of G1) is applied afterwards, when the piece is drawn, and is checked against nothing but boundaries. So after G1:
- stairs pushed off the thick wall are drawn into furniture in the next column (`StairsShiftedOffAThickWall_ClipIntoFurnitureBesideThem_WhichStaysAsPlaced`);
- a 1 m wardrobe in a thick-wall corner is drawn into the bookcase in the next cell (`WardrobeInAThickWallCorner_IsDrawnIntoTheBookcaseInTheNextCell`);
- nothing handles tight spots: 1 m stairs in a 1 m corridor between 0.1 m walls (0.9 m free) are drawn into both walls, with no limit.

Both tests pin today's behaviour; C1 turns them into refusals.

**Outer and inner** (user proposal). Everything that is drawn has two boxes:
- the **outer** box is what is drawn, and what is shifted off level geometry;
- the **inner** box says how far it may clip into level geometry when shifting isn't enough. Most things have inner = outer; stairs are clippable to some degree, so they fit a 1 m corridor.

Clipping into level geometry (walls, slabs) is acceptable. Clipping into other drawn things, or through a wall so it shows on the far side, never is. When even the inner box can't fit, the thing is refused.

**Data.**
- `LilEntityType` gains `InnerMin`, `InnerMax` (`Vector3`, local frame, metres; one `InnerBox` since 2026-12-27). In `LilEntityTypeSpec` they are nullable; omitted means equal to the box, so nothing clips unless a type opts in. The type always stores both: a spec without them stores the box itself. `MapEntityTypeBoxInvalid` gains: finite, min ≤ max, inside the outer box; entry 0 all zero.
- `LilFeature` gains the same two fields (user decision: more kinds of feature will come), relative to the box's minimum corner in world axes, since a feature's box is axis-aligned and unrotated. So a builder sets them per `Direction` (across a flight heading N is along X, heading E along Y). Its outer box is its box (until M1, which gives it one of its own). Nullable in `LilFeatureSpec`, omitted meaning the whole box. Extents on axes a kind doesn't fit are ignored. A new `MapFeatureInnerInvalid`: non-finite, min > max, or outside `[0, box size]`.
- Both are carried by the binary format and `WorldCopy`.

**Where a thing is drawn: `DrawnFit`** (internal, shared by the editor, the validator and the realizer; it replaces `EntityDrawOffset`'s touching rule).
- **What it fits:** every `Body` entity on the grid that is not a `Reserve`, and stairs. Everything else keeps today's offset:
  - a non-body entity (a carpet, a flat picture) moves only off its mount, so it may still tuck under a wall: a 1×1 carpet in a corridor cell between walls stays allowed. *Superseded by C4: surface items are fitted too;*
  - a carried entity takes its root's shift and has no fit of its own (it is checked, below);
  - a reservation is never drawn.
- **Limits.** Per axis, on the outer and inner world axis-aligned boxes (exact at quarter turns, larger otherwise, so a turned entity is judged conservatively), given the logical footprint and the boundaries. For each side of the footprint:
  - **a movement-blocking face in that side's layer:** the hard limit is the plane (the outer box may not cross it, so nothing pokes through to the far side, and a clip is at most half a wall); the soft limit is the plane moved inward by half the thickest such boundary. A side walled only in part counts as walled;
  - **otherwise, a neighbour cell beyond that side that can't be used** (solid, unowned or outside the limits): both limits are the plane, as headroom counts such a cell as a ceiling. So the box is clipped or refused, never spilled into it;
  - **otherwise:** the hard limit is one cell further (a boundary is under 1 m thick, so a shift is under half a cell); the soft limit is that plane's wall surface if it blocks, else the hard limit.
- **On each free axis:**
  - **the outer box fits between the soft limits:** it moves the minimal distance into them, touching a plane or not (user decision: minimal shift);
  - **it doesn't:** it is centred between the soft limits, then clamped so the outer box stays within the hard limits and the inner box within the soft limits. So a side that can't take clipping (no wall, or a thin one) pushes it toward the side that can;
  - **no position is feasible:** refused.
- **On a mounted entity's mount axis** the position is fixed, flush on its mount's surface (half the thickest boundary of the mount layer off the plane, as now), and only checked against the other side: the outer box within its hard limit, the inner box within its soft limit. There is no centring: a picture deeper than the corridor is refused, and a wardrobe taller than a low storey fits only if its inner box allows the clip into the ceiling.
- Touching a limit is allowed within `MapTolerances.PositionEpsilon`, so a box exactly at a hard limit fits.

**Checked on the drawn box.** The fit reads only the footprint's sides, but the drawn box may reach cells the footprint doesn't: a partition that starts in the next column (a T-junction), or a wall that stands only beside the spill. So after the fit, B1's test stays as a final check over the drawn cells (footprint and spill) grown by one cell: the outer box crosses no movement-blocking plane, and the inner box reaches into no boundary volume. A carried entity gets the same check on its box drawn with its root's shift: a book overhanging a table's wall-side edge, or a pile reaching a low slab, is refused.
- `MapEntityHitsBoundary` covers both: no feasible position on some axis (subject: the face of the limiting side; the minimum side first when both limit), or the final check fails (subject: the first face hit, in B1's order).
- A drawn box may leave its own cells (user decision). The **spill cells**, those it covers outside its footprint, are held to the cell rules as the footprint is:
  - in limits, owned, not solid, else `MapEntityFootprintInvalid` (rare, since the fit doesn't spill into an unusable cell);
  - the opening rule: a face of a spill cell that has an opening and whose wall surface the drawn box comes within `WallContactDistance` of gives `MapEntityBlocksOpening`, as a claimed face does. A wardrobe shifted in front of a doorway in the next cell would clip the door piece;
  - mount contact (`MapEntityMountContactLow`) is measured on the drawn box over the footprint and spill: a bed shifted over a hole, or a picture slid along its wall over a window, is refused. So what is checked is what is drawn.
- **Broken maps.** Geometry written after placement (a thicker wall) can leave an entity with no feasible fit; the validator reports it. The realizer then draws it centred and clamped to the hard limits, and doesn't throw. Such an entity takes no part in drawn-overlap tests, as one with `MapEntitySupportInvalid` claims nothing.
- **Headroom:** `FindSurfaceHeadroom` measures from the surface as drawn with `DrawnFit`'s shift instead of `EntityDrawOffset`. It ignores inner boxes (conservative).
- **Realization:** `DrawnFit` reads the cells beside the footprint and the faces on their far sides, so the realizer's dirty rule is the footprint or feature box grown by one cell towards minus and two towards plus (`DrawnFit.DependencyCells`; a face belongs to the cell on its plus side).
- **Features:** the axes depend on the kind.
  - Stairs use the axis across their direction (their length and rise are fixed by the floors), with the feature's inner box on that axis. When nothing fits: a new `MapFeatureTooNarrow`, from `AddFeature` and the validator. Walls written after the feature aren't refused (as for `MapFeatureRiseUnfit`); the validator reports them.
  - **A feature's drawn box**, used by the overlap tests: for stairs, their box moved across their direction by their fit (the steps lie within it lengthwise and in height, whatever the floors, so a missing floor doesn't stop `AddFeature` from testing it); for any other kind, its box.
  - The fit reads only boundaries and cells, never other features or entities, so adding a feature never moves another thing's drawn box.
  - The placeholder realizer reads `DrawnFit`, and its own side inset goes away.
  - Ladders keep their wall rule for now (M1 fits those with a size of their own). The far end of a `UTurn` or `Spiral` (a box longer than its run) isn't fitted until 05's F5 draws those shapes.

**Drawn overlap replaces the slot rule between drawn things.** Since a drawn box may leave its cells, cell slots no longer cover everything drawn. A per-cell rule beside a box test would be two rules for one question, so boxes decide (user decision), and `EnOccupancy.Exact` goes away: every type behaves as an `Exact` one did.
- **Entity against entity** (non-reservation grid entities, carried ones through their roots' shift): G1's exact test (`ExactRules`) on drawn boxes, for every pair:
  - two flat `Surface`-only items with the same mount on one grid plane: their rectangles in the plane, whatever their drawn heights (2026-12-22: before, only items drawn at the same height were compared);
  - otherwise the separating-axis test (`StackingRules.BoxesOverlap`), each body's drawn box first grown toward every movement-blocking face whose wall surface (its soft limit) it comes within `WallContactDistance` of: up to that surface and `WallContactDistance` into the wall, but not past its plane, so bodies on both sides of a thin wall don't meet. So nothing hides behind a wardrobe near a wall, not even a flat picture flush on the surface (grown to the plane, as in G1, the drawn wardrobe would only touch it);
  - **flat under body:** a flat `Surface`-only item under a body mounted on the same plane is allowed, on any plane: a lamp on a carpet, a chair over a stain, a flat picture behind a wall cabinet, a decal above a ceiling lamp. This keeps the slot rule's meaning (D10's trade-off): a body never claims the face of its own mount, so the two shared no slot. A body that isn't mounted on that plane gets no allowance: a wardrobe standing near a wall still hides nothing, by the grown box. An item with depth is a box like any other;
  - touching is allowed; pairs on one root keep their stacking tests.
  Code `MapEntityOverlap` (subjects: the entity, the other, the cell holding the overlap's centre). The validator reports each pair once, at the later id, with the subjects the editor gives when it adds that entity.
- **What slots still do.** `SlotOccupancy` stays, without the exact group:
  - **lookup:** the candidates for a box test are the holders of slots in the drawn cells grown by one cell. A large entity (a 2 × 3 table) holds slots in every footprint cell, so any of its cells within reach finds it.
    - **One cell is enough:** a shift is at most half a boundary's thickness, under 0.5 m since boundaries are under 1 m thick (`MapRules.IsValidBoundaryThickness`), so two drawn boxes that overlap have footprints less than a cell apart. If that limit ever reaches 1 m, the growth must widen with it.
    - **Several holders per slot:** the index no longer keeps one non-reservation holder per slot; any number may hold one. Candidates are collected over all seven slots of the grown cells, without duplicates, in id order.
    - **Carried entities through their root:** a carried entity claims no slot in its root's footprint, so a book overhanging a table's edge but still above its cells is not in the index there. When a root is a candidate, every entity on its chains is one too.
    - **Off-quarter rotations:** a turned entity's footprint (its axis-aligned box) only adds candidates; the box test decides, so the per-cell rule's false conflicts go away, except against reservations, which stay per cell;
  - **reservations:** a reservation still conflicts per slot with any entity claiming a slot in its cells, as now;
  - **walking paths:** `PathKeeper`'s `IsVolumeHeld` stays a cell question (a body stands in the cell);
  - **openings:** `MapEntityBlocksOpening` still reads the faces an entity claims, plus the faces of its spill cells (above).
- **Consequences:** two small items may share a cell (a chair and a lamp); spacing, where wanted, is a builder's choice. Nothing stands under a table, since its outer box is its whole volume (as with slots). `MapRules.IsValidOccupancy` loses the `Exact` check; bit 4 of `EnOccupancy` becomes undefined.
- **entity against feature:** an entity whose footprint (a carried one: its root's) meets the feature's box keeps today's rule: it may stand in a feature cell (a separate gap). Any other entity, carried ones included, is refused when its drawn box overlaps the feature's drawn piece, wherever the overlap lies: the steps shifted into its column, or its own spill into the stairs column. A new `MapEntityHitsFeature` (subjects: the entity, the feature). `AddFeature` refuses a feature whose drawn piece overlaps such a live entity;
- **feature against feature** (user decision: in C1, not left to 05): two live features are refused when their drawn boxes overlap; touching is allowed. Feature boxes never share a cell (`AddFeature` takes only empty cells), so only a shifted piece can do this: stairs pushed off a thick wall into a ladder's column, or into a second flight beside them.
  - A new `MapFeatureHitsFeature` (subjects: the feature, the other).
  - `AddFeature` throws `InvalidOperationException` (as for its other map-state refusals) when the new feature's drawn box overlaps a live feature's, either way round: the new stairs shift into an existing ladder, or existing stairs already reach into the new box.
  - Walls written later that shift stairs into a neighbour aren't refused; the validator reports them, each pair once, at the later id.
  - The placeholder never puts two features in one room, so it is unchanged;
- **reservations take no part.** They keep their cell meaning, so `PathKeeper` and the clearances are unchanged. A spill claims no slot, so it may narrow a reserved cell (a path, a door clearance, a landing) by at most half a wall, and `IsVolumeHeld` doesn't see it when a later path is routed. The doorway itself stays clear: a spill within `WallContactDistance` of the doorway's wall is refused by the opening rule. *Superseded by C2 (Reservations against drawn boxes): a spill may reach into a reservation's cell, but not into its box;*

  ![A wardrobe in a corner pushed off a wall into a door clearance's cell: off a 0.6 m wall it is refused, 0.2 m off the doorway wall (its spill enters the clearance's box) or flush with it (it blocks the doorway); off a 0.15 m wall its spill stays within the clearance's inset and is allowed](img/door-clearance-spill.svg)
- **order** in `FindEntityConflicts`: after `MapEntityMountContactLow`, one `MapEntityOverlap` per conflicting entity in id order (a reservation by slot, anything else by box), then `MapEntityHitsFeature` in feature id order. The validator mirrors it. `AddFeature` checks its fit (`MapFeatureTooNarrow`), then `MapFeatureHitsFeature`, then the live entities its drawn box hits.
- **Speed:** each `FindEntityConflicts` now fits every candidate. Measure with the seed sweep before caching anything; a cache per entity would need invalidating on every face write in its grown footprint.

**Placeholder.**
- Its stairs get an inner box 0.5 m wide across (centred, full length and height), set on X or Y by their direction: 1 m less the thick wall's 0.5 m. The top layer of their box (the hole in the roof) has unowned cells beside it, so there they can't shift off a wall and must clip into it; this width fits between any two of the room's walls. *Superseded by M1: the stairs are narrowed instead and have no inner box of their own.*
- Its items keep inner = outer and lose `Exact`. Pictures group as before, now by the box rule alone; different wall items (a wall lamp and a picture) may now share a face. Floor items are centred in their cells, so two of them in one cell still overlap: in practice one floor item per cell, as now.
- `PlacementNudge` and the editor's internal `FindBoundaryHit` are removed: the shift does what the nudge did, and moving the logical box can't change the limits of its sides. Furniture by the thick wall stays in its cells and is drawn into the next one.
- A spot refused by a drawn overlap is tried elsewhere, as any refusal.

## Reservations against drawn boxes

**The problem** (found by the user after C1). C1 lets a spill reach into a reserved cell by up to half a wall, and that is enough to close a doorway:
- a corridor 3 cells wide with a doorway in its middle column and 0.9 m thick side walls;
- a 1 m wardrobe in each of the other two columns, 0.2 m off the doorway's wall, is pushed 0.45 m toward the middle;
- together they leave 0.1 m of the door clearance (x 1.15..1.85) free.

C1's spill-opening rule refuses only a spill within `WallContactDistance` of the doorway's wall, so the flush case is caught and this one isn't. A walking path or a stairs landing can be closed the same way, and stairs pushed off a thick wall spill into reserved cells too.

**The rule: a spill may not enter a reservation's box** (user decision: box test, spill only). A live non-reservation participant (C1's: `Body` or `Surface`, a feasible fit; carried entities with their root's shift) conflicts with a reservation when, for some **spill cell** (a drawn cell outside its own footprint) that the reservation's footprint also covers, its drawn axis-aligned box clipped to that cell overlaps the reservation's world box by more than `PositionEpsilon` on every axis.
- **Within its own cells** the slot rule stays the only rule, so C1's cases keep their meaning: a picture inside a wall-mounted keep-clear volume, or a carpet in a door clearance cell, is still allowed.
- **The inset is the tolerance.** Reservations aren't shifted, so their box is their logical box. The placeholder's clearances and paths are inset 0.15 m, so a 0.075 m spill off a 0.15 m wall passes and a 0.25 m spill off the 0.5 m wall is refused. A builder that wants no spill at all uses a full-cell reservation.
- **A flat reservation** (`Surface` only, e.g. `reserve.wall.bare`) has no volume. For it the test mirrors the spill-opening rule: the clipped box overlaps its rectangle in its plane by more than `PositionEpsilon` and comes within `WallContactDistance` of its plane.
- **Turned entities** are judged by their axis-aligned box (conservative, as for spill cells).
- **Reservations against each other:** never a conflict, as now.

**Features.** A live feature's drawn box, outside the cells of its own box, is tested against reservations the same way, per cell (user decision: features count too).
- Code `MapEntityHitsFeature` (subjects: the reservation, the feature).
- `AddFeature` refuses a feature whose drawn box hits a live reservation (`InvalidOperationException`, as for entities).
- A reservation whose footprint meets the feature's box (the stairs' own clearance over their cells and landing) is tested only outside that box, so the stairs never hit their own clearance.

**Issue and order.**
- `MapEntityOverlap` (subjects: the entity, the other, the cell). The cell is the first shared slot's cell when a slot is shared, else the first spill cell where they meet, in (Z, Y, X) order. One issue per pair.
- In `FindEntityConflicts` the order is unchanged: one `MapEntityOverlap` per conflicting entity in id order, then `MapEntityHitsFeature` in feature id order. The validator mirrors it, each pair once, at the later id.

**Lookup.**
- **A non-reservation claimant** looks up the reservation holders of its spill cells, all seven slots: `SlotOccupancy` gains `FindReservationHolders(spaceId, cells)`, ascending ids. A reservation's box lies in its cells, so no growth is needed.
- **A reservation claimant** looks up the non-reservation holders of its cells grown by one cell (`FindCandidates`), plus everything carried on a candidate root (as in C1), and the features in its cells grown by one cell (`FeatureFitRules.FeaturesIn`). A spill reaches at most one cell, so one cell of growth is enough.

**Walking paths.** `PathKeeper`'s walkable test (`Walker.IsWalkable`) also requires that no drawn box, of an entity or a feature, spills into the cell's path box (the cell inset by `PathKeeper.Inset`, from the inset above the floor up). It goes through a new internal editor query shared with the spill test, so routing and `TryReserve` (which calls `FindEntityConflicts`) agree, and paths go around spills instead of failing to join.

**Placeholder.**
- Reservations (door clearances, the climb's, paths) come before furniture, so furniture that would spill more than 0.15 m into them is refused and tried elsewhere. Fewer pieces may stand by the thick wall; the seed sweep shows how many.
- Stairs are added before the reservations. Off the 0.5 m wall they are pushed 0.25 m into the room's row beside them, past a path's inset, so paths route around that row. *Superseded by M1: narrowed stairs stay in their cells, so the row is free.*
- **The general guarantee is the editor's, not a builder's layout:** whatever the builder, a reservation that a spill would enter is refused (`FindEntityConflicts` reports it, `AddEntity` throws), and a feature drawn into a live reservation is refused by `AddFeature`. A builder must handle that refusal: pick another spot, or reserve first and place the stairs where they fit.
- The placeholder's own layout happens never to put a door clearance, landing or approach in the stairs' spill row (its rooms are at least 4 cells across and the stairs keep a corner column free at each end), so it adds no stairs-spot rule for now. This is a fact about the placeholder only. `Reserve`'s `InvalidOperationException` stays as its invariant, and a test pins that no placeholder reservation is drawn into. A builder whose layouts can make the clash happen needs its own spot rule, or a check before it adds the stairs.

**Consequences.**
- A spill no longer narrows a reserved cell beyond its inset; reservations still don't box-test each other.
- The placeholder's thin walls change nothing (0.075 m < 0.15 m); only its thick wall does.
- No door swing data (user decision): which way a leaf opens isn't stored anywhere, and isn't needed while the reservation keeps the space clear. It can come with real doors in their frames.

## Trying a feature without exceptions

**The problem** (found after C2). A builder can ask the editor whether an entity fits (`FindEntityConflicts`) and gets issues back, but for a feature the only way is to call `AddFeature` and catch `InvalidOperationException`, which is exceptions as control flow (forbidden by the project rules). C1 and C2 made that worse: a staircase may now be refused because, as drawn, it doesn't fit between its walls, overlaps another feature or an entity, or spills into a reservation. Those depend on the map around the spot, so a builder can't know in advance. The placeholder gets away with it only because its own layouts never make the clash; every other builder (and the editor app, which wants to show why a spot is refused) needs the check.

**The query:** `LevelMapEditor.FindFeatureConflicts(LilFeatureSpec spec)` returns `IReadOnlyList<LilIssue>`, the reasons `AddFeature` would refuse a spec with valid input, without changing the map. It mirrors `FindEntityConflicts`:
- **Input** is checked exactly as by `AddFeature`: `ArgumentNullException` for a null spec, `ArgumentException` for an unknown or removed space or passage, a bad box, kind, mount, direction, shape or inner box. Bad input is a caller's bug, not a spot to try.
- **An empty list** means `AddFeature` would succeed; a non-empty one means it would throw `InvalidOperationException`. `AddFeature` is rewritten on top of it: it collects the issues and throws with their messages joined, as `AddEntity` does. So the two can never disagree.
- **Issues use the validator's codes**, so the editor app shows the same thing in both places. The proposed feature has no id, so it is never a subject.

**Codes and order** (deterministic, one list):
1. `MapFeatureBoxNotFilled`: a cell of the box isn't empty (it would not become the feature's); the first such cell in (Z, Y, X) order (subject: the cell).
2. `MapFeatureInnerFaceNotEmpty`: an opening has a face inside the box; the first such face (subjects: the opening, the face).
3. `MapFeatureMountUnsupported`: a mounted ladder or rope has no support; the first unsupported cell of the mounted layer (subject: the cell).
4. `MapFeatureTooNarrow`: the drawn fit is infeasible (subject: the limiting face). Without a feasible fit there is no drawn box, so the list ends here.
5. `MapFeatureHitsFeature`: one per live feature its drawn box overlaps, in ascending id order (subject: that feature).
6. `MapEntityHitsFeature`: one per live entity, in ascending id order (subject: that entity): a non-reservation entity whose drawn box it overlaps (C1's rule, the entity's root's footprint missing its box), or a reservation whose box its spill enters (C2's rule). Both say "this entity and the feature collide", so one code and one id-ordered list.

Steps 1–3 are independent, so each is reported when it applies (one issue each, first problem, as the entity placement codes are). The fit (4–6) is computed even when 1–3 report something, since it reads only faces outside the box; a caller sees every reason at once.

**Not checked**, as now: the rise between floors (`MapFeatureRiseUnfit`), since floors may be written later (the validator reports it), and walls written after the feature.

**Placeholder:** `StairsSpots` and `LadderSpots` keep only spots whose spec has no conflicts, so a refused spot is skipped instead of thrown. In today's layouts no spot is refused, so the draw and the generated worlds don't change (the sweep confirms it); the rule is there for robustness, not because the placeholder needs it.

**Consequences:**
- No builder needs a layout argument to add a feature safely: it asks first, as for entities.
- `AddFeature`'s `InvalidOperationException` message now lists every reason, not only the first; its documented conditions are unchanged.
- Small public API addition (one method); no data or format change.

## Surface items clear of walls

**The problem** (user report, seed 31958). A small picture in a corner was drawn 0.064 m into the window on the wall beside it. C1 fitted only bodies; an entity with only `Surface` moved off its own mount and nothing else, so that carpets may tuck under walls. The editor, the validator and the realizer share that rule, so nothing was reported. Windows were only where it showed most: beside a plain wall a picture looked cut off. Every carpet along a wall reached under it, by 0.25 m at the thick wall.

**The rule** (user decision). A mounted `Surface` entity is fitted as a body is, on walls, floors and ceilings (`DrawnFit.IsFitted`):
- **with room** it moves the smallest distance that clears the walls and slabs beside it;
- **without room** it is centred between them and clips as far as its type's inner box allows;
- **past that** it is refused: `MapEntityHitsBoundary`, from the editor and the validator.

Reservations are still never moved, and types that claim nothing only move off their mount. A wall with an opening counts as a wall, so a picture also stays clear of windows and doorways beside it. Overlap, mount contact, spill cells and reservations were already judged on the drawn box, so a picture moved onto its neighbour is refused and a builder tries another spot. A carpet under furniture stays allowed, since that rule compares planes.

**Carpets may clip** (user decision). The placeholder's 2 × 2 m carpet has an inner box 0.25 m smaller on each side (`PlaceholderFurnishing.CarpetClip`, half the thickest wall; `ItemDef.SideClip`). An inner box doesn't stop the move: with room, the carpet is drawn whole, off the wall. Placeholder rooms are at least 4 cells wide, so there it always moves; the clip is for narrower rooms.

**For builders:**
- a carpet or decal without an inner box is refused where it has no room, such as a 1 × 1 m rug in a 1 m corridor, so such types should set one;
- 1 × 1 m carpets laid edge to edge along a wall push into each other and are refused: a floor covered that way should be a floor finish.

### Frames that stand out of the wall

**The problem** (user report, seed 31958, after C4). The corner picture ended exactly at the wall's surface, but the editor app draws frames 0.02 m proud of it, so the picture still overlapped the window's frame. The library didn't know of those 0.02 m: the width of a frame's bars comes from the map (the opening's inset less its trim), its depth came from the wall's thickness and a constant of the app.

**The data** (user decision: the library stores it). `LilOpening.FrameProtrusion` (and its spec): how far the frame stands out of the wall's surface, the same on both sides, in metres. 0, the default, means flush or no frame. It must be below 0.5 m: half a wall is thinner than that, so a frame never reaches past the cell beside it. The editor refuses anything else; the validator reports `MapOpeningFrameInvalid`, or `MapFloatNotFinite`. The placeholder's doors and windows use 0.02 m (`PlaceholderRoom.FrameProtrusion`), its roof hole 0.

**The rule.** A face with an opening reaches as far as its wall's surface plus the frame (`DrawnFit.HalfDepth`). That is the soft limit of every side, so pictures, carpets, furniture, stairs and sized ladders all end at the frame, and it is the volume that spilled and carried things are checked against. The whole side counts, as it does for thickness, not only the frame's bars.
- **Own mount:** a thing is still drawn flush on its mount's wall or floor, not on a frame there. An entity that reaches over an opening in its own mount whose frame stands out doesn't fit, such as a crate a little over a framed hatch. A ladder isn't refused for a frame behind it, since the gap behind it is part of its depth.
- **Behind furniture:** a body kept off the wall by a frame still counts up to the bare wall, so no picture hides in the gap.
- **Carpets:** a fit reads only the sides of a thing's own cells. A carpet pushed off one wall into the next cell may meet a door there; its edge could then lie under that frame. *Refused since C6*, as a body there always was.

**For builders:** add the openings before the stairs beside them, since `FeatureSizing.StairsBetweenWalls` sees only frames already in the map. The placeholder puts no window beside its stairs.

### Position tolerance of 1 mm

**The problem** (user report, after C5). `MapTolerances.PositionEpsilon` was 0.01 m. It was chosen for anchors and mount planes, where 1 cm doesn't matter, and later reused for overlaps between drawn boxes, where 1 cm is visible: a picture could reach 9 mm over the edge of a window in its own wall.

**The change** (user decision):
- `PositionEpsilon` is 0.001 m. It only has to absorb float rounding: neighbouring floats just below `MaxCoordinate` (8 km) are about 0.5 mm apart, and less than 0.02 mm within 250 m of the origin. It can't go much lower without a smaller coordinate limit.
- `MapTolerances.FlatThickness` is new, 0.01 m. The old constant also decided which surface items count as flat, so that things may stand on them, and the placeholder's carpet is exactly 10 mm thick. The limit is compared with `PositionEpsilon` as slack, since a thickness computed from two rounded coordinates may come out slightly larger.

**What else it changes.** A carpet is now thicker than the tolerance, so it counts where it is pushed out of its own cells: into a doorway's frame or a reservation beside them it is refused, instead of passing unnoticed.

### Placeholder wall items in the middle of their face

**The problem** (user report: a wall lamp right beside a door). Since G1 the placeholder hung every wall item at a random spot along its wall face, past its edge too. Random spots are only needed where several items share a face, which is the pictures' case.

**The rule** (user decision). Wall lamps, paintings and wall clocks hang in the middle of their face. Beside a thicker wall, `DrawnFit` still moves a painting off it. Small pictures keep their random spots (`ItemDef.SlidesAlongWall`), and may reach past their cell's edge by up to 20%, but not where the next cell has a door or window. That needs no code in the builder: such a picture also claims the next cell's face, and a claimed face with an opening is refused (`MapEntityBlocksOpening`), so the builder tries another spot.

---
## Opening trims and strip fillers

**Trims and insets (O1, built).** Boundaries are panels centred on their plane (`NotchFillers`' model), so a wall or slab perpendicular to an opening at one of its rect's edges reaches half its thickness into the rect. Before O1 the opening's piece covered the whole rect, so part of a corner window sat inside the thick wall.
- **Trim** (`OpeningTrims`, `Internal/Generator/Map/`): at each edge of the rect, half the thickest face on the plane through that edge, over the rect's rows (U ends) or columns (V ends), in the cell layers on both sides of the opening's plane. Every boundary with thickness counts, thin walls included (user decision).
- **Piece:** the rect less its trims; its pivot moves in by the min trims. A doorway's bottom is never trimmed, since its threshold handles the floor (user decision). The piece depends on the cells owning the faces read (`OpeningTrims.DependencyCells`), so a wall or slab edited beside an opening redoes it.
- **Inset** stays the clear area measured from the rect, so it must reach past the trim. The placeholder builder insets windows by trim + `WindowInset` and doors by trim + `DoorInset` at the sides and top (bottom: `DoorThreshold`, which already included the slab). The validator warns `MapOpeningInsetCovered` when a margin is below its edge's trim; holes (no frame) and a doorway's bottom are skipped.
- **Editor app:** `OpeningPieceReader` draws the piece's size, each frame band being the inset less that edge's trim, clamped at 0.

![A normal window (trims 0, inset 0.05 all round, clear 0.90 m) beside a corner window by the 0.5 m wall (trim 0.25, piece 0.75 m, inset.MinU 0.30, frame 0.05, clear 0.65 m), in elevation and plan; the plan shows the 0.25 × 0.075 m strip filler outside the corner, where the trimmed piece no longer reaches and the thick wall doesn't cover](img/opening-trims.svg)

**The recess (found after O1).** The trim is the maximum over both sides of the plane, but a perpendicular panel often covers only one side: at an L corner the thick wall runs inside the room only. `NotchFillers` counts the opening's own face as a panel covering |N| ≤ h (h = half the opening's boundary thickness), so it makes no filler there either. Outside a corner window by the thick wall, a strip 0.25 × 0.075 m stays empty for the window's full height, and the same happens at a V end trimmed against a slab on one side only.

**Strip fillers (O2, built).** Separate filler boxes close it; the neighbouring notch filler isn't grown, so no two boxes share a face region that could z-fight (user decision). For a live opening other than a hole:
- **The ring** is the rect less the piece. Each side of the plane is handled on its own: side A spans N ∈ [P − h, P], side B N ∈ [P, P + h].
- **Covered parts:** in that side's cell layer, at a U end, each V row's face on the plane ⊥U at that end covers U within its half-thickness of the end over that row; at a V end, each U column's face on the plane ⊥V likewise. A face covers when it has a boundary of thickness above 0 and either carries no opening or carries an opening with a lower id that isn't a hole.
- **Boxes:** U and V are broken at the rect, the piece, every covering bound and every integer row and column; each grid cell is open or not, with the finish of the opening's own face under it on that side; open cells merge greedily, U first, then V. Each box spans its side's N range and takes that finish on all three axes (`debug.geo.filler`).
- **Pieces:** source `Opening` with the opening's id, so they are redone and removed with the opening (same dependency box); appended right after the opening's own piece. The editor app picks fillers by key and needs no change.

**Why nothing overlaps:** the ring lies outside the piece; covering panels are cut out of it; notch fillers beside an opening face stay at |N| ≥ h (`EdgeArms.Uncovered` and the vertex octants count the opening face as covering); the two sides are disjoint. Where two openings meet at a corner (windows on both walls), each trims the other by its frame and both strips claim the same corner square: the lower id fills it, since the higher one counts the lower one's face as covering and the lower one doesn't count the higher's.

**`OpeningTrims` fix:** a perpendicular face cut by a hole no longer counts towards a trim, since a hole draws nothing there. The builder's insets and the warning follow.

**Holes in notch fillers (O4, built).** `NotchFillers` counted hole faces as panels, so a hole could leave a notch gap of its own: beside a wall, the wall's foot over a floor hole stayed cut short. A hole draws nothing, so its faces now count as missing (`Arm.At` gives them no thickness), as in `OpeningTrims` and `OpeningFillers`. Other openings' faces stay panels, their frames being as deep as their walls. Staleness needs nothing new: adding or removing a hole stamps its faces.

![Isometric cut through a hole beside a 0.5 m wall, in a 0.4 m floor and in a 0.4 m ceiling: before O4 a 0.25 × 0.20 m gap stays open under the wall's foot or above its top, since the hole's face counted as a slab panel; after O4 a notch filler closes it, flush with the slab](img/hole-notch-fillers.svg)

**Missing blocks (O5, built).** A wall under a platform's edge ends at the platform's centre plane. Beside a slab face, a notch filler carries the outer half of the wall's top up to the slab's top, so the rim is level. Where a block of the platform is missing, no slab touches the wall's top, the edge has no core, and before O5 nothing was filled: the top stayed half a slab lower than beside it, over the wall's full thickness.

![Before O5, a 3 × 3 platform on walls: with all nine blocks the rim is level; with a corner or a side block missing, the wall's top along that block is a notch 0.5 m wide and 0.2 m deep](img/platform-missing-block-notch.svg)

Checked against `NotchFillers` before O5: a missing face and a hole gave the same result, and so did the mirror case, a wall standing on the platform's edge (its foot stayed half a slab too high). Walls that follow the reduced outline have no notch. Until O4 a hole still raised the outer half, so O4 made this case worse for holes.

- **Why not follow the wall.** "Raise a low top within N metres of a raised one" needs no new idea, but it can't tell a missing block from a wall that merely leaves the platform. A yard wall joining the corner makes the low run any length, so either the single missing block isn't filled or the yard wall is raised too. A cap that cuts a run in the middle only moves the step. So the rule looks at the **missing area**, not at the wall.
- **Positions.** On one Z plane, a position is a 1×1 face address. It is *slab* when its face is a panel, else *missing* (cleared, never set, or cut by a hole). Each side of a missing position is **slab** (the position across is slab, whether or not a wall runs between), else **wall** (a wall panel stands on or hangs under that side), else **open**.
- **Single missing block (user decision: always filled).** A missing position with at least one slab side, and either
  - no open side; or
  - exactly one open side, the position across it having no slab side, and either two or more slab sides, or nothing at all (no slab, no wall) round the position across.
- **Pocket (larger gaps; user decision: up to 4 blocks, at least half enclosed by slab).** Missing positions connected across open sides. A position across an open side joins when it has a slab or wall side of its own; otherwise that side is a leak. A pocket is filled when it has at most `MissingBlocks.MaxPocketBlocks` (4) positions, no leak, and slab on at least half of its sides. The search stops at the limit, so its cost and reach are bounded.
- **All or nothing.** A pocket is filled along all its walls or not at all, so the rule never makes a new step inside a gap. A single block's fill ends where the block ends: a wall that runs on past it keeps its own height, as beside a whole platform.
- **What is filled.** A filled position counts as a **virtual slab** (a stand-in): it lends its half-thickness to the cores of the horizontal edges round it and of their vertices, but covers nothing. Where a wall has a gap on both sides, the thicker of the two counts, as between two slabs. The existing edge and vertex rules then give the boxes, with the corner squares, the cuts past perpendicular panels and no overlaps: over a low top, the wall's full thickness from the plane to the slab's top. A side without a wall has no core, so the gap itself stays open. The fill stays within the wall's footprint, so it takes nothing more from the gap's clear width.
- **Height and finish (user decision).** The thinnest slab on the gap's slab sides, so the fill never stands above both its neighbours. Its finish is that slab's, on the filled side (the notch rule: walls never look taller); of equally thin slabs, the one at the lowest (X, then Y) position.
- **Both ways.** The virtual slab has both halves, so a wall hanging under the plane is filled up and a wall standing on it is filled down. A wall passing through the plane is already covered, except where its two parts differ in thickness; there it gets the same step as beside a slab.
- **Holes count like missing blocks (user decision)**, as everywhere since O4.
- **Searched only where it can matter:** at a horizontal edge with no slab on either side, whose wall parts above and below the plane differ in thickness (a free top or foot, or a step). Equal parts leave nothing uncovered, and a slab beside the edge borders the gap itself, so the thinnest one can't be thicker. Room walls at mid-height and outer walls on a floor cost nothing more.
- **Staleness.** A search reads at most `MissingBlocks.Reach` (4) cells away. Fillers whose computation searched carry a source box grown by that much in X and Y, every other filler the same box as before, so ordinary edits redo no more than they did.

The rule was tried as a prototype on these plans:

![Sixteen plan views of platforms on walls with missing blocks, showing which low wall tops are raised when only single blocks are filled (A) and when pockets of up to four blocks are (B, built)](img/missing-block-cases.svg)

| Case | A: single only | B: pockets up to 4 (built) | Why |
| --- | --- | --- | --- |
| Corner block, side block, end of a 1-wide strip, walls all round | raised | raised | a closed single block |
| Corner block with a wall on one side only, also when that wall runs on | raised | raised | two slab sides, one open side leading out |
| Corner block with a yard wall joining the corner | the block's walls only | the same | the yard wall borders no gap |
| Two blocks, three side blocks, a 2 × 2 corner | low | raised | slab on at least half of the sides |
| A whole end row missing | low | low | 3 of 8 sides are slab: as likely a smaller platform beside a roofless strip |
| Walled yard with a little roof, long roofless corridor | low | low | too large, or mostly walls |
| A wall leaving the platform, for one block or more | low | low | nothing is missing there |
| End of a 1-wide strip with a wall on one long side only | low | low | the same faces as a wall running on one block past the platform |

The last row is the one exception to "a single missing block is always filled": the faces are the same as in the row above it, so no rule can tell the two apart. It stays low, since a wall leaving a platform is the likelier meaning.

**Other limits:**
- **Only the same plane counts.** A platform one storey up or down lends nothing.
- **Missing wall blocks** are O6's: rims, thresholds and wall ends beside them step back in the same way.
- **Nothing is validated.** Like every notch filler, a raised top is drawn only; an entity placed by hand close above a low top can clip it.

**Missing wall blocks (O6, built).** O5's fault exists on wall planes too. Where a wall block is open or cut by a hole, every slab or wall that ends on that wall's plane stopped at the wall's middle: the roof's rim above it, the floor's threshold below it, and the end of a wall or partition meeting it. Beside the gap they are carried to the wall's outer side.

![Twelve small houses with missing wall blocks, drawn from the library's own filler boxes, with what O6 adds in red: one block under the roof, a one-block passage, a passage at the house's corner, a two-block gate without and with a partition, an entrance under an upper storey, a whole side open (left as it is), an open corner and the corner of a canopy on single wall blocks (both without a post), and three cases where nothing is open](img/missing-wall-block-cases.svg)

| Case | Open before O6 | Now | Why |
| --- | --- | --- | --- |
| 1. One block under the roof | rim | filled | a bite out of the roof's edge |
| 2. Passage, one block wide | rim, threshold | filled | flush lintel, threshold as deep as the wall |
| 3. Passage at the house's corner | rim, threshold, the corner over its full height | filled | the most visible one: the corner of the house was gone |
| 4. Gate, two blocks wide | rim, threshold | filled (user decision) | still between two wall ends |
| 5. The same, a partition ends at it | also the partition's end | filled (user decision) | with case 4 |
| 6. Entrance under an upper storey | threshold only | filled | the wall above already fills the rim |
| 7. A whole side open | rims, the side walls' ends | left | no wall left on that side to be level with |
| 8. Open corner | rims round the corner | filled, without a post (user decision) | the rim goes on from wall to wall |
| 9. Canopy on single wall blocks | rims everywhere but over the blocks | only the corner between the blocks, without a post (user decision) | the rest is longer than the limit |
| 10. Passage, walls above and below | nothing | – | the walls fill both edges |
| 11. Floor and roof go on outside | nothing | – | no free rim |
| 12. Gap in a wall without slabs | nothing | – | no panel ends at the gap |

- **How often.** Only open faces and holes: a Doorway, Arch or Window counts as a panel, so its rims are flush already. No builder leaves wall blocks open or cuts holes in walls yet (user decision: build it all the same).
- **Why follow the rim.** O5's rule turned onto the wall plane misses cases 3 and 5, where less than half of the gap's sides are wall. O5 couldn't follow the wall, since a wall may run on for any length; a rim ends with its slab.
- **Rim.** A horizontal edge with a slab on exactly one side. *Walled* when a wall stands on it or hangs under it, else *free*. Holes count as missing, as everywhere since O4.
- **Run.** Free rim edges followed along the slab's outline, round corners too. At a vertex the run ends at a wall when the next rim edge is walled, or when a wall carrying the slab is in line with either rim edge there. The end is *straight* when that wall is in line with the run's last edge. A partition that only ends at the rim doesn't end the run, so a gap is never filled in parts. Where two slabs touch only at a corner the run has no end.
- **Filled** when a run has at most `GapFaces.MaxLength` (4, user decision; 3 at first) edges, ends at a wall on both sides, and has one straight end, or two when it turns a corner. The straight end tells case 2 from case 7. Asking for two round a corner leaves a balcony at a house's corner alone, which has no missing wall at all.

![Six isometric views of a house with a hole in its wall right under the roof. 4 blocks long, 1 or 2 high: a notch with the limit of 3, flush with 4. 3 blocks long: flush as before. 5 long: the rim stays at the wall's middle](img/rim-run-limit.svg)

- **A hole where two walls meet** (user decision). Two walls that meet at the corner of a hole in a slab, under it or on it, leave their post standing in the hole, so it isn't a rectangle. Each side of the hole that starts at that corner is filled, as deep as the wall in line with it, when it is at most 4 blocks long. Beside 0.5 m walls a 1×1 hole becomes 0.75 × 0.75 m, where filling all of its rim would leave 0.5 × 0.5 m. One side is enough to take in the post, so a hole 2×5 is filled along its short side only; with both sides longer than 4 the post stays. A side must turn inward at its other end too, so a roof's outline isn't filled this way.
- **Round a hole no wall is missing.** A run that turns and ends on both sides at a wall inside the slab, not on its outline, is therefore no gap. Before, a 1×1 hole against a wall, with other walls crossing at both its corners, was filled on its three free sides though no post stood in it.

![A 1 × 1 m roof hole against a wall with two walls crossing at its corners, at an angle and from above. Before: the run from corner to corner round the hole passed for a gap in a wall, and three sides were filled, leaving 0.5 × 0.5 m. Now: nothing is filled, leaving 0.75 × 1 m](img/roof-hole-against-wall.svg)

![A 1 × 1 m hole in a roof with two walls meeting under its corner, at an angle and from above. Nothing filled: the walls' corner stands in the hole. Filled all the way round: 0.5 × 0.5 m. Two sides filled, as now: 0.75 × 0.75 m](img/roof-hole-at-wall-corner.svg)

![Three roof holes from above, before and now. 2 × 2 and 2 × 5: the walls' corner stood in the hole; now both sides of the first and the short side of the second are filled. 1 × 1 against a wall: filled on three sides before, left alone now](img/roof-hole-sides.svg)

- **What is filled.** The gap lends each edge of the run a stand-in wall, as thick as the thinnest wall at the straight ends (ties: lowest X, Y, Z; since O8 only the ends in line with the edge count, when there are any). As in O5 it widens the core and covers nothing, so the existing edge and vertex rules give the boxes, in the slab's finish (since O8 the sides go on from the wall). An edge without any panel has no core, so no post appears under an open corner.
- **Thresholds** are filled like rims, by the same rule (user decision).
- **Wall ends.** A vertical edge with exactly one panel, followed up and down until something lies across it. It is filled when it is at most `GapFaces.MaxHeight` (3) high and
  - at one of its ends the rim across it, of the slab on the wall's own side, is filled; and
  - the other end has such a rim too, or is level there already (user decision): a wall lies across it, as under an upper storey or above a low wall, or the slab goes on past the wall's plane.

  It stays as it is when the other end has a free rim that isn't filled, or nothing across it, as a wall that stops in mid-air. It takes the thinner of the rims' stand-ins, with that wall's finish on the outer side. The height limit keeps a search within the next chunk (4 layers).

![Both answers to two questions, the fillers in question in orange: thresholds are filled with the rims, not left at the wall's middle, at a passage and at a corner passage; a wall end with a free rim only above or only below it is filled, not left as a notch in the corner, under an upper storey, where the floor goes on outside and above a low wall](img/missing-wall-block-questions.svg)

- **Staleness.** Fillers whose computation searched carry a source box grown along X and Y as in O5, and along Z too (by 3) when a wall end was searched.
- **Limits.** The edge of a floor opening is a rim like any other: where a wall under the slab leads straight into it, up to 4 blocks of the opening's edge grow by half that wall. The validator doesn't count fillers toward an opening's clear size.
- **Not covered:** a wall end with no free rim at either end, such as a corner passage with walls above and below it. No rim says there how wide the gap may be. O7 fills it when the gap is small, and O8 whenever it is at most 3 high with the missing wall above and below it.

**Holes in a wall beside another wall (O7, built).** What closes a notch beside a hole depended on the planes involved. The boxes themselves don't: where a panel of the holed plane still touches the edge, the same core rule fills it on every axis. Where the hole takes the last one, a search decides whether there is a gap to fill, and before O7 there was one per kind of edge:

| Hole in | What ends there | Search | Limit |
| --- | --- | --- | --- |
| a slab | a wall | `MissingBlocks`: the hole's area | 4 blocks, slab on at least half of the sides |
| a wall | a slab | `MissingWallBlocks`: the slab's rim | 4 blocks along the edge, any depth |
| a wall | another wall | `MissingWallBlocks`: the wall's end | 3 high, and only with a filled rim at its top or foot |

So a hole in a wall at the house's corner was filled when it touched a floor or ceiling, and left a notch when it lay a block away from both:

![Four isometric views of a 3 × 3 × 3 house with a 1 × 1 hole beside the middle of an edge: in the roof beside a wall (flush), in a wall under the roof (flush), in a wall beside another wall (a 0.25 × 0.50 m notch as high as the hole), and the last one with O7 (flush)](img/notch-fillers-by-plane.svg)

Measured with `NotchFillers` on a house of 8 × 8 × 8 cells in all 48 orientations, with missing faces and with holes (both gave the same, and so did X and Y, and plus and minus). Sizes are along the edge × away from it:

| Hole | Slab, by a wall | Wall, by a slab | Wall, by a wall | Wall, by a wall, with O7 |
| --- | --- | --- | --- | --- |
| 1×1, 2×1, 3×1, 1×2, 1×4, 2×2 | flush | flush | **notch** | flush |
| 4×1 | flush | flush | notch | notch |
| 1×5, 2×3, 3×2 | notch | flush | notch | notch |
| 1×1 to 3×1 in a corner of the house | flush | flush | flush | flush |
| 1×2 and 3×2, centred on the panel that ends there | flush | flush | **notch** | flush |
| 1×1, the panel going on thinner past the plane | flush | **step** | **step** | flush (both wall columns) |

- **The area rule on any plane.** `MissingBlocks.TryGetPanel` takes the plane's normal. A side of a missing position is then: a panel of the same plane across it, else a panel crossing the plane there, else open. Pockets, single blocks and the thinnest panel stay as they are.
- **Wall ends.** A vertical edge with one panel asks `MissingWallBlocks` (`GapRuns` since O8) first, as before, then whether it is a side of a hole at a post (below), then the area rule on the missing wall's plane, at the positions on both sides of the edge (the thicker of two, as in O5). So nothing filled today changes, and the new fills only add to it.
- **Steps.** Two slabs or two walls in line with different thicknesses, where the panel across them is missing, ask the area rule too, as O5 does for wall parts above and below a slab. `ForEdge` returns early for two panels in line; it must compare their thicknesses instead of whether both are there, or an edge and its end vertices disagree. A vertex with four slabs round it was skipped too when one wall plane is empty there; that is only right when the four are equally thick, else the thicker one's corner was missing (found while building).
- **Sides of holes in walls** (user decision). Where a floor and an inner wall behind a holed wall meet at the hole's corner, their joint stuck into the hole, as the walls' corner did into a roof hole (O6). `HoleSides` is O6's rule for any plane: each side of the hole that starts there is filled as deep as the panel in line with it, up to 4 blocks along X or Y and 3 along Z. Where one side is too long, the other alone takes the joint in. A horizontal edge asks the area rule on the missing slab first, as before, then this.

![A wall hole where a floor and an inner wall meet behind it, seen from outside at an angle and straight on: before, their joint (0.25 × 0.2 m, as deep as the wall) sticks into a 1 × 1 m hole; now the two sides from there are filled and the hole is a rectangle of 0.75 × 0.8 m; a 2 × 2 m hole becomes 1.75 × 1.8 m](img/wall-hole-sides.svg)

- **No more posts.** An edge without any panel still has no core, so an open corner stays open (O6, user decision).
- **Height limit: 3 layers** (user decision, for now). Fillers are recomputed in the chunks next to a change, and a chunk is 4 layers high, so a search may read 3 layers up or down. On a wall's plane a pocket is therefore at most 3 layers high, measured over the whole pocket: measured from the position asked, one gap could be filled in parts. Along X and Y the reach stays 4.
- **Source boxes of steps.** A step of two slabs searches on a wall's plane, so a horizontal edge may read cells above and below too. `EdgeSearchCells` grows along Z for every edge, not only for vertical ones, or the realizer would keep stale fillers there. The neighbouring chunks still cover it.
- **Unchanged in O7.** The rim rule and its limit of 4 (user decision: raise that limit rather than add the area rule, which would fill a 4-block gap only when it is 1 high); the area rule can't replace it, since it misses corner passages and gates with a partition. The rim rule can't replace the area rule on slabs either, since a wall may run on for any length. Finishes follow the existing rule (O8 changes them beside a missing wall).
- **Run time.** The seed sweep shows no difference in run time: 15.8 ms per level against 15.7 in parallel, 2.86 against 2.84 one at a time, less than runs of one build differ.
- **How often.** Nothing shows today: the placeholder's only hole is the 1×1 ladder hole in the roof, which is flush, and doors and windows count as panels. It matters once a builder leaves wall blocks open or cuts holes in walls.

**One gap rule for every plane, and wall colour beside gaps (O8, built).** A picture of what still differed between slabs and walls after O7 showed three effects (user request: fix all three and share the code):
1. Filling went round an open corner along a floor or roof, but the end of a wall in the same place kept an L-shaped notch.
2. A hole 3 high and 2 wide beside a wall was flush when it touched the roof, and left a notch one layer lower.
3. The strip above a hole took the roof's colour on the facade, as if the roof leaked down.

![Three pairs of house corners, before and now, each with a close-up. Roof and side wall missing along a corner: an L-shaped notch at the front wall's end, now filled. A hole 3 high and 2 wide a block below the roof: the side wall's end keeps a notch, now filled. A 1 × 1 hole under the roof: the strip above it is roof-coloured, now wall-coloured](img/filler-direction-effects.svg)

- **One run rule.** O6's run along a slab's rim works on any plane (`GapRuns.TryGetPanel`): a wall's free end, top or foot is followed along the wall's outline, round corners too. It borders a gap when the run has at most 4 edges, spans at most 3 layers and ends on both sides at the panel that is missing, in line. How deep the gap goes doesn't matter, as at rims.
- **Both ends on walls.** A slab's run without a corner needs one end in line, a wall's always two. With one, a wall that leaves a platform, the end row missing of a roof and a wall end behind a railing would be filled; O5 and O6 leave them.
- **Thickness.** Each straight part takes the panel in line with it, the thinner of two; a part that meets none takes the thinnest of all. Before, a gap round a corner took the thinnest everywhere. At the first effect a roof and a wall of different thickness are missing, so each side needs its own.
- **Order.** A wall's free edge asks the wall end rule (vertical only), the hole sides, the area rule (`MissingBlocks`), then the run. The run comes last so that what was filled keeps its thickness (the thinnest slab round a gap, O5). Hole sides now come before the area rule on horizontal edges too: only they keep a hole a rectangle where floors of two thicknesses meet.
- **Roof holes** gain as well: a hole of any depth beside a wall is flush when it is at most 4 long, and a wall that bridges two roofs at most 4 blocks apart is raised level with them. In O7's table the rows 1×5, 2×3 and 3×2 are flush in every column.
- **Colour.** A filler beside a slab asks whether a wall is missing on its own side, above or below the slab: the run along the slab's rim counts only walls on that side, or the wall on the other side is followed straight on (`GapRuns.TryGetWallBeside`), which also finds it where the floor is missing too. If so, the sides take that wall's finish, and top and bottom the slab's, since they go on from the floor or ceiling. Elsewhere the slab's finish stays on every side, so roof and floor bands, parapets with longer gaps and the sides of roof holes look as before.
- **Closed beyond** (added 2026-12-20, user decision). The colour question first read a small annex (its free roof edge at most 4 long in all, its ends in line with a taller part's walls) as a hole in the taller part's wall, so the roof had no band. A missing wall block now counts only when something closes it within 3 layers beyond the slab: a block of that wall (a lintel above, a sill below) or a slab meeting its plane (a ceiling or a floor). An annex's roof is open to the sky and gets its band like a larger one; so does a short gap in a low parapet. The stand-ins (the fillers' shape) don't ask.
- **Limits.** A hole more than 3 layers high, with nothing closing it within 3 layers of the slab, takes the slab's colour. Fillers at a slab's free edge now depend on cells up to 3 layers above and below too.
- **Source boxes.** Every filler at a slab's free edge may depend on walls up to 4 cells along it, so its source box is larger, as those of gaps have been since O5. An edit redoes more fillers, all still in the neighbouring chunks.
- **Shared code.** `PanelOutline` steps along a wall's or slab's free outline on any plane; the run rule, the wall end rule and the hole sides use it instead of three loops. The limits 4 and 3 stand once, in `GapFaces`. Edges and vertices share the colour rule. `OpeningFillers` stays apart: it splits flat strips by finish, the vertices split boxes, and a common version would be longer than both.
- **Run time.** Generating many levels at once takes as long as before. One at a time it takes about 0.06 ms (2 %) longer per level, 2.93 instead of 2.87 ms, all of it for the colour question; reading fewer faces for it gave no measurable gain.

**Consequences:**
- One or two more pieces beside a trimmed opening; an opening can own several pieces, so tests pick its piece by key.
- No data or format change; the editor app draws the fillers as it draws notch fillers.

**Openings too small (O3, built).** Trims and the insets grown by them (O1) can leave little of an opening: a window by a thick wall may be all frame and no glass, and a doorway or vent may be too narrow for the player. `MapOpeningInsetInvalid` only catches an inset that leaves no clear area at all. O3 makes a too-small useful part a validation error.
- **Clear span of one opening** (metres, in the rect's U/V frame): each edge's margin is `max(inset, trim)` (`OpeningTrims`), since a perpendicular panel covering more than the inset decides. A doorway's bottom too: its inset is the threshold, at least the floor top, so `max` changes nothing for a builder that follows the rules, and it catches a hand-made threshold buried in the floor.
- **Runs** (user decision: every kind, so two joined doorways are a double door): live openings linked by live, sound `Joined` links (`ObjectLinkRules.JoinedProblem` is null) form chains along U, sorted by `MinU`; an unjoined opening is a run of one. At an inner joint the inset doesn't count (the parts have no jamb there), but the trim does: a perpendicular wall or slab at the joint (trim above `PositionEpsilon` on either side) splits the run. Run width = its U length − the first part's min-U margin − the last part's max-U margin; run height = the smallest `SizeV − min-V margin − max-V margin` over its parts (they share their rows).
- **Minimums** (user decision: all passable kinds, at a walking or a crawling size; thresholds in `CnfValidMapOpt`, 0 disables one):

  | Kind | Width (U) | Height (V) |
  | --- | --- | --- |
  | Window | `MinWindowGlass` (0.1) | `MinWindowGlass` |
  | Doorway, Arch two or more rows high | `MinWalkWidth` (0.6) | `MinWalkHeight` (1.7) |
  | Doorway, Arch one row high (a crawlspace) | `MinCrawlSize` (0.5) | `MinCrawlSize` |
  | Hatch, Vent, Hole | `MinCrawlSize` (0.5) | `MinCrawlSize` |

  User decision (while planning the build): one-storey spaces with 1×1 doorways (the `TestMaps.Passages` fixture) stay valid, so a one-row doorway or arch is a crawlspace; both 1×1 and 1×2 doors are accepted. A run shares its rows, so the whole run uses one size.

  On horizontal faces both axes are horizontal, so one size per kind keeps the rule independent of orientation. Compared within `PositionEpsilon`.
- **Error** `MapOpeningTooSmall`, once per run that falls short; subjects: every opening of the run and its faces; the message names the ids, the kind, the clear size and the minimums, e.g. `Openings 3, 4 (Doorway, joined): clear 0.40 × 1.79 m is below 0.60 × 1.70 m.`
- **Skipped:** removed openings; undefined kinds, rects invalid or out of limits, and insets failing `IsValidFor` (other codes report those). A run is measured from the parts that remain.
- **Shared rule:** `OpeningClearance` (next to `OpeningTrims`) gives the runs and their clear size, so builders can use the same rule later.
- **Builders:** no change expected. Placeholder windows are 1×1 with at least 0.65 m of glass, doors keep `DoorCornerGap` from corners (clear 0.8 × about 1.785 m), roof holes are 1×1; the sweep confirms it.

---
## Custom feature dimensions

**The problem** (user request). A feature had no size of its own in metres: it counted as filling its box of whole cells.
- 1 m stairs beside the 0.5 m thick wall can't stay in their cells, so they were pushed 0.25 m into the room, and paths and furniture had to avoid them.
- A ladder counted as 1 × 1 m. Its real size (0.45 × 0.15 m) was known only to the editor app.

![Plan view of placeholder stairs and a ladder by the thick wall, before and after M1: the 1 m stairs were pushed 0.25 m out of their cells, the narrowed ones run from the wall's surface to their cells' edge; the ladder counted as its whole cell and now has its own size](img/feature-dimensions.svg)

**Data.** `LilFeature` gains an **outer box**, `OuterMin` and `OuterMax`: the space its drawn piece takes, in metres, in the inner box's frame (from the box's minimum corner, world axes). Nullable in `LilFeatureSpec`:
- no outer box: the whole box, as before;
- no inner box: the outer box, so nothing clips.

Cells stay whole: narrow stairs still own all their feature cells. Carried by the binary format and `WorldCopy`.

**Valid outer box** (`MapFeatureOuterInvalid` in the validator, `ArgumentException` from the editor):
- finite, a positive size on every axis, within `[0, box size]`;
- the box's full height for every kind, since the floors decide the height;
- for stairs and ramps the full length along their direction, so only the width is free; a `Spiral` fills its box;
- a wall-mounted ladder touches its mount's side of the box.

The inner box must lie within the outer one (`MapFeatureInnerInvalid`); it isn't judged when the outer box is invalid.

**Where it is drawn** (`DrawnFit`):
- **Stairs:** fitted across their direction as in C1, with the outer box in place of the cells.
- **Wall-mounted ladders:** moved off the wall by half the thickest boundary on the mounted side, and fitted along the wall. An axis on which the outer box fills the box isn't fitted. So a ladder without a size of its own behaves as before, also in a 1 × 1 shaft, where there is no room for any shift.
- **Anything else:** the outer box, where it is.
- Overlaps, reservations, paths and the validator read the drawn box, so they follow.

**Too narrow to walk on** (user decision: an error below the existing `MinWalkWidth`, 0.6 m):
- `MapFeatureWidthTooSmall`, for stairs, from the validator only, as O3's opening sizes.
- Measured is what shows of one flight: the drawn width less what lies inside the walls beside it, halved for a `UTurn` and a `Spiral`, which have two flights side by side.

**Sizing helpers** for any builder (`FeatureSizing`, in `Builders/Parts/`):
- `StairsBetweenWalls`: the outer box from wall surface to wall surface within the box's cells, or to the cells' edge where there is no wall. None when no width is left.
- `LadderOnWall`: a ladder of a width and depth, centred in its box, against its wall.

**Placeholder:**
- Stairs are sized by `StairsBetweenWalls` beside every wall (user decision): 0.75 m by the thick wall, 0.925 m by the others. They never clip or leave their cells, so their inner box is gone. This replaces G1's "full width".
- The ladder is 0.45 m wide and 0.15 m deep, the gap behind it included.
- Pieces: the stairs' scale is (drawn width, length, rise), with the pivot in the middle of that width. The ladder's scale is (width, depth, height) in metres instead of (1, 1, height). A free-standing ladder's pivot is at its minimum Y side, so the piece lies inside its outer box.

---
## Phases

Stop after each phase. Tests mirror the source folders (without `Internal/`) and use hand-made maps; there are no full-pipeline regression tests (AGENTS.md).

- **S1. Stacking in the map layer:**
  - `LilEntity.Support`, `LilEntityType.Surfaces` and `RestFaces`, `LilEntitySurface`, `EnRestFaces`, and their specs;
  - the `EntityFootprint.Slots` overload and its callers;
  - the editor rules in `AddEntityType`, `AddEntity` and `FindEntityConflicts`;
  - shared slots in `SlotOccupancy`;
  - the removal cascade and the support index;
  - the validator codes, the serializer and `WorldCopy`;
  - docs: `GENERATOR.md` (`LilEntity`, `LilEntityType`), and MAP-NOTES D10, whose out-of-scope line "stacking (a vase on a table), possibly a later `Top` slot" becomes the rules above, and whose "one non-reservation entity" per slot gains the exception for items sharing a support.
  - Tests:
    - a lamp on a nightstand is allowed;
    - two items overlapping on one table are refused;
    - an item off the surface or floating is refused;
    - a tall TV claims the cell above its stand;
    - a supported support (two levels, until S3) and a `Reserve` support are refused;
    - a lamp on a nightstand fixed to the ceiling (a rotated support) is allowed;
    - a book in a lower compartment of a bookcase is allowed; a vase too tall for the compartment is refused (`MapEntityNotOnSurface`), and allowed on the open top;
    - two tall photo frames on one dresser share the cell above; a wall item in that cell is refused, with one `MapEntityOverlap` per frame; removing one frame keeps the slot held by the other; the validator agrees with the editor;
    - bad surfaces (non-finite, min > max, outside the box, on a type without `Body`) and undefined rest-face bits are refused by `AddEntityType` and reported by the validator;
    - a book standing on its bottom edge in a compartment is allowed; a vase on its side and a book upside down (`Top` isn't among its faces) are refused (`MapEntityNotOnSurface`); a type with rest faces `None` can't be carried;
    - a support with a higher id than its item is reported by the validator;
    - removing the table removes the keys on it;
    - the old `Slots` overload refuses a carried entity;
    - `FindEntityConflicts` reports each new code without throwing;
    - round trip through the serializer, and `WorldCopy` keeps `Support`, `Surfaces` and `RestFaces`.
- **S2. Realization and the placeholder demo:**
  - the realizer's offset and chunk rule;
  - the placeholder's surfaces, the bookcase, the items and the per-surface placement step;
  - the editor app's colours and open-shelf drawing, and 03's "Pieces by key" rows.
  - Tests:
    - a carried piece's offset equals its support's;
    - a change in a chunk of the support remakes the carried piece;
    - the placeholder room puts items on tables and in bookcases, every item fits its surface's height and rests on one of its rest faces, the room validates clean, and the same seed gives the same world;
    - a stepped and a full run give the same pieces up to order.
  - Confirmed in the app.
- **B1. Bodies clear of boundary thickness:**
  - the shared offset;
  - the rule and `MapEntityHitsBoundary` in the editor and the validator;
  - `FindSurfaceHeadroom`;
  - the placeholder picks surface items by headroom;
  - docs: MAP-NOTES D10 (enforcement) and the thickness note in the opening section of MAP-NOTES ("realization offsets them" gains the rule).
  - Tests:
    - in a 1 m storey with 0.25 m slabs, a 0.75 m table fits; a 0.9 m dresser and a book on the table are refused (`MapEntityHitsBoundary`);
    - a body as wide as a corridor between two walls is refused; a body touching one wall is allowed;
    - the validator reports a clash caused by a later, thicker slab;
    - headroom: 0 on that table; 2.0 m on the same table in a 3 m storey; a compartment's own height; a support on the ceiling measured along its up axis; 0 for a tilted support;
    - the realizer's pieces are unchanged by the move of the offset.
- **S3. Stacks of any depth** (after B1):
  - `LilEntitySurface.Face` and its spec, the serializer, `WorldCopy` and the type check;
  - the one-level rule lifted; which way is up, compartments below and the overlap exception, in the editor and the validator;
  - removal up the chain;
  - headroom on carried supports;
  - the placeholder's piles of books;
  - docs: `GENERATOR.md` (`LilEntitySurface`) and MAP-NOTES D10 (chains).
  - Tests:
    - a vase on a lying book on a table and a pile of three books are allowed; removing the bottom book removes what is above it, and removing the table removes all;
    - a vase on a standing book is refused (`MapEntityNotOnSurface`); a crate on its side carries a book on its `XMinus` surface, both carried and as a floor-mounted root; a tilted root carries nothing; a nightstand fixed to the ceiling still carries a lamp;
    - a pile in a compartment rising past the board above is refused;
    - a frame on a table and a vase on a book on it share the cell above; a wall item there conflicts with both; two overlapping items with one root are refused (`MapEntityStackOverlap`); a book in a compartment doesn't overlap its bookcase; the validator agrees with the editor;
    - a level-2 piece's offset is its root's, and a change in a chunk of the root remakes it; a pile in a low storey hits the slab (`MapEntityHitsBoundary`);
    - headroom: on a lying book on a table, the table's minus the book's thickness; on a book in a compartment, the compartment's height minus the book's; 0 on a standing book's cover;
    - bad surface faces (none, two, undefined bits) are refused by `AddEntityType` and reported by the validator; the serializer round trip and `WorldCopy` keep `Face`;
    - the placeholder room puts piles on tables and in compartments, none deeper than `MaxPileDepth` and none above a board; the room validates clean, and the same seed gives the same world.
  - Confirmed in the app.
- **R1. Stair shapes:**
  - `EnFeatureShape`, `LilFeature.Shape` and its spec, the shape rule in `AddFeature`, the validator codes, `StairRules`, the serializer and `WorldCopy`;
  - the placeholder's stairs or ladder onto the roof, with their reservations and the ladder's hole; the realizer's stairs and ladder pieces and its `Hole` rule; the editor app's steps and ladder, and 03's rows;
  - docs: `GENERATOR.md` (`LilFeature`).
  - Tests:
    - each shape's 3 m box between 0.25 m slabs is accepted; a `Straight` one cell short is refused (`MapFeatureRiseUnfit`); a 4 m storey needs the larger boxes;
    - stairs with `None`, a ladder with `Straight`, a `Direction` across the long side, a `UTurn` of odd width and a 3 × 2 `Spiral` are refused (`MapFeatureShapeInvalid`) by `AddFeature` and reported by the validator;
    - a missing arrival floor is reported, and so is a slab made thicker later;
    - the serializer round trip and `WorldCopy` keep `Shape`;
    - `Stairs` passages realize as before;
    - a placeholder room with a side of 7 or more sometimes gets stairs onto the roof, a smaller one never: the room validates clean (the rise check included), the roof slab has a hole over the box, no entity stands in the box or on its landing, and the same seed gives the same world;
    - a room 5 × 5 or bigger without stairs sometimes gets a ladder with a `Hole` above it, a smaller one never, and no room gets both; the ladder's mount is supported, the room validates clean, nothing stands on the ladder or its approach, and the same seed gives the same world;
    - the hole gets no piece, and the roof slab has no face piece over the ladder;
    - one piece per staircase, remade when the slab at either end changes; a stepped and a full run give the same pieces up to order.
  - Confirmed in the app: the stairs and the ladder reach the roof.
- **W1. Walking paths:**
  - `PathKeeper`; the placeholder joins its doors and its climb's approach; the spawn avoids the paths;
  - docs: MAP-NOTES D11 (`PathKeeper` is the shared routing rule, the per-size keys), `GENERATOR.md` (the placeholder's geometry step), 02 (the spawn rule).
  - Tests:
    - doors on opposite walls give one straight run; doors on adjacent walls give two runs sharing a corner cell; a third door joins the nearest cell of the first path;
    - a route goes around a wardrobe placed first; a rug on a path is allowed, a chair is refused (`MapEntityOverlap`);
    - a walled-off target is returned, and nothing is added for it;
    - in a storey one cell high, paths are one row high;
    - the same map gives the same reservations;
    - in the placeholder room every pair of doors is joined through reserved cells, the room validates clean, and the same seed gives the same world.
- **G1. Exact placement on cell surfaces** (after S3):
  - `EnOccupancy.Exact` and its type check; the exact group in `SlotOccupancy`; the grown-box and flat-plane tests;
  - the contact rule for mounts, with `ContactFraction` over several rectangles, and `MapEntityMountContactLow`, in the editor and the validator;
  - `PlacementNudge`; the placeholder's pictures, `Exact` furniture and its one thick wall; stairs shifted off thicker walls;
  - docs: `GENERATOR.md` (`EnOccupancy`), MAP-NOTES D10 (the overlap rule gains the `Exact` exception).
  - Tests:
    - two `Exact` pictures side by side on one wall face are allowed; overlapping, they are refused (`MapEntityOverlap`); an `Exact` picture and one without the flag on one face are refused, as now;
    - two `Exact` carpets side by side in one cell are allowed, overlapping ones refused (the flat test);
    - an `Exact` painting behind an `Exact` wardrobe 0.05 m from the wall is refused (the grown box);
    - a reservation still keeps an `Exact` entity out of its cells;
    - a picture with 85% of its back on the wall is allowed, one with 75% refused (`MapEntityMountContactLow`); an unsupported anchor face gives only `MapEntityMountUnsupported`; a picture over an opening is refused, as now; every entity at its default position passes;
    - a table by a 0.6 m wall is refused, the nudge moves it into the next cell, and the result is allowed; a nudge that moves the pivot out of its anchor cell re-anchors; a corner takes two moves; a nudge into a held cell, or a spec with another conflict, gives up;
    - a stairs piece beside a 0.5 m wall is shifted off it at full width; between two walls it sits midway between their surfaces; beside a railing it is unchanged;
    - the validator agrees with the editor on each case;
    - the placeholder room has one wall 0.5 m thick and three at 0.15 m; it has faces with several pictures, furniture by the thick wall reaches into the next cell and is drawn clear of it, the room validates clean, and the same seed gives the same world.
  - Confirmed in the app: the thick wall, nudged furniture beside it, several pictures on one face, and stairs shifted off the wall.
- **C1. Drawn boxes** (after G1):
  - inner boxes on `LilEntityType` and `LilFeature`, their specs, the binary format, `WorldCopy`, and their validation (`MapEntityTypeBoxInvalid`, `MapFeatureInnerInvalid`);
  - `DrawnFit`, replacing `EntityDrawOffset`'s touching rule, in the editor, the validator, the realizer and `FindSurfaceHeadroom`; the final check on the drawn box, carried entities included; spill cells (footprint, opening and contact rules); `MapFeatureTooNarrow`; features' drawn boxes and `MapFeatureHitsFeature`;
  - the drawn-overlap test: `ExactRules` on drawn boxes for every pair of drawn entities, grown to wall surfaces, with the flat-under-body allowance on any mount plane, and `MapEntityHitsFeature`; `EnOccupancy.Exact`, `SlotOccupancy`'s exact group and `FindExactCandidates` removed; slots kept for lookup, reservations, `IsVolumeHeld` and openings;
  - `PlacementNudge` and `FindBoundaryHit` removed;
  - the placeholder's stairs inner box;
  - docs: MAP-NOTES D10 (footprint, boundary volume, drawn overlap) and D11 (spills may narrow reserved cells), `GENERATOR.md` (inner boxes, new codes), 03 (the stairs row).
  - Tests:
    - `DrawnFit`: minimal shift, touching or not; free on one side, a full shift into the next cell; walls on both sides, a balanced clip with an inner box that fits, refused when it doesn't; one thick and one thin wall, the clamp keeps the inner box inside; never across a blocking plane; a box exactly at a hard limit fits; a rotated box by its axis-aligned box; a carried item takes its root's shift;
    - a side next to a solid or unowned cell: the box is clipped or refused (`MapEntityHitsBoundary`), never spilled into it;
    - the mount axis: a picture deeper than a corridor is refused; a wardrobe taller than a low storey is refused with inner = outer and allowed with an inner box that leaves room under the ceiling's soft limit;
    - a 1×1 carpet in a corridor cell between walls is still allowed (non-bodies aren't fitted);
    - the final check: a bed pushed off a thick wall into a column where a partition starts (a T-junction), and a box spilling beside a wall that only the spill cell has, are refused (`MapEntityHitsBoundary`); a book overhanging a shifted table's wall-side edge is refused, and a pile reaching a low slab still is;
    - 1 m stairs in a 1 m corridor between 0.1 m walls: an inner width of 0.8 m is accepted, 0.95 m refused (`MapFeatureTooNarrow`), with the stairs heading N and heading E; bad inner boxes are refused, for types and features; a spec without an inner box stores the box; type entry 0 is all zero; occupancy bit 4 is refused;
    - a wardrobe in a thick-wall corner and a bookcase in the next cell: the later one is refused (`MapEntityOverlap`), in either order;
    - without any flag: two pictures side by side on one wall face are allowed, overlapping ones refused; a chair and a lamp share a cell; a lamp on a carpet is allowed, a second carpet over the first refused; a painting, and a flat picture, behind a wardrobe drawn near a thick wall are refused; a flat picture behind a wall cabinet is allowed, a picture with depth there refused; a reservation still keeps every entity out of its cells;
    - lookup: a 2 × 3 table and a lamp within reach of its far cells are found and tested; a book overhanging a table's edge, inside the table's cells, refuses a lamp beside it; a table turned 30° beside a chair its box doesn't touch is allowed;
    - stairs by the thick wall and a crate beside them: the crate is refused (`MapEntityHitsFeature`); with the crate first, `AddFeature` throws; a crate pushed off a thick wall into the stairs' column is refused too; stairs whose upper floor is missing are still tested by their box's height;
    - feature against feature: stairs pushed off a thick wall beside a ladder in the next column, and two flights side by side with the first pushed toward the second, give `MapFeatureHitsFeature`, whichever is added first (`AddFeature` throws); the same pair with no wall beside the stairs (no shift, the boxes only touch) is allowed; a 0.15 m wall already shifts them 0.075 m into the ladder's column, which is refused; adding a feature moves no other feature's piece; a wall thickened later is reported by the validator only, once per pair;
    - spill cells: a spill into a solid or unowned cell gives `MapEntityFootprintInvalid`; a wardrobe shifted in front of a doorway or a window in the next cell gives `MapEntityBlocksOpening`; a bed shifted over a hole, and a picture slid along its wall over a window, give `MapEntityMountContactLow`;
    - a wall thickened after placement: the editor accepted both entities, the validator reports `MapEntityHitsBoundary` or `MapEntityOverlap`, and the realizer draws without throwing;
    - headroom on a table shifted off a thick wall is measured from its drawn top;
    - the two G1 clipping tests become refusals; pieces sit where `DrawnFit` says; stairs between walls clip evenly; a wall changed one cell past a footprint redraws the piece; incremental realization equals a full one;
    - the validator agrees with the editor on each case and reports each overlapping pair once; serialization and the copy keep both inner boxes; the new codes are pinned;
    - placeholder rooms still validate clean, the same seed gives the same world, and the spawn is always placed.
  - Confirmed in the app: furniture beside the thick wall drawn clear of its neighbours, and stairs by the thick wall without clipping into anything.
- **C2. Reservations against drawn boxes** (after C1):
  - the spill test against reservations in the editor (`CollectOverlaps`) and the validator (`CheckEntityCollisions`), with `SlotOccupancy.FindReservationHolders`;
  - features against reservations (`CollectFeatureHits`, `AddFeature`, the validator);
  - the internal editor query, and `PathKeeper`'s walkable test on it;
  - the placeholder: no stairs-spot rule for now, since its layouts never make the clash; other builders must handle the editor's refusal (see Placeholder above);
  - docs: MAP-NOTES D10 (the entity-against-reservation rule; the "spill may narrow a reserved cell" trade-off goes) and D11 (the overlap bullet), `GENERATOR.md` where it mentions reservations; `img/door-clearance-spill.svg`: the 0.3 m spill into the clearance becomes refused (`MapEntityOverlap`), and a panel shows a 0.075 m spill off a 0.15 m wall staying within the inset (allowed).
  - Tests:
    - the user's corridor, with 0.4 m side walls: a 1 m wardrobe in each outer column, 0.2 m off the doorway's wall, is pushed 0.2 m into the middle column (x 1.0..1.2 and 1.8..2.0). The two clear each other, so without a clearance both are allowed together; but each reaches 0.05 m into the door clearance (x 1.15..1.85). With the clearance placed first, each wardrobe is refused on its own (`MapEntityOverlap`, subject the clearance), whichever comes first; with both wardrobes placed first, the clearance is refused against both, one issue each in id order. Flush with the doorway's wall, a wardrobe is still `MapEntityBlocksOpening`;
    - beside a clearance inset 0.15 m: a 0.075 m spill (0.15 m wall) is allowed, a 0.25 m one (0.5 m wall) refused, a spill exactly to the inset touches and is allowed;
    - nothing changes inside an entity's own cells: a wall reservation over a picture, and a carpet in a door clearance cell, are still allowed;
    - a carried item whose root's shift spills into a reserved cell is refused;
    - a flat bare-wall reservation: a wardrobe spilling flush along that wall face is refused, 0.2 m off it allowed;
    - stairs pushed off a thick wall into a reserved cell: the reservation is refused (`MapEntityHitsFeature`), and with the reservation first `AddFeature` throws; the stairs' own clearance over their cells and landing is still allowed;
    - lookup: a reservation finds an entity spilling into it from one cell away, and an entity carried on it;
    - `PathKeeper`: a path goes around a cell a spill reaches into (the straight route is blocked, a detour found); with no detour it joins only when the spill stays within the inset;
    - placeholder rooms still validate clean, the spawn is always placed, `Reserve` never throws over the swept seeds, and the same seed gives the same world;
    - the validator agrees with the editor on each case, each pair once;
    - C1 tests that flip are updated, not deleted: `WardrobeDrawnIntoAReservedCell_IsAllowed_EitherOrder`, `WardrobeInACorner_OffTheDoorsWall_ReachesHalfTheSideWall_IntoTheDoorClearance` and `StairsShiftedOffAThickWall_IntoAReservedCell_AreAllowed_EitherOrder` become refusals; `WallReservation_OverAPicture_SharesNoSlot_AndIsAllowed_EitherOrder` and `ReservationWithAnInnerBox_ConflictsAsOneWithout` stay;
    - the seed sweep is compared with C1 (entities, pieces, time).
  - Confirmed in the app: a placeholder room with stairs by the thick wall, its paths going around their spill.
- **C3. Trying a feature without exceptions** (after C2):
  - `LevelMapEditor.FindFeatureConflicts` (public), `AddFeature` rewritten on top of it;
  - the placeholder's stairs and ladder spots filtered by it;
  - docs: MAP-NOTES (the features bullet in the geometry section, next to `AddFeature`'s refusals; D10's enforcement bullet that lists `FindEntityConflicts`), `GENERATOR.md` (the editor paragraph listing `FindEntityConflicts`).
  - Tests:
    - each code on its own, with its subjects: a solid cell in the box, an opening face inside it, an unsupported ladder, stairs too narrow between thick walls, stairs drawn into a feature, into an entity, into a reservation;
    - the order when several apply (state codes first, then the fit; several hits in id order); `MapFeatureTooNarrow` ends the list;
    - a fitting spec gives an empty list, and the map is unchanged after the call (deep compare);
    - `AddFeature` agrees: for every case above it throws `InvalidOperationException` exactly when the list is non-empty, and its message contains every issue's message;
    - invalid input throws `ArgumentNullException`/`ArgumentException` as from `AddFeature`;
    - the validator reports the same codes when the same map is built another way (walls written later, or the entity added after);
    - placeholder: spots with conflicts are skipped (a spot made unfit by hand is never chosen); the same seed gives the same world; the seed sweep's entities, pieces and errors are unchanged.
  - Confirmed in the app: none needed (no visible change) until the app uses the query.
- **C4. Surface items clear of walls** (after C1; built 2026-12-17; see History):
  - `DrawnFit.IsFitted`, used by the fit and by `EntityPlacementRules`; the placeholder carpet's inner box;
  - docs: MAP-NOTES (footprint and drawn box), `GENERATOR.md` (`LilEntityType`).
  - Tests:
    - a picture 0.011 m from a corner on all four walls, at both ends, beside thin and thick walls, with and without a window; near the floor and the ceiling; a ceiling decal in a corner;
    - a carpet with room moves clear; between two walls it clips up to its inner box and no further;
    - editor and validator agree on items too wide for a corridor and on one moved onto another;
    - a rug moved into a reservation, a feature or an unowned cell is refused; furniture on a moved rug is allowed;
    - the corner picture's piece ends at the wall's surface, and follows when that wall changes;
    - every picture, painting, clock and carpet of the placeholder is drawn clear of walls and slabs.
  - To confirm in the app, after a pack: seed 31958 has no picture in a window. (It was off the wall, but still in the window's frame: C5.)
- **C5. Clear of opening frames** (after C4; built 2026-12-17; see History):
  - **Step 1, generator:**
    - `LilOpening.FrameProtrusion` and its spec; the binary format; `MapRules.IsValidFrameProtrusion`; the code `MapOpeningFrameInvalid`;
    - `DrawnFit.HalfDepth`, used by the fit and by `EntityPlacementRules`; `SideLimits.Surface`, the bare wall's surface, used by `DrawnOverlapRules`;
    - the placeholder's doors and windows;
    - docs: MAP-NOTES (openings, footprint and drawn box), `GENERATOR.md` (`LilOpening`).
    - Tests:
      - the value's default and range, refused by the editor and reported by the validator; round trip and copy;
      - a picture beside a window or doorway on all four walls, at both ends, by thin and thick walls; a carpet, a body, a ladder in a corner, and stairs sized beside a window;
      - a frame beside a thicker wall; a frame on the far wall of a free side; no room, up to the inner box; a frame in a thing's own mount;
      - a carried book beside a frame; a picture behind a wardrobe kept off by a deep frame; editor and validator agree;
      - the corner picture's piece follows when a window is added beside it;
      - no placeholder entity (carpets excepted, until C6), stairs or ladder is drawn into a frame.
  - **Step 2, editor app** (built): `OpeningPieceReader` reads the value and reports one out of range as a broken piece, `OpeningLayout` draws from it and loses its own constant; tests, including that the inspector shows the field.
  - To confirm in the app: the picture in seed 31958 is clear of the window's frame.
- **C6. Position tolerance of 1 mm** (after C5; built 2026-12-17; see History):
  - `MapTolerances.PositionEpsilon` 0.001 m, `MapTolerances.FlatThickness` 0.01 m, used by `DrawnOverlapRules.FlatPlane`; docs: MAP-NOTES, a note in `UNDERTAKING_01.md`.
  - Tests: pictures overlapping each other or a window's edge by 0.5, 3 and 9 mm; a lamp on a rug of 10 and 20 mm; flat rugs at any height, up to the map's edge; the tolerance against the float spacing; furnished placeholder rooms far from the origin are valid; no placeholder entity, carpets included, is drawn into a frame.
- **C7. Placeholder wall items in the middle of their face** (after C6; built 2026-12-17; see History):
  - `ItemDef.SlidesAlongWall`, set for the small picture only; `PlaceholderFurnishing.WallCandidate`.
  - Tests over many rooms: lamps, paintings and clocks are centred, on all four walls; pictures end at the edge of a cell with an opening (within 1 mm) and reach past other edges, at both ends on all four walls.
- **O1. Opening trims and insets** (built 2026-12-16; see History):
  - `OpeningTrims` (trims, dependency cells); `MapRealizerPlaceholder` trims opening pieces and redoes them from their dependency cells; `PlaceholderRoom` insets include the trims; the validator warning `MapOpeningInsetCovered`; the editor app's `OpeningPieceReader` reads the piece's size and rebases the inset;
  - docs: MAP-NOTES (openings bullet), `UNDERTAKING_02.md` (opening row), `UNDERTAKING_03.md` (opening pieces), `img/opening-trims.svg`;
  - tests: `OpeningTrimsTests` (L corner, T junction, partial rows, slabs, each axis, dependency cells); the realizer's corner, slab, doorway, wide-window and next-chunk cases; the builder's insets over many seeds and a corner window by the thick wall; the warning, with holes and doorway bottoms skipped; the app reader's rebasing, clamping and broken pieces; every planned mutation caught.
- **O2. Strip fillers** (built 2026-12-17; see History):
  - code: new `Internal/Generator/Map/Realizers/OpeningFillers.cs` (`For(map, ref faces, opening, trim)` returning `NotchFiller`s whose `Cells` is `OpeningTrims.DependencyCells`); `MapRealizerPlaceholder.AddOpeningPiece` appends them (`FillerKeyOf`, source `Opening`, reusing the piece's trim); `OpeningTrims` ignores faces cut by a hole;
  - docs: `UNDERTAKING_02.md` (opening row: strip fillers); regenerate `img/opening-trims.svg` so the corner plan shows the strip filler instead of the recess, and update its alt text;
  - tests:
    - `OpeningFillersTests`: an untrimmed window gets none; an L corner with the thick wall on side B gets one side-A box over U [0, 0.25] and the window's rows, with the side-A finish; a T junction with equal walls gets none, with a thin wall on side A one box over U [0.075, 0.25]; a wall over one of two rows gives a box only on the other row; a slab on one side under a window gives a V-strip box on the other side over the piece's columns; a finish changing between rows splits the strip at the grid line; an opening on plane X maps U to Y; a doorway with its bottom trim zeroed gets none under it; a corner plus a ceiling gives boxes that don't overlap each other or the piece and cover exactly the open part of the ring; two corner windows: the lower id fills the shared square, each fills its own outer strip, nothing overlaps; a perpendicular hole gives no trim and no filler, and a hole itself gets none; the same map gives the same list; every box carries the dependency cells;
    - `MapRealizerPlaceholderTests`: opening pieces picked by key; a corner window by the thick wall gets its filler piece; a doorway on a one-sided floor gets none; walls or slabs added in the next chunk give the same pieces as a full realization; removing the opening drops its fillers; on completed maps (20 seeds) no strip filler overlaps another filler, an opening piece or a face panel; the piece count counts strip fillers as fillers;
    - mutations: no id tie-break, hole faces counted (as covering, and in trims), both sides read from one cell layer, side A skipped, a doorway's raw trim, no splits at grid lines.
  - Confirmed in the app (after a pack): no recess outside corner windows, no flicker where the fillers meet the corner filler and the walls.
- **O3. Openings too small** (built 2026-12-17; see History):
  - code: `CnfValidMapOpt` gains `MinWindowGlass`, `MinWalkWidth`, `MinWalkHeight`, `MinCrawlSize` (defaults 0.1, 0.6, 1.7, 0.5 m; `Validate` refuses negative or non-finite values); new `Internal/Generator/Map/OpeningClearance.cs` (`Runs(map)` → runs of `ClearancePart`s with their trims, `Of(run)` → clear width and height); `EnIssueCode.MapOpeningTooSmall` (Error); `MapObjectChecks.Check` takes the options and runs `CheckOpeningClearance` after `CheckOpeningInsetCover`;
  - docs: MAP-NOTES (openings bullet: the clear-size rule, thresholds, joined runs);
  - tests:
    - `OpeningClearanceTests`: a lone window's span is the rect less its insets; by a thick wall the trim beats a smaller inset; two joined windows span both rects, their inner insets ignored; a broken or removed link gives two runs; a perpendicular wall at the joint splits the run; the height is the narrowest part's; three windows chained in any link order form one run in U order; unmeasured openings (invalid inset, removed) are left out; deterministic;
    - `MapObjectChecksTests`: a window with 0.05 m of glass errs, 0.2 m doesn't, exactly 0.1 m (a hair under in floats) passes; a part with almost no glass passes when joined, errs alone; a doorway 0.5 m clear errs, 0.8 m doesn't; a too-short doorway errs on height; two joined 0.4 m doorways pass, unjoined they give two errors; an arch uses the walking size; a 1×1 doorway is a crawlspace (1 × 0.7 m passes, 0.4 m wide errs); the one-storey `Passages` fixture is clean; a vent 0.4 m clear errs, a hatch on Z and a hole use the crawl size; removed openings, invalid insets and undefined kinds give no `MapOpeningTooSmall`; thresholds at 0 give none, a higher `MinWalkWidth` makes a normal door err; the existing seed-wide placeholder validation stays clean; `InsetLeavingSmallClearArea_IsAccepted` became `…_IsAValidInsetButTooSmallADoorway`, expecting exactly `MapOpeningTooSmall` (user decision);
    - `CnfValidMapOpt`: `Validate` refuses negative, NaN and infinite minimums, accepts 0; the defaults equal their constants;
    - mutations: inner joint insets counted, runs never split at a trimmed joint, inset alone instead of `max(inset, trim)`, height from the first part, crawl kinds at the walking size, one-row doorways at the walking size, the comparison without its tolerance.
  - Confirmed in the app: nothing to see (issues are listed generically).
- **O4. Holes in notch fillers** (built 2026-12-17; see History):
  - code: `NotchFillers.Arm.At` treats a face cut by a hole as missing (`OpeningTrims.IsHole`); class remarks updated;
  - docs: `UNDERTAKING_03.md` (notch filler pieces: holes are not panels);
  - tests:
    - `NotchFillersTests`: a wall on a floor with a hole on one side fills under the wall's foot on the hole's side (the slab's bottom finish), and a wall under a roof with a hole on one side fills above its top (the roof's top finish); a hole equals a missing face, at an edge and at a room corner (vertex and its six edges); the random coverage configurations include holes (no gap, no overlap); a window at a corner still counts as its wall;
    - `MapRealizerPlaceholderTests`: a hole cut beside the wall after realization adds the foot filler as a full realization does, and removing it restores the pieces; on completed maps (20 seeds, with holes) no filler, notch or strip, overlaps another filler, an opening piece or a face panel;
    - mutations: holes still panels, every opening absent, vertices still counting holes.
  - Confirmed in the app (after a pack): no notch where a wall meets the climb's roof hole.

- **O5. Missing blocks** (built 2026-12-17; see History):
  - code:
    - new `Internal/Generator/Map/Realizers/MissingBlocks.cs`: `TryGetSlab` gives the slab a missing Z-plane position stands in for, or none (pocket, then single block); `MaxPocketBlocks`, `Reach`;
    - `NotchFillers`: `EdgeArms` gains `StandIn` (widens the core, covers nothing, gives the finish when no slab is there) and `NeedsStandIn` (whether to search); `VertexFaces` holds the stand-ins of its four horizontal edges; `EdgeSearchCells` and `VertexSearchCells` (the grown boxes); `PanelHalf` shared with `MissingBlocks`;
    - `MapRealizerPlaceholder`: fillers are computed when their grown box reaches a dirty chunk and added when their own box does, which is what removal tests; `FillerCandidates` marks the corners of X faces too, since the middle of a longer gap along an X wall touches no Y or Z face;
  - docs: MAP-NOTES D7, `UNDERTAKING_02.md` and `UNDERTAKING_03.md` (notch fillers);
  - tests:
    - `PlatformPlan` (helper): platforms built from small drawn plans, turned, with gaps open or cut by holes, walls under or on them;
    - `MissingBlocksTests`: every case of the table and more (the limit and one over it, exactly half and less than half slab, a leak, slab across walls, an inner block), each in 16 variants and asked at every position; mixed thicknesses, tie order, the reach;
    - `NotchFillersTests`: exact boxes over a low top and at a raised foot; a level rim with a corner, a side or both missing; a yard wall at the corner; thin slabs; a wall between two gaps; a thin wall on a thick one; nothing where there is no gap or no free top; source boxes; on random platforms every core is covered, nothing overlaps, and no slab change outside a filler's box affects it;
    - `MapRealizerPlaceholderTests`: a 3-block gap along an X wall is raised along its whole length; a block cleared, restored and holed, changes at a gap's far end in the next chunk, and random slab edits across chunk borders equal a full realization;
    - mutations: 23, over the gap rules, the stand-in, the boxes and the candidate scan.
  - Confirmed in the app (after a pack): the rim of a platform with a missing corner or side block is level.
- **O6. Missing wall blocks** (built 2026-12-17; see History):
  - code:
    - new `Internal/Generator/Map/Realizers/MissingWallBlocks.cs`: `TryGetRimWall` and `TryGetEndWall` give the wall a gap stands in for at a free rim and at a free wall end; `MaxRunBlocks`, `MaxEndBlocks`, `Reach`, `EndReach`;
    - new `ThinnestPanel.cs`, shared with `MissingBlocks`;
    - `NotchFillers`: an edge's stand-in lies on whichever of its planes has no panel; `EdgeArms.NeededSearch` says which search it takes; `VertexFaces` holds the stand-ins of all six edges; source boxes grow by what was searched;
    - `MapRealizerPlaceholder`: no change in logic;
  - docs: MAP-NOTES D7, `UNDERTAKING_02.md` and `UNDERTAKING_03.md` (notch fillers);
  - tests:
    - `HousePlan` (helper): houses from wall and slab faces, turned, with gaps open or cut by holes, and random ones;
    - `MissingWallBlocksTests`: the twelve cases and 50 more, each in 8 variants and asked at every edge; mixed thicknesses, ties, reach;
    - `NotchFillersTests`: exact boxes; slab outlines equal to the whole house's beside gaps, without a post at an open corner; the canopy; source boxes; on random houses every core is covered, nothing overlaps, and no face change outside a filler's box affects it;
    - `MapRealizerPlaceholderTests`: wall blocks cleared, restored and holed, a change at a wall end's foot at every height against the chunk borders, and random edits across chunk borders equal a full realization;
    - mutations: 43, over the run and wall end rules, the stand-in, the boxes and the early exits.
  - Confirmed in the app (after a pack): nothing to see until a builder leaves wall blocks open; a hand-made passage has a flush lintel and threshold.
- **O7. Holes in a wall beside another wall** (after O6; built 2026-12-17):
  - code:
    - `MissingBlocks`: `TryGetSlab` is `TryGetPanel`, with the plane's normal as a parameter, sides by `GetU`/`GetV`, the height limit on wall planes; its names and docs no longer speak of slabs only;
    - `HoleSides` (new): O6's rule for the sides of holes at a post, moved out of `MissingWallBlocks`, on any plane;
    - `NotchFillers`: `EdgeSearchCells` grows along Z for every edge; `EdgeArms.NeededSearch` and `WithStandIn` ask the hole sides and the area rule at wall ends and steps; the early returns in `ForEdge` and at vertices compare thicknesses; docs of the class (gaps, dependencies);
    - `GapFaces` (new): the small helpers the searches share (stepping to a neighbouring position or edge, reading a panel);
    - no change in `MissingWallBlocks`' rules, `OpeningFillers`, the realizer or the data format.
  - docs: MAP-NOTES D7, this section's "Not covered" in O6.
  - tests (first):
    - the table above, in all 48 orientations (`TurnedMap`), with open faces and holes; each block of a gap gets the same answer;
    - `HoleSidesTests`: 14 scenes in all orientations, asked at every edge; wall holes stay rectangles, with panels of two thicknesses too;
    - four slabs round a vertex, one of them thicker, in each quarter;
    - `MissingBlocksTests`' plans also on X and Y planes, the height limit included; results on slabs stay as they are;
    - steps of two slabs and of two walls, with and without the panel across them;
    - an open corner stays without a post; O6's cases stay as they are;
    - random houses: every core covered, no overlaps, and no face change outside a filler's source box affects it; `Cells` of fillers that searched at a step;
    - `MapRealizerPlaceholderTests`: a hole in a wall at the house's corner cut and removed at every height against the chunk borders equals a full realization;
    - mutations: 33, over the order of the searches, the side kinds, the limits, the thickness comparisons and the source boxes.
  - Seed sweep against the build before: 10000 levels, every map figure identical, no errors or warnings.
- **O8. One gap rule for every plane, and wall colour beside gaps** (after O7; built 2026-12-17):
  - code:
    - `PanelOutline` (new): the step along a free outline, on any plane, counting crossing panels on both sides or one;
    - `GapRuns` (was `MissingWallBlocks`): the run rule on any plane, the wall end rule, `TryGetWallBeside`;
    - `HoleSides`: uses the same step; `GapFaces`: both limits;
    - `NotchFillers`: one order of searches for a wall's free edge; colours beside slabs; larger source boxes;
    - no change in the data format, the public API or the realizer.
  - tests (first):
    - `PanelOutlineTests`: every kind of step in 48 orientations;
    - `GapRunsTests`: O6's cases; 13 gaps on every plane, asked at every edge; the wall beside a gap;
    - `NotchFillersTests`: both notches of the picture whole in 48 orientations; finishes in 12 plans; O7's table;
    - `MapRealizerPlaceholderTests`: edits at the far ends of such gaps at every height against the chunk borders equal a full realization;
    - mutations: 32.
  - Seed sweep against the build before: 10000 levels, every map figure identical, no errors or warnings; 1000 levels compared piece by piece with their finishes, identical.
- **M1. Custom feature dimensions** (built 2026-12-17; see History):
  - **Step 1, generator:**
    - `LilFeature` and `LilFeatureSpec`: the outer box; the binary format;
    - `MapRules`: `IsValidFeatureOuter`, `FillsBox`; the inner box is checked against the outer one;
    - `DrawnFit`: the fit of stairs and ladders by the outer box, `VisibleFlightWidth`; one `DrawnBox` replaces the copies in the editor, the validator and `FeatureFitRules`;
    - the codes `MapFeatureOuterInvalid` and `MapFeatureWidthTooSmall`;
    - new `Builders/Parts/FeatureSizing.cs`;
    - the placeholder's stairs and ladder, and their pieces;
    - docs: `GENERATOR.md`, MAP-NOTES, `UNDERTAKING_03.md` (pieces by key);
    - tests:
      - every invalid outer box, refused by the editor and reported by the validator; defaults; round trip and copy;
      - the fit of narrowed stairs by one wall, between two and without any, heading N and E; ladders on all four sides, in a corner, in a shaft too small for them, and without a size;
      - the row beside narrowed stairs is free for furniture, a reservation, a path and a second flight;
      - the width check at its limit, clipped by either wall, for a `UTurn`, and with other options;
      - `FeatureSizing` on hand-made walls; piece positions and scales;
      - every placeholder climb is drawn inside its cells and starts at its wall's surface.
  - **Step 2, editor app** (package 0.0.34):
    - `LadderLayout` takes width and depth from the piece's scale, in metres; rails stay 0.05 m thick and 0.1 m off the wall, and shrink only in a ladder too small for that;
    - stairs and the piece reader need no change in logic, since they take any size from the scale;
    - the inspector shows the outer box (checked);
    - tests for all of these.
  - To confirm in the running app: stairs by the thick wall start at its surface and end at their cells' edge; the ladder looks as before.

## Done when

- `dotnet build` and `dotnet test` pass in both repositories, and the seed sweep runs clean.
- Entities can stand on other entities' surfaces, in chains of any depth: the editor and the validator enforce the rules, removal cascades, and the format round-trips.
- The placeholder room shows books and vases on its tables and books in its bookcase compartments in the editor app, resting on their surfaces, and from S3 piles of books.
- No body is drawn into a wall or slab, and builders can ask how much room is above a surface.
- Stairs carry a shape, and the validator checks their boxes against the rise; the placeholder room sometimes has stairs or a ladder onto its roof, shown in the editor app.
- Paths between doors are kept clear in the placeholder room.
- Grid entities that opt in share cells exactly, mounts rest by the contact rule, and the placeholder room shows several pictures on one wall face.
- No drawn thing clips into another or shows through a wall, and stairs fit a 1 m corridor between thin walls. Conflicts between drawn things are decided by their boxes; `Exact` is gone. The seed sweep's run time is compared with G1's.
- No drawn spill closes a doorway, a path or a stairs approach: reservations keep their boxes clear of drawn things.
- Pictures and carpets are drawn clear of the walls beside them, or clip only as far as their inner box allows.
- Nothing is drawn more than 1 mm into a door's or window's frame, carpets included, and the editor app draws frames as far out of the wall as the map says.
- A builder can try a feature spot without exceptions, and `AddFeature` refuses exactly what `FindFeatureConflicts` reports.
- Door and window pieces stop at perpendicular boundaries, insets reach past them, and no recess is left beside a trimmed opening.
- An opening with no glass, or too small for the player to walk or crawl through, is a validation error; a wide window and a double door count as one.
- A wall's top or foot stays level with the platform's rim along a missing block, and along gaps of up to 4 blocks mostly enclosed by slab.
- Rims, thresholds and wall ends stay flush along gaps of up to 4 missing wall blocks, round an open corner too, where no post is added.
- O7: a hole of up to 4 blocks (3 high) in a wall beside another wall leaves no notch, at any height, two slabs or walls of different thickness stay level beside a missing block, and a hole where a floor and an inner wall meet stays a rectangle.
- O8: walls and slabs are filled by the same rule beside a gap of up to 4 blocks (3 high), however deep it is and round corners too, and no strip of floor or roof shows in a facade beside a hole.
- Stairs and ladders have a drawn size in metres; placeholder stairs run from their wall's surface to their cells' edge, and stairs too narrow to walk on are an error.

## Open questions

- None.

## History

- 2026-12-14: created to hold map work that can be done before 04. Stacking moved here from `UNDERTAKING_05.md` (decided there 2026-12-13 and 2026-12-14). Added in the move: the `EntityFootprint.Slots` overload, the realization rule for carried pieces, and the placeholder demo.
- 2026-12-14: stacking made to fit shelves: a surface is a box, the compartment where things may stand (flat: open above); items on one support share the slots above it; a type-table check for surfaces (`MapEntityTypeSurfacesInvalid`); a debug bookcase in the demo, drawn as an open shelf by the editor app. Non-goals added: hanging items, closed storage, non-rectangular surfaces.
- 2026-12-14: rest faces: a type lists the faces of its box a carried item may rest on (`LilEntityType.RestFaces`, default `Bottom`, `None` = never carried), replacing "upright relative to the support"; so a book may lie or stand while a vase only stands. The pose is reported as `MapEntityNotOnSurface`; the type check is renamed `MapEntityTypeStackingInvalid` and covers rest faces. Demo books lie or stand.
- 2026-12-14: part B added (phase B1): bodies clear of boundary thickness, checked on the drawn box (`MapEntityHitsBoundary`, the realizer's offset shared), and the headroom query `FindSurfaceHeadroom`, prompted by a degenerated storey 1 cell high where a table fits but nothing on it does. Stacking states that the placement rules cover a carried item's whole box.
- 2026-12-14: phase S3 added: stacks of any depth (a support may be carried; compartments below cap what stands above; removal up the chain; the root's offset), and surfaces per rest face (`LilEntitySurface.Face`): a support offers the surfaces of the face it rests on, and a root mounted on a floor or a ceiling rests on the face turned toward it. S1–S2 now name the root (at one level, the support) in shared slots, claims, the `Slots` overload and realization, so S3 only lifts the limit. Non-goal "more than one level" removed; the demo piles books.
- 2026-12-14: stair shapes (R1) and walking paths (W1) moved here from `UNDERTAKING_05.md`, chosen by the user among its standalone parts (`NodeAllotment` stays in 05). Stair shapes gain concrete rules (`MaxRiser`, `Tread`, the arrival cell per shape, `MapFeatureShapeInvalid`, `MapFeatureRiseUnfit`, `StairRules`); `PathKeeper` gains its design (walkable cells, a tree of shortest routes, one reservation per run) and joins the placeholder's doors.
- 2026-12-14: R1 gains a placeholder demo: rooms with a side of 7 or more sometimes get a straight staircase onto the roof (no passage, no railing), kept clear by a `reserve.clearance.stairs` reservation bound to it, realized as a `debug.feat.stairs.straight` piece and drawn by the editor app as steps, so a feature can be tested in the editor before 05.
- 2026-12-14: R1's demo gains a ladder: a room without stairs, 5 × 5 or bigger, sometimes gets a 1 × 1 × 3 ladder against a wall with a `Hole` (no trapdoor) above it in the roof slab, never both stairs and a ladder; kept clear by `reserve.clearance.ladder`, realized as `debug.feat.ladder` (a `Hole` gets no piece) and drawn by the editor app as rails and rungs.
- 2026-12-14: S1 built. Refined while building: a missing or removed support is a reference error (`ArgumentException`, stage 2); `MapEntitySupportInvalid` gains "support in another space", stops the later checks and makes the entity claim nothing; a carried entity's footprint needn't cover its anchor (an item on a surface at a grid plane covers only the cell above); the exact overlap compares only `Body` items. Surfaces are a `List` in the map data, like other nested lists.
- 2026-12-14: S2 built in the library (the editor app's part waits for a pack). The demo rolls each of a surface's `MaxItemsPerSurface` items with chance `SurfaceItemChance` (0.5) instead of a count of 0 to 2 (user decision); an item's anchor is clamped into its support's footprint. `StackingRules` gains `RestRotation`, `Faces` and `TurnedBounds` for builders. 03's "Pieces by key" gains the bookcase, book and vase rows.
- 2026-12-14: S2's editor-app part built: `DebugAssetCatalog` knows the bookcase, book and vase; `EntityPieceData` carries the type's surfaces; the new `ShelfLayout` draws any type with a surface below its top as an open shelf (back and sides around the compartments, a 2 cm board under each surface, no facing tab). The inspector shows `support`, `surfaces` and `restFaces` with no change (tested).
- 2026-12-14: S2 confirmed in the app (a table with a book on it).
- 2026-12-14: B1 built. The placeholder bookcase narrowed from 0.9 to 0.8 m (user decision): at 0.9 m it stood 0.05 m from a corner's side wall, inside the wall's half-thickness, so the new rule refused it. Refined while building: `EntityPlacementRules.CheckPlacement` takes the entity's root (the drawn box needs its offset); `FindSurfaceHeadroom` refuses a carried support with `ArgumentException` until S3; test fixtures that stood 0.05 m from a wall or reached into a slab were corrected (the rule found them).
- 2026-12-14: B1 in the editor app: package 0.0.26; no code change (the bookcase is drawn from its type, issues are shown by code), only `ShelfLayoutTests`' copy of the bookcase narrowed to 0.8 m.
- 2026-12-14: S3 built. Refined while building: which way is up lives in a new internal `SupportFrame` (resting face, rest frame, compartment cap), shared by the rules, the headroom query and the placeholder; `StackingRules.PoseProblem` takes the map (it reads the chain below); `LilEntitySurface.Face` is a third positional field defaulting to `Bottom`, serialized as one byte; the placeholder piles with `PileItemChance` (0.5) per level, and skips a spot whose pivot rises past its support's cells (a book standing on a book: its anchor must be a footprint cell of the support, and its position must lie in the anchor cell).
- 2026-12-14: a carried entity's position must lie in its own footprint instead of its anchor cell (user decision): with both rules, a book standing on a lying book just under a cell plane had no valid anchor (`img/carried-anchor-conflict.svg`). The placeholder's workaround is removed; `MapEntityPositionOutsideAnchor` covers both forms.
- 2026-12-14: contact-area rule (user decision): an item on an open surface needs 80% of its face in contact on it (`StackingRules.MinContactFraction`) instead of lying wholly inside, so it may overhang and turn freely; compartments stay strict. Centre of mass is ignored; the pile depth limit stays a placeholder constant (`MaxPileDepth`), not a rule. The placeholder adds a twist of up to ±20° and samples overhanging spots; `SurfaceItemTries` rises from 4 to 6.
- 2026-12-14: G1 designed (exact placement on cell surfaces), after the user asked whether cell faces could be surfaces like an entity's: a type flag `EnOccupancy.Exact` opts into exact sharing, so default data keeps the slot rule; the bed beside a thick wall turned out to be legal already, so it needs only a builder nudge. Do not execute without an explicit command.
- 2026-12-14: G1's placeholder gets one thick wall (user decision): one of its four walls, by a seeded draw, is 0.5 m thick; the others stay 0.15 m.
- 2026-12-14: G1's low mount contact gets its own code, `MapEntityMountContactLow` (user decision), instead of widening `MapEntityMountUnsupported`: the two have different causes, fixes and subjects, and features use the latter.
- 2026-12-15: R1 built in the library (the editor app's part waits for a pack). Refined while building:
  - the climb comes before the windows, not after: a stairs spot needs 5 window-free columns on its wall, about 0.65⁵ ≈ 12% per spot after the windows, so stairs would almost never appear. The windows skip the columns beside the climb instead;
  - "too low" follows from the arrival cell, which the box defines, so it shows as "no floor at the arrival" (`MapFeatureRiseUnfit`); the only height check left is that a `Straight` has at least 2 layers (`MapFeatureShapeInvalid`). Lengths are checked against the rise as designed;
  - the climb reservations are full cells up to `ClearanceInset` under the ceiling, so they claim the wall faces beside the climb but not the roof slab with the hole; `MapRules.YawTowards` turns them and the stairs piece;
  - `MapFeatureShapeInvalid` and `MapFeatureRiseUnfit` follow `MapFeatureMountUnsupported` in `EnIssueCode`; `LilFeature.Shape` is one byte after `Mount` in the binary format.
- 2026-12-15: R1 and S3 in the editor app, on package 0.0.28: `DebugAssetCatalog` knows `debug.feat.stairs.straight` and `debug.feat.ladder`; a new `FeaturePieceReader` checks the feature and the scale (a key over another kind of feature is broken); `StairsLayout` draws solid steps and `LadderLayout` rails and rungs; `ShelfLayout` uses only surfaces for the `Bottom` rest face (S3). U-turn and spiral keys stay unknown until a builder emits them.
- 2026-12-15: R1 confirmed in the app: placeholder rooms sometimes get stairs or a ladder onto the roof.
- 2026-12-15: W1 built. Decided with the user: a type has one box, so each path run size gets its own type, `reserve.path.len<L>.z<H>` (first `len<L>.rows<R>`; renamed by the user, since R is a height along Z; `len` kept over `l`, which reads like `1`), made on first use; one reservation per run, as D11 says. Refined while building: a run also breaks where the column height changes; each target searches toward the network (Dijkstra over cell and heading, cost cells then turns); the climb's target is its approach cell (`RoomClimb.Approach`); routing reads the editor's occupancy index (`IsVolumeHeld`), so it uses exactly the slots `AddEntity` checks; the spawn takes the free floor cell nearest the centre, since a path may cross the centre; the user asked that it always be placed, so a cell that refuses its drawn facing is tried facing north (turned 45° beside a wall it claims the wall's face). The seed sweep runs clean; mean entities 14.2 → 15.1 (the paths), mean pieces unchanged (219.9 → 219.8).
- 2026-12-15: the ladder's clearance shrinks to its column (user decision): a ladder is thin and stands against its cell's wall side, so a climber fits in its cell, and the path to its approach keeps the cell in front clear. The spot rule is unchanged (neither the column nor the approach in front of a door). `PathKeeper` adds no run for a target already on the network.
- 2026-12-15: G1 planned with the user: the nudge re-anchors to the footprint cell holding the moved pivot instead of giving up (the placeholder's 2-cell table has its pivot on the plane between its cells, so about half its nudges would fail); the contact rule is projection only (the face turned most toward the mount, projected onto its plane; no flatness check, so a tilted crate on the floor passes); stairs by a thicker wall shift off it, like the ladder (this also ends the 0.075 m clip at 0.15 m walls).
- 2026-12-15: G1 built in the library (the editor app's part waits for a pack). Refined while building:
  - the contact check is skipped after a footprint problem or `MapEntityBlocksOpening`, not only after `MapEntityMountUnsupported`;
  - a picture group counts as one wall item toward `WallItemCap`;
  - items placed with a reservation are not nudged (the reservation must fit as drawn); furniture without one, and the spawn, are;
  - the thick wall is drawn before the doors, so the room's other draws keep their order;
  - the floor furniture weights take types with `Body` and without `Surface`, since `Exact` makes an equality test on the occupancy miss the wardrobe;
  - the bed of the design is the placeholder's 2-cell table in the tests;
  - the stairs keep their full width (user decision, after a first version also narrowed them to stay inside their box): they reach up to half the wall's thickness past the box's open side; that part may clip into furniture in the next column or, between two walls, into both walls, which is accepted for now (user decision): nothing refuses or moves the furniture, since the stairs' box is still their own column;
  The seed sweep runs clean; mean entities 15.1 → 16.5 (picture groups), mean pieces 219.8 → 221.2.
- 2026-12-15: C1 designed (drawn boxes), from the user's proposal after G1's two clipping tests: everything drawn has an outer box, shifted off level geometry, and an inner box, how far it may clip into it when shifting isn't enough; clipping into other drawn things or through a wall is never allowed. Decided with the user: a drawn box may leave its own cells, so drawn things get their own overlap test; entity types store an inner box; any box that fits is shifted minimally, touching a wall or not; features get the same two fields as entity types, since more kinds of feature will come. Decided in the design: reservations take no part in the drawn-overlap test, so they keep their cell meaning. This supersedes G1's "accepted for now" clipping. Do not execute without an explicit command.
- 2026-12-15: C1 drops `EnOccupancy.Exact` (user decision, after asking whether it was still needed): once drawn boxes are tested against each other, a per-cell slot rule relaxed by a flag says the same thing twice, so G1's exact test on drawn boxes decides every pair of drawn entities, with a flat-under-body allowance. Slots stay for lookup, reservations, walking paths and openings. Two small items may now share a cell.
- 2026-12-15: C1's lookup refined, after the user asked about large entities: a large entity is found through any of its footprint cells; the one-cell growth holds because a shift is under half a cell; the index keeps several holders per slot; carried entities are found through their root, since they hold no slots over it; a turned entity's footprint only adds candidates.
- 2026-12-15: C1 reviewed against the code it replaces. The fit reads only the footprint's sides, so B1's test stays as a final check on the drawn box over its drawn cells (a T-junction past the spill, a wall only the spill cell has), and carried entities get that check with their root's shift. Spill cells also obey the opening rule, and mount contact is measured on the drawn box. A side next to an unusable cell is a limit at its plane. Only bodies and stairs are fitted; non-bodies keep the mount offset. The mount axis is fixed flush and only checked. Boxes grow to wall surfaces, not planes. Entity against feature is decided by the entity's footprint, not by where the overlap lies. A map broken by later geometry still realizes. `FindSurfaceHeadroom` reads the new shift. `PlacementNudge` is removed, since the shift does its work.
- 2026-12-15: feature against feature moves into C1 (user decision): features whose drawn boxes overlap are refused (`MapFeatureHitsFeature`, from `AddFeature` and the validator). A feature's drawn box is defined: stairs, their box shifted across by their fit; other kinds, their box. Rejected: making a neighbouring feature's cells a limit of the fit, which would avoid the overlap, but then adding a feature could move or invalidate stairs already placed.
- 2026-12-15: flat under body holds on any mount plane (user decision), not only on floors: the slot rule it replaces never let a body claim the face of its own mount, so a flat picture behind a wall cabinet was already allowed, and C1 keeps that meaning. Only G1's `Exact` test refused it.
- 2026-12-16: C1 built in the library (the editor app's part waits for a pack). Refined while building:
  - `AddFeature` refuses `MapFeatureTooNarrow`, `MapFeatureHitsFeature` and entities its drawn box hits with `InvalidOperationException`, like its other map-state refusals, not `ArgumentException`;
  - on a mounted entity's mount axis the limiting face is the side away from the mount (the mount side is fixed flush, so only the far side can limit);
  - a grid body's box is grown toward walled sides but never toward its own mount, so a lamp doesn't swallow a carpet under it;
  - the spill checks (cells, openings) and mount contact run only when the footprint fits and the fit is feasible, so one cause gives one issue;
  - the overlap cell is the cell holding the centre of the two boxes' intersection; the candidates come from the drawn cells grown by one cell, not the footprint, so a spill is found too;
  - entity against feature skips a carried entity whose root's footprint meets the feature's box (its own footprint may poke into the stairs column while the chain stands beside it, which must still be tested);
  - the placeholder stairs' inner box is 0.5 m wide, not 0.8 m: the top layer of their box (the hole in the roof) has unowned cells beside it, so there the stairs can't shift off a wall and must clip; 1 m less the 0.5 m thick wall fits between any two of the room's walls;
  - an infeasible feature can't reach past its own column (its hard limits stay within it beside walls, and a free side always leaves room), so leaving it out of the overlap tests changes nothing in practice; the rule stays for clarity.
  The seed sweep runs clean; mean entities 16.5 and mean pieces 221.2, unchanged. Mean generation time 9.29 → 12.79 ms (+38%), allocations 25.8 → 31.8 MB per run (+24%): `FindEntityConflicts` now fits every candidate. No cache yet (user's decision).
- 2026-12-16: C2 designed (reservations against drawn boxes), after the user showed that C1's spills can close a doorway: in a 3-cell corridor with 0.9 m side walls, two wardrobes beside the doorway, 0.2 m off its wall, are each pushed 0.45 m into the door clearance and leave it 0.1 m; C1's spill-opening rule catches only the flush case. Decided with the user: a spill may not enter a reservation's box, tested only outside the entity's own cells, so the slot rule keeps its meaning inside them and the reservation's inset is the tolerance; features count too, and the placeholder routes around them (`PathKeeper` treats a spilled-into cell as unwalkable, stairs spots that would spill into a door clearance or cut off the walkway are skipped); no door swing data for now, since the reservation keeps the space. This supersedes C1's "reservations take no part". Do not execute without an explicit command.
- 2026-12-16: C2 built (library). As designed, with these refinements found while building:
  - `ReservationRules` (internal) holds the spill test; `DrawnOverlapRules.Participant` carries its own cells and its drawn box before growth, so the reservation test reuses the C1 fit. The editor and the validator look up reservation holders only when a drawn box leaves its own cells (most entities never spill).
  - The placeholder adds no stairs-spot rule for now, because its own layouts never put a reservation in the stairs' spill row. That holds for the placeholder only; the general guarantee is the editor's refusal, which every builder must handle (the C2 design's bullet is rewritten above). This also corrects C1's note that the stairs can't shift off a wall: the fit doesn't limit them to the plane on the room side, so off the thick wall they are pushed to its surface, 0.25 m into the room; `PathKeeper` routes around that, and without its walkable test placeholder rooms failed to join their paths.
  - `PathKeeper` caches the spill test per cell for one `Join`.
  - A validator test with the reservation at the lower id was added after a mutation (validator holder lookup off) survived; every planned mutation is now caught.
  The seed sweep runs clean, with the same suspicious row as C1; mean entities 16.5 and mean pieces 221.2, unchanged. Timing on the same machine and day, C2 checks switched off vs on: mean generation 14.35 → 15.08 ms (+5%), median 11.26 → 11.90 ms; allocations 32.1 → 32.9 MB per run. (C1's 12.79 ms was measured on another day; today's C1-equivalent is 14.35 ms.)
- 2026-12-16: C3 designed (`FindFeatureConflicts`), after the user pointed out that C2's "no stairs-spot rule needed" rested on the placeholder's room sizes: other builders will make other layouts, so each needs to ask before adding a feature, and the only way today is catching `AddFeature`'s exception. The query mirrors `FindEntityConflicts` (validator codes, fixed order, no map change), and `AddFeature` is rebuilt on it so the two can't disagree. Do not execute without an explicit command.
- 2026-12-16: C3 built (library). As designed, with these refinements found while building:
  - `MapFeatureTooNarrow` names the limiting face only when the fit knows it, else it has no subject.
  - The entity and reservation hits are merged in one id-ordered list, so a reservation added before an entity comes first (a test pins both orders).
  - The placeholder spot lists now take the editor and the space id. Without walls, `LadderSpots` keeps no spot (a ladder needs something to hang on), which the old prefilters didn't know.
  - Validator agreement for the fit codes was already covered by C1/C2's "added later" tests; no new ones were needed.
  - Every planned mutation is caught.
  The seed sweep runs clean, with the same suspicious row; mean entities 16.5 and mean pieces 221.2, unchanged. Mean generation 13.91 ms (C2's 15.08 ms was measured in a slower run the same day; the query adds one fit per candidate spot, a handful per room).
- 2026-12-16: the editor app moved to package 0.0.30 (G1–C3). It draws the thick wall (`debug.geo.wall.thick`) as a wall and the small pictures (`debug.ent.picture`), and its debug overlay shows each reservation's box (C2) instead of whole reserved cells. Drawn boxes and stairs shifts come from the pieces, so the app needed nothing else; it doesn't use `FindFeatureConflicts` yet.
- 2026-12-16: opening pieces trimmed where perpendicular boundaries cover them (user request: a corner window beside the thick wall looked partly walled over from outside). New engine-neutral `OpeningTrims`: each edge of an opening's rect is cut back by half the thickest face on the plane through that edge, over the rect's rows, in the cell layers on both sides of its plane; the placeholder realizer moves the pivot in by the min trims and shrinks the scale by both. User decisions: every boundary counts, thin ones too (a 0.15 m wall trims 0.075 m); width and height are both trimmed; a doorway's bottom is not, since its threshold (`PlaceholderRoom.DoorThreshold`) handles the floor. An opening's piece now depends on the cells owning those edge faces (`OpeningTrims.DependencyCells`), so a wall or slab edited next to it redoes it. `Inset` margins stay measured from the rect.
- 2026-12-16: opening insets made truthful after the trims (user question: "shouldn't the inset be adjusted?"). `Inset` stays the clear area measured from the rect, so it must reach past what perpendicular boundaries cover; the placeholder's door threshold already worked that way. `OpeningTrims` moved to `Internal/Generator/Map/` (a shared rule, not a realizer part). `PlaceholderRoom` now insets windows by trim + `WindowInset` on every edge and doors by trim + `DoorInset` at the sides and top (bottom: `DoorThreshold`), so a corner window by the thick wall has 0.3 m there. New validator warning `MapOpeningInsetCovered` (user decision): an inset margin below its edge's trim; holes (no frame) and a doorway's bottom (the threshold may lie below the higher floor by design) are skipped. Correction to the entry above: the editor app did need a change. It drew the frame from the rect's size at the trimmed pivot, so a trimmed window reached into the next wall. Its `OpeningPieceReader` now reads the piece's size and rebases the inset onto the piece (inset − trim, clamped at 0).
- 2026-12-17: the trims and insets (the two 2026-12-16 entries above) written up as phase O1, with the design section "Opening trims and strip fillers" and its picture. The picture showed a recess outside a corner window: the trim is the maximum over both sides of the wall, and no notch filler covers the uncovered side. O2 designed to close it with separate strip fillers, not by growing the neighbouring notch filler, to avoid z-fighting (user decision). Two openings meeting at a corner share a square; the lower id fills it. `OpeningTrims` will also ignore faces cut by a hole. Do not execute without an explicit command.
- 2026-12-17: O2 built (user command). New engine-neutral `OpeningFillers` (next to `NotchFillers`) gives an opening's strip fillers. `MapRealizerPlaceholder` appends them after the opening's piece, with filler keys and source `Opening`. `OpeningTrims` ignores faces cut by a hole. Picture regenerated: the corner plan shows the strip filler. Tests: `OpeningFillersTests` (15), five realizer tests, including completed maps over 20 seeds where no strip filler overlaps a filler, opening piece or face panel. A hole case in `OpeningTrimsTests`. Mutation checks: every planned one caught. "No splits at grid lines" survived at first, so a finish-per-row test was added. Library: build clean, 4132 tests passed. Seed sweep: no errors or warnings, mean pieces 221.2 → 224.0, entities 16.5 unchanged. The editor app needs no change. Seeing it there waits for a pack.
- 2026-12-17: O3 designed (user request: an error when the useful part of a door or window is too small; a window must not be all frame, a door must let the player through, and a window may be part of a wide window). User decisions: every passable kind is checked, Doorway and Arch at a walking size, Hatch, Vent and Hole at a crawling size; the thresholds live in `CnfValidMapOpt`; a run of joined openings counts as one for every kind, so joined doorways are a double door. The clear span is the rect less `max(inset, trim)` per edge; inner joints ignore insets but split at a perpendicular boundary. Do not execute without an explicit command.
- 2026-12-17: O3 built (user command). `CnfValidMapOpt` gained the four opening minimums. New `OpeningClearance` gives runs of joined openings and their clear size. `MapObjectChecks` reports `MapOpeningTooSmall`. While planning, the user decided that one-row doorways and arches are crawlspaces, so the one-storey `Passages` fixture stays valid unmodified. One existing test (a doorway left 0.1 × 0.2 m clear) now expects the new error (user decision). Tests: `OpeningClearanceTests` (9), 20 validator tests in `MapObjectChecksTests.OpeningClearanceTests`, and option tests. All 7 mutations caught; the tolerance mutation needed a boundary test first. Library: build clean, 4171 tests passed. Seed sweep: no errors or warnings, entities 16.5 and pieces 224.0 unchanged. The editor app needs no change.
- 2026-12-17: O4 built (user request: fix `NotchFillers` counting hole faces as panels, left out of O2). `Arm.At` gives a face cut by a hole no thickness, so a hole counts as a missing face. Tests: four new `NotchFillersTests`, holes in the random coverage configurations, a realizer test cutting and removing a hole beside a wall, and the completed-map overlap check broadened from strip fillers to every filler. Mutations: all three caught. Library: build clean, 4176 tests passed. Seed sweep: no errors or warnings, entities 16.5 unchanged. Mean pieces fell from 224.0 to 223.7, not up as expected: the placeholder's roof hole lies by the outer wall, where the roof is on one side only. Counted as roof, the hole face made the wall top an L corner with a filler; counted as missing, the wall just ends there. The editor app needs no change.
- 2026-12-17: O5 designed (user request: a platform with a missing corner or side block has a notch along the wall under it). User decision: a single missing block is always filled. Running `NotchFillers` on a 3 × 3 platform confirmed the notch for missing faces, holes and walls standing on the platform, and the same kind of gap at a slab rim over a missing wall block. The rule looks at the missing area instead of the wall's length, and was tried as a prototype on sixteen plans; trying them changed the single-block test, which had missed a corner block whose one wall runs on past the platform. How far larger gaps are filled, mixed slab thicknesses, holes and rims over missing wall blocks are open questions 1–4.
- 2026-12-17: O5's questions answered (user decisions, all as recommended): gaps of up to 4 blocks with slab on at least half of their sides are filled, all or nothing; the thinnest slab round a gap gives height and finish; holes count like missing blocks; slab rims over missing wall blocks are left to a later phase, noted as O6.
- 2026-12-17: O5 built (approved plan). New `MissingBlocks`; `NotchFillers` takes a stand-in slab at free wall tops and feet; the placeholder realizer tests each filler's own box and scans X faces too. Two details changed from the design: the search reaches 4 cells, not 5, since a full pocket fails without reading the next position's sides; and the source box grows only for fillers that searched, so existing redo areas and tests stay as they were. No existing test was changed. Tests: 55 new. Four of 23 mutations survived at first (the boxes of vertices and of edges whose end searched, the reach, the corner's finish), which led to the test that no slab change outside a filler's box affects it; all are caught now. Library: build clean, 4231 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings; mean generation time 14.5 ms before and 14.6 after, within the spread between runs; entities 16.5 unchanged; mean pieces 223.7 → 224.3: 2050 maps gain 2 or 5 pieces, where the roof hole lies by one outer wall or in a corner. The editor app needs no change (its tests pass).
- 2026-12-17: O6's cases collected (user request: picture the issue and think through cases, without building it). Twelve cases computed with `NotchFillers`; the fault turned out to cover thresholds and wall ends, not only rims. O5's rule turned onto wall planes misses the corner passage; a rule following the rim handles all twelve in a prototype. Nothing is decided.
- 2026-12-17: O6 designed and built (approved plan). User decisions: build it now; gaps of up to 3 blocks; the two-block gates are filled; an open corner, and the canopy's corner between its two blocks, are filled without a post; thresholds and half-closed wall ends stay open questions. Changed from the plan while building: a run that turns a corner needs a straight wall at both ends, not one, since otherwise a one-block balcony at a house's corner would get a wider rim though no wall is missing; and the rim that closes a wall end must belong to the slab on the wall's own side. No existing test was changed. Tests: 64 new. One of 30 mutations survived at first (a wall reaching an inner corner from under the slab); a case was added and all are caught now. Library: build clean, 4295 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings; mean generation time 14.7 ms before and 14.8 after, within the spread between runs; pieces (224.3) and entities (16.5) are the same in every run, as no builder leaves such gaps. The editor app needs no change (its tests pass).
- 2026-12-17: O6's open questions answered (user decisions, after a picture of both answers): thresholds stay filled with the rims, and a wall end with a filled rim only above or only below it is filled too. `MissingWallBlocks` now asks for one filled rim, and for the other end to be level already (a wall across it, or a slab going on outside); a free rim that isn't filled, or nothing at all, still leaves the wall end alone. Two cases that expected the old answer changed with the decision; 16 tests are new (the three pictured scenes, their mirror images, a partition under an upper storey, and the ends that must stay). One of 13 mutations survived at first (an unfilled rim halfway up a wall end); a case was added and all are caught now. Library: build clean, 4311 tests passed. Seed sweep (10000 runs, previous and new build in turn, three times each): no errors or warnings; mean generation time 15.0 ms before and 14.9 after, within the spread between runs; pieces and entities are the same in every run.
- 2026-12-17: M1 designed, and its step 1 (library) built (user request, approved plan). User decisions: placeholder stairs are narrowed beside every wall, not only the thick one; ladders get a size of their own too; stairs showing less than 0.6 m of width are a validation error. Details settled while building:
  - A ladder is fitted only on an axis it doesn't fill, since one without a size of its own could not be moved at all in a 1 × 1 shaft.
  - The width check skips stairs whose shape is undefined or doesn't suit their box (reported on their own), and an undefined ladder mount takes a ladder out of the drawn-box checks.
  - Tests changed: the placeholder test that required spilling stairs now requires every climb to stay in its cells; hand-built features in `DrawnFitTests` and the fully populated map got an outer box.
  - 83 tests are new. One of 43 mutations survived at first (a feature with an invalid outer box still tested for overlaps); a test was added and all are caught now.
  - Library: build clean, 4401 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings; mean generation time 14.7 ms before and 14.8 after, within the spread between runs. Mean entities went from 16.511 to 16.497 and pieces from 224.292 to 224.284, most likely because the freed row beside the stairs changes where paths and furniture go (not traced run by run).
- 2026-12-17: M1's step 2 (editor app, package 0.0.34) built (user command). `LadderLayout` reads width and depth in metres from the piece's scale. In a ladder too small for its rails, a rail takes at most a third of the width, and stand-off, rails and rungs shrink together to fit the depth. Stairs, the piece reader and the inspector needed no change; the inspector's feature list and cell detail show the outer box. Tests: 6 new cases (ladder sizes, narrowed stairs), and the inspector's feature test checks the outer box; all seven mutations caught. All editor tests pass (1265, and 20 of the MCP server). The app itself wasn't started; instead 400 generated levels were laid out with the app's own code and measured: all 122 stairs start at their wall's surface and end at their cells' edge, and all 79 ladders are 0.45 m wide with their rails 0.1 m off the wall, as before.
- 2026-12-17: C4 designed and built (user report: in seed 31958 a picture in a corner was drawn into the window beside it; approved plan). User decisions: an item that doesn't fit is refused, as furniture is; floor and ceiling items are fitted too, not only wall items; carpets may clip to some degree. Details:
  - Two existing tests changed: a painting is now fitted (it still only moves off its mount when clear), and a surface item too tall for its storey gets `MapEntityHitsBoundary` instead of `MapEntityFootprintInvalid` (user decision). A new test keeps the unowned-cell rule covered: a rug pushed diagonally out of a corner.
  - 30 tests are new; all 9 planned mutations are caught.
  - In seed 31958 the picture now ends at the wall's surface. In 500 other levels, 296 of 2011 surface items reached into a wall or slab before, none after.
  - The final boundary check is skipped for an entity drawn inside its own footprint, since its fit already cleared the walls there. It changed no entity or piece count in 10000 levels.
  - Library: build clean, 4431 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings. Mean generation time 16.07 ms before and 16.88 after (+5%; +9% without the skipped check), since surface items are now fitted on every try. Mean entities 16.497 → 16.466 and pieces 224.284 → 224.253, as some spots are now refused.
- 2026-12-17: C5 designed, and its step 1 (library) built (user report: after C4 the picture of seed 31958 was off the wall but still in the window's frame; approved plan). User decision: the library stores how far a frame stands out, instead of the app drawing frames flush. Details:
  - Found while building: an entity may reach over an opening in its own mount by up to 20% (the mount contact rule), so it could be drawn into a raised frame there. It is refused, at that wall or floor; the plan had taken this case for impossible. No placeholder opening is affected.
  - 44 tests are new and none of the old ones had to change its result; all 24 mutations are caught (one only after the test of a picture behind a wardrobe covered both walls).
  - In seed 31958 the picture ends at the frame (y = -3.905), without issues. In 500 other levels, 91 of 2013 surface items reached into a frame before, 31 after: 20 hang on the opening's own wall and reach over its edge by less than the position tolerance (0.01 m), 11 are carpets with an edge 0.02 m under a door's frame, within their clip.
  - Library: build clean, 4475 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings. Mean generation time 15.51 ms before and 14.99 after, within the runs' spread. Mean entities 16.466 → 16.468, pieces 224.253 → 224.255.
- 2026-12-17: C6 designed and built (user report: an overlap of just under 0.01 m is still visible). User decision: a tolerance of 1 mm, and a separate limit for flat items that stays at 10 mm. Details:
  - Found while building: the old flat check already failed for a 10 mm rug at heights such as 100 m and 4000 m, where rounding made it slightly thicker than the limit. The slack fixes that.
  - 18 test cases are new, and the carpet exception is gone from the frame test; all 6 mutations are caught. No other existing test had to change.
  - In the 500 levels of C5's check, surface items drawn into a wall or frame went from 31 to 0, without validation issues. They hold 1989 surface items instead of 2013: 11 pictures, 6 paintings, 6 wall clocks and 1 carpet fewer.
  - Library: build clean, 4493 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings. Mean generation time 14.94 ms before and 15.06 after, within the runs' spread. Mean entities 16.468 → 16.404, pieces 224.255 → 224.197.
- 2026-12-17: C7 designed and built (user request). User decision: lamps, paintings and clocks centred; pictures keep random spots, but not over the edge of a cell with an opening. Details:
  - Found while building: the existing rules already kept pictures off openings in the next cell, so only a test was added for them.
  - 2 tests are new and no existing one had to change; every mutation is caught.
  - In the 500 levels of C5's check nothing is drawn into a wall or frame and there are no validation issues. They hold 1950 surface items (1989 after C6); the random draws changed, so rooms differ.
  - Library: build clean, 4495 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings. Mean generation time 15.86 ms before and 15.71 after, within the runs' spread. Mean entities 16.404 → 16.417, pieces 224.197 → 224.216.
- 2026-12-17: C5's step 2 (editor app, package 0.0.36) built (user command). `OpeningPieceData.FrameProtrusion` carries the map's value to `OpeningLayout`, whose 2 cm constant is gone; a value outside 0 to 0.5 m makes the piece broken, with the reason. The inspector and the MCP tools return whole openings, so `frameProtrusion` shows by itself; a test checks it. Placeholder levels look as before, since their openings carry the same 2 cm.
- 2026-12-17: O7 designed (user request: compare the fillers of floors and ceilings with those of walls, then write the difference up). X and Y, and plus and minus, behave the same; only horizontal and vertical differ. The notch left at a wall end without a filled rim was known as O6's "Not covered"; the steps between two slabs or two walls of different thickness are new. A prototype outside the repository confirmed the design and turned up the early return in `ForEdge` and the height limit. Not built.
- 2026-12-17: O7's first question answered: a gap in a wall beside another wall may be at most 3 layers high for now (user decision). The second question got a picture. Trying it out showed that steps between slabs need larger source boxes; added to the design.
- 2026-12-17: O7's second question answered, and O6 changed with it (user decision, after the picture): the rim rule's limit is raised from 3 to 4 blocks, at any height, instead of asking the area rule at rims too. The search range stays as it was, since it was 4 cells for `MissingBlocks` already. New with a limit of 4: the rim of a 1×1 hole could be filled all the way round where two walls meet at the hole's corner, so a run whose ends meet is never filled. Wall ends stay at 3 high. Tests: 8 cases for 4 and 5 blocks (in line, with a partition, round one and two corners) and for that hole, 6 more than before; three that expected 4 blocks to stay open changed with the decision. Both mutations are caught. Library: build clean, 4501 tests passed. Seed sweep (10000 runs, old and new build in turn, three times each): no errors or warnings; mean generation time 15.96 ms before and 16.01 after, within the spread between runs; every map figure is the same in every run.
- 2026-12-17: the hole where two walls meet changed (user decision, after a picture): instead of leaving it alone, the two sides at the walls' corner are filled, so the hole is a smaller square without a post in it. Each side takes the wall in line with it, not the thinnest, or the hole would keep a step beside walls of two thicknesses. Tests: 4 new, and the hole's case expects the two sides; they failed before the change. All 3 mutations are caught. Library: build clean, 4505 tests passed. Seed sweep (10000 runs, the last commit and the new build in turn, three times each): no errors or warnings; mean generation time 15.15 ms before and 15.12 after; every map figure is the same in every run.
- 2026-12-17: larger holes follow the same rule (user decision): a side of up to 4 blocks that starts where two walls meet is filled. With it, a run round a hole no longer counts as a gap, which also corrects the 1×1 hole against a wall with others crossing at both corners (filled on three sides since O6). Tests: 16 new, 10 of which failed before the change. All 5 mutations are caught. Library: build clean, 4521 tests passed. Seed sweep (10000 runs, the last commit and the new build in turn, three times each): no errors or warnings; every map figure is the same in every run; mean generation time 15.60 ms before and 15.87 after. Since the new build was slower in all three pairs, both were measured again one run at a time (1500 runs, four times each, in changing order): 2.81 and 2.82 ms, so no difference.
- 2026-12-17: O7 built, with the sides of holes in walls added to it (user decision while planning: yes, include them). The area rule and the hole-side rule now work on any plane; the holes of the table are flush in all 48 orientations. Found while building: a vertex under four slabs of different thickness was skipped. One old test changed, as planned (the larger `EdgeSearchCells`). 4599 tests pass, 33 mutations are caught, and 10000 levels are identical to the build before. The seed sweep shows no difference in run time: 15.8 ms per level against 15.7 in parallel, 2.86 against 2.84 one at a time, less than runs of one build differ.
- 2026-12-17: O8 designed and built (user request, after a picture of three differences between slabs and walls): the run rule works on walls too, fillers beside a missing wall take its colour, and the searches share one walker. Changed from the plan while building: the run rule is asked last, not first, or it would have overridden O5's thinnest slab. Old tests changed, as planned: colours at a passage, thicknesses round a corner, the order at a hole side, three rows of O7's table and source boxes (also in the room corner and filler order tests). 4649 tests pass, 32 mutations are caught. Generating many levels at once takes as long as before. One at a time it takes about 0.06 ms (2 %) longer per level, 2.93 instead of 2.87 ms, all of it for the colour question; reading fewer faces for it gave no measurable gain.
- 2026-12-27: the opening rule for drawn boxes and the frame's volume count the real outline of an opening instead of its whole faces (05, P2.1b).
- 2026-12-27: hung things may share a face with an opening: `DrawnFit` ignores the frame in a thing's own mount, and mount contact subtracts the outline (05, P2.1b).
- 2027-01-01: entities can be held as well as stand on something (user's decision), for paper on its holder: `LilEntity.Hold`, `LilEntityType.Holds` and the code `MapEntityHoldInvalid`; the rules are under Holding in `MAP-NOTES.md`. One link for both ways (`Support`), so that roots, removal and drawing needed no change. Rejected: a surface on the bar of the holder, since a wall thing has no `Body` and a round bar no flat place; and the roll as a moving part, since it is then no thing of its own that can be taken.
