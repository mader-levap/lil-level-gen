# UNDERTAKING_03a: Map work before 04

This undertaking collects self-contained map-layer work that needs no theme catalog, so it can be built before `UNDERTAKING_04.md`. Each part has its own phase letter. Stacking comes first, as phases S1–S2, then bodies clear of boundary thickness, B1.

Design background:
- `MAP-NOTES.md` D10 (entity types and collision) and D12 (object links);
- `UNDERTAKING_05.md`: its decision 13 and open question 8, where stacking was decided.

---
## Status

- Designed 2026-12-14; stacking moved here from `UNDERTAKING_05.md`. Do not execute without an explicit command.
- Stop after every phase.

## Goals

- **Stacking:** things stand on furniture, such as a lamp on a nightstand or keys on a table.
- **Shelves:** one prop carries things on several boards, each compartment limited in height.
- **The placeholder room shows it:** small items on its tables and in a bookcase, visible in the editor app.
- **Bodies clear of boundaries:** entities are never drawn into walls or slabs, which matters in low, degenerated storeys; builders can ask how much room is above a surface.

## Non-goals

- The catalog side of stacking: `ThmAsset.Surfaces`, the `AddToMap` copy and its catalog check. These stay in 04, as 05's feedback F6.
- More than one level of stacking.
- Anything hanging from a support (a coat on a hook, a lamp under a shelf).
- Closed storage, such as drawers or a fridge: a container holds things, a surface carries them.
- Non-rectangular surfaces: a round table uses one or more rectangles inside its top.
- Theme builders that place stacked items (05).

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
- **The supported entity:** `LilEntity.Support: int` (and its spec): the id of the entity it stands on, 0 = none (on the grid, as now). A supported entity:
  - has a live support with a lower id (it had to exist first, and ids are never reused, so chains can't loop and the validator needs one pass in id order);
  - has a support that is not itself supported: one level for now. Deeper chains (stacked crates, a vase on books) need no format change later;
  - neither it nor its support is a `Reserve`;
  - has no `Mount`. Its anchor is a footprint cell of the support, so its area is the support's;
  - rests on one of the support's surfaces, tested in the support's local frame: its rotation relative to the support turns one of its rest faces down (that face's outward normal goes to −Z, within tolerance), followed by any turn about the vertical; its turned box's bottom is at the surface's `Min.Z` (within `MapTolerances`); its turned box lies inside the surface (in plan only, when the surface is open above). So the rule holds for any orientation of the support, including furniture on a ceiling (degeneration), and the realizer needs nothing new: it keeps the entity's rotation;
  - claims no slot in the support's footprint cells, neither volumes nor face surfaces: a book on a shelf against a wall doesn't claim the wall the shelf already holds. Its `Body` still claims every other cell its box reaches, so a TV taller than its stand claims the cell above, and a ceiling lamp can't hang into it;
  - shares those other slots with the other items on the same support: they are tested against each other exactly (below), so two photo frames on a dresser may both rise into the cell above it. Anything else conflicts with each item holding such a slot;
  - doesn't overlap another item on the same support (an exact world-box test; touching is allowed);
  - obeys the placement rules over its whole box, like any entity (footprint, crossing, openings, and from B1 boundary volume): an item rising through the ceiling is refused with `MapEntityCrossesBoundary`, or with `MapEntityFootprintInvalid` when the cell above is void or solid.
- **Removal.** `RemoveEntity` on a support also removes what it carries and returns it, like `Bound` (D12). The editor keeps an index from each support to what it carries; like `SlotOccupancy`, it is rebuilt on construction and never stored.
- **Shared slots in the occupancy index.** `SlotOccupancy` keeps one non-reservation holder per slot, except slots shared by items on one support, which keep a set of holders (like reservations):
  - `FindOverlaps` reports every holder that isn't carried by the same support as the proposed entity;
  - releasing an item keeps the slot for the others;
  - the validator's one-pass `MapEntityOverlap` applies the same rule.
- **Checks:**
  - `AddEntityType` throws `ArgumentException`, and the validator's table stage reports `MapEntityTypeStackingInvalid` (next to `MapEntityTypeBoxInvalid`), for a surface with a non-finite corner, with min > max on an axis, with an empty standing area, outside the type's box, or on a type without `Body`, and for rest faces with undefined bits.
  - `FindEntityConflicts` and the validator report `MapEntitySupportInvalid`, `MapEntityNotOnSurface` and `MapEntityStackOverlap`.
  - `MapEntityNotOnSurface` covers the pose: a box bottom not at a surface's height, a box outside every surface at that height, or a rotation that doesn't rest the item on one of its rest faces.
  - `MapEntitySupportInvalid` covers: a missing, removed or supported support; a support id not lower than the entity's; a support without `Body` or surfaces; a `Reserve` at either end; a carried entity with a `Mount`, with an anchor outside the support's footprint, or whose type has no rest faces.
  - D10's principle holds in its purpose: a claim set can be recomputed at any time and never goes stale. Its exclusivity doesn't hold for items sharing a support (see Shared slots). A carried entity's claims depend on its fields, its type and its support, and the support can't change or disappear while the entity lives (removal cascades).
- **Public API.** A carried entity's slots depend on its support, so:
  - `EntityFootprint.Slots` gains an overload that also takes the support entity and its type;
  - the existing `Slots(entity, type)` throws `ArgumentException` for a carried entity;
  - its callers switch to the new overload: `LevelMapEditor.Objects`, `EntityPlacementRules` and the validator's `MapObjectChecks.Areas`.

  The change is not breaking for existing data, where every `Support` is 0.
- **Realization:**
  - A carried entity's piece takes its support's offset, not its own. The realizer moves a body off every boundary its box touches, by half that boundary's thickness. So a table rises off the slab, while the keys on it touch no boundary; with their own offset they would sink into the table.
  - A carried entity's chunks include its support's, so the two pieces are remade together.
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
- **Bookcase:** a new `debug.ent.bookcase`, 0.9 × 0.3 × 1.8 m, placed like the wardrobe (`WallFloor`, with its own front clearance, `reserve.clearance.bookcase`), with weight 1 in the prop weights. Its surfaces:
  - four compartments, 0.86 × 0.28 m and 0.4 m high, standing at 0.05, 0.47, 0.89 and 1.31 m;
  - its open top at 1.8 m.
- **New debug items:** small `Body` props with a new placement `EnItemPlacement.OnSurface`:
  - `debug.ent.book`, 0.25 × 0.18 × 0.05 m (its local X is its height), rest faces `Bottom | XMinus`: lying, or standing on its bottom edge;
  - `debug.ent.vase`, 0.15 × 0.15 × 0.45 m: rest faces `Bottom`; too tall for a compartment, so it stands only on a table or on the bookcase's top.
- **Placement:** `PlaceholderFurnishing` runs a step after the furniture. Each surface of each placed table or bookcase gets a seeded count of 0 to 2 items (`MaxItemsPerSurface`):
  - each item is picked among the items that fit the surface's height in some pose, then gets a seeded rest face among those whose turned height fits, so a bookcase gets standing and lying books;
  - it gets a seeded spot where its box fits on the surface, and a seeded quarter turn relative to the support;
  - up to `SurfaceItemTries` (4) spots per item, each tried through `FindEntityConflicts`; an item without a free spot is skipped;
  - the items are outside the prop budget, since they take no floor.
- **Editor app** (sibling repository `lil-level-editor`):
  - `DebugAssetCatalog` gets colours for the new keys, with the usual facing tab: teal for the book, lavender for the vase, pale tan for the bookcase. Without them they show as magenta error boxes.
  - A type with surfaces below its top is drawn as an open shelf, not a solid box: back, sides, and a 2 cm board under each surface, all from the type in `map.EntityTypes`. Otherwise its contents would be hidden inside the box.
  - 03's "Pieces by key" table gains the three rows.
- **For 04:** T4's `DebugThemeCatalog` holds today's debug look, so it must carry the table's surface, the bookcase with its compartments, and the two items (through F6).
- **From B1 on,** items are picked by `FindSurfaceHeadroom` instead of the surface's own height, so a low room gets nothing it can't hold.

## Boundary thickness

Entity collision runs on the grid planes: positions lie on them, and the realizer then moves a body off every boundary it touches by half that boundary's thickness. A body that doesn't touch a boundary isn't moved, so it can be drawn into one:
- in a degenerated storey 1 cell high with 0.25 m slabs, the clear height is 0.75 m. A 0.75 m table is drawn from 0.125 to 0.875 m and fits. A 0.2 m book on it passes the checks (its top at 0.95 m is under the 1.0 m plane) but is drawn from 0.875 to 1.075 m, 20 cm into the ceiling slab;
- the same happens without stacking: a 0.9 m dresser in that storey, or a body as wide as a corridor between two walls (its offsets cancel).

The fix, phase B1:
- **The rule:** for every `Body` entity except a `Reserve`, carried or not, its drawn box doesn't reach into any movement-blocking boundary:
  - the drawn box is the logical box plus the realization offset; a carried item uses its support's offset (see Stacking, Realization);
  - a boundary's volume is its face's rectangle, half its thickness on each side of the plane;
  - touching is allowed (within `MapTolerances.PositionEpsilon`);
  - the faces tested are those of the footprint grown by one cell, since an offset can move a box just past its footprint;
  - openings don't remove volume (conservative, as in the offset);
  - boundaries that don't block movement are ignored, as the crossing rule ignores them.
- **Code:** `MapEntityHitsBoundary`, from `FindEntityConflicts`, `AddEntity` and the validator. It is checked only when no crossing is reported, since a crossing body hits the boundary anyway. Placement order: footprint, crossing, boundary volume, openings. Geometry written after placement (a thicker slab type) isn't refused, as before; the validator catches it.
- **Shared offset.** `MapRealizerPlaceholder.EntityOffset` moves into shared internal code next to `EntityPlacementRules`, used by the realizer, the placement rules and 04's realization pass. So what is checked is exactly what is drawn.
- **Headroom query:** `LevelMapEditor.FindSurfaceHeadroom(supportId, surfaceIndex)`, in metres, the room above one surface of a live support:
  - for a compartment, its height;
  - for an open surface, the distance from the surface as drawn (its `Min.Z` plus the support's offset) up to the underside of the first movement-blocking boundary above (its plane minus half its thickness), measured along the support's up axis, the smallest over the cell columns under the surface. A void, solid or out-of-limits cell counts as a ceiling at its plane;
  - 0 for a support whose up axis isn't a grid axis (a tilted table), so builders plan nothing on it;
  - entities are ignored; `FindEntityConflicts` still settles those (a wall shelf above the table, a ceiling lamp).

  Builders (05) and the placeholder pick only items whose turned height fits the headroom.
- **Effect:** entities that were drawn clipped are now refused. The placeholder keeps its margins (wall half-thickness 0.075 m against margins of at least 0.1 m), so its rooms should change little; the seed sweep confirms it.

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
    - a supported support (two levels) and a `Reserve` support are refused;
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

## Done when

- `dotnet build` and `dotnet test` pass in both repositories, and the seed sweep runs clean.
- Entities can stand on other entities' surfaces, one level deep: the editor and the validator enforce the rules, removal cascades, and the format round-trips.
- The placeholder room shows books and vases on its tables and books in its bookcase compartments in the editor app, resting on their surfaces.
- No body is drawn into a wall or slab, and builders can ask how much room is above a surface.

## Open questions

- None yet.

## History

- 2026-12-14: created to hold map work that can be done before 04. Stacking moved here from `UNDERTAKING_05.md` (decided there 2026-12-13 and 2026-12-14). Added in the move: the `EntityFootprint.Slots` overload, the realization rule for carried pieces, and the placeholder demo.
- 2026-12-14: stacking made to fit shelves: a surface is a box, the compartment where things may stand (flat: open above); items on one support share the slots above it; a type-table check for surfaces (`MapEntityTypeSurfacesInvalid`); a debug bookcase in the demo, drawn as an open shelf by the editor app. Non-goals added: hanging items, closed storage, non-rectangular surfaces.
- 2026-12-14: rest faces: a type lists the faces of its box a carried item may rest on (`LilEntityType.RestFaces`, default `Bottom`, `None` = never carried), replacing "upright relative to the support"; so a book may lie or stand while a vase only stands. The pose is reported as `MapEntityNotOnSurface`; the type check is renamed `MapEntityTypeStackingInvalid` and covers rest faces. Demo books lie or stand.
- 2026-12-14: part B added (phase B1): bodies clear of boundary thickness, checked on the drawn box (`MapEntityHitsBoundary`, the realizer's offset shared), and the headroom query `FindSurfaceHeadroom`, prompted by a degenerated storey 1 cell high where a table fits but nothing on it does. Stacking states that the placement rules cover a carried item's whole box.
