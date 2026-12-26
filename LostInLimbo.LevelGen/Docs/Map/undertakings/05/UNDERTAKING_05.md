# UNDERTAKING_05: Home theme builders

This undertaking covers the builders that turn a graph and the theme catalog into a home: apartment blocks, houses and mansions, their storeys, flats and rooms, down to the keys on the kitchen table. It also completes the builder framework that `UNDERTAKING_02.md` started (MAP-NOTES, undertaking list):
- builders recursing over the area tree;
- builder choice per area;
- planned passages tied to graph edges;
- stairs and other features;
- elevator shafts and several storeys.

Design background:
- `MAP-NOTES.md` (D1–D12);
- `UNDERTAKING_04.md`: the catalog, selection and realization that 05 builds on.

What 05 finds out refines 04; see Feedback for UNDERTAKING_04.

Resources:
- `pages/home-program.md`: what a realistic residential building contains;
- `pages/home-assets.md`: the assets it needs;
- pictures in `img/`.

## Status

- Draft 2026-12-13, under review. Do not execute without an explicit command.
- Four questions were decided with the user before writing (2026-12-13):
  - the full graph contract is part of 05;
  - home's subthemes are building types;
  - levels with several style groups get a simple layout;
  - stacking is designed here (moved to `UNDERTAKING_03a.md` 2026-12-14; stair shapes and `PathKeeper` followed the same day).
- Open questions 2, 3, 4, 7, 10, 11 and 12 decided 2026-12-13, open questions 1, 6, 8 and 9 on 2026-12-14. Open question 5 deferred 2026-12-14: graph elements are debug spheres for now.
- Feedback F1–F14 decided 2026-12-20: all of it. F3 and F5 changed 2026-12-26.
- The prerequisites are done: 04 (finished 2026-12-24, with additions on 2026-12-25 and 26) and 03a's stacking (S1–S2), stair shapes (R1) and walking paths (W1).
- Reviewed 2026-12-26 against what 04 really built, which is more than planned (see History). A general review of this document and a new order of phases are still to come (`TODO.md`).
- Stop after every phase.

## Goals

- **The builder framework**, completing 02's minimal one:
  - the builder contract and builder choice per area;
  - who writes which faces;
  - planned passages realized;
  - a standalone start at any level of detail;
  - helpers that later themes reuse.
- **The graph from the start.** Every builder receives its share of the graph and hands it down:
  - nodes become areas, edges become passages and openings;
  - conditions become locks, and POIs become entities;
  - secret and one-way edges become openings of their kind.
  A one-node graph is the graph-free case.
- **The `home` theme as catalog data:** subthemes, zones, knobs, defaults and includes, plus home's share of `_assets.json`.
- **Home builders at every level of detail:**
  - buildings (apartment block, house, mansion), storeys, flats and rooms;
  - the sub-builders they share: furniture ensembles, fixtures, structural parts.
- **Features and storeys:** stair shapes, stairwells, ladders and hatches, elevator shafts, roof slabs, basements, balconies.
- **Stacking:** things standing on furniture, such as a TV on its stand or keys on a table. Already built (`UNDERTAKING_03a.md`); the room builders here only use it, for clutter, goals and lamps on furniture.
- **Realism:** a full program of what a residential building contains, and the assets it needs.

## Non-goals

- **Other themes.** Function builders (`room.*`) are written for reuse, but only home uses them in 05.
- **Morphers and degeneration effects (07+):** stairs that stop at the second storey, furniture on the ceiling.
  - 05 reads degeneration only through selection (04).
- **Per-area degeneration overrides** (decision 12).
- **The map ↔ graph validator (06).**
  - 05's tests check their own builders' graph invariants with a test helper (see Graph contract, Invariants).
  - 06 turns those invariants into map checks.
- **Sloped roofs and diagonal walls.** They need D2's cell shapes.
  - Roofs are flat.
  - Attics are mansard-like: vertical knee walls and a flat ceiling.
- **Working elevators** come later *(decided 2026-12-13, open question 3)*. In 05 a shaft has no cabin: it is either sealed behind closed doors, or empty.
- **Anything outside the buildings except balconies** *(decided 2026-12-13, open question 11)*: no yards, gardens, terraces, walkable roofs or streets. Everything outside is void.
- Multi-cell panels (as in 04).
- **The look of graph elements** *(deferred 2026-12-14, open question 5)*: real start, exit, goal and solution assets, lock families and their doors. For now graph elements are debug spheres (see Edges, locks, secrets, POIs).
- **Changes to the editor app beyond H4a** *(decided 2026-12-26)*. H4a brings what working on home needs: choosing where generation starts, and the markers. A form for editing the style (`CnfStyle`: themes, subthemes, knobs), which 04 left to 05's real theme, waits longer; until then a style comes from a config.

## Glossary

- **Level of detail:** how coarse an area is. Home uses five:
  - *level*: the whole map;
  - *building*;
  - *storey*: plus cores spanning storeys;
  - *unit*: a flat, a public corridor, a cellar block;
  - *room*: a leaf.

  Depth in the area tree is not fixed: a house has no unit level.
- **Builder:** a registered `AMapBuilder`, named in `LilMapArea.Builder`, that works on one area per step.
- **Sub-builder:** an internal helper that a builder calls within its own step.
  - What it builds: a structural part (a stair flight, a balcony), a layout (a flat's rooms), or a furniture ensemble (a bed with its nightstands, a kitchen counter run).
  - It isn't registered and is never named in an area. Like builders, it is stateless and deterministic.
  - The TODO's bathroom sub-builder is the bathroom's fixture ensemble. Showers are an ensemble of their own: a home bathroom uses one now, a pool or a prison later.
- **Function:** what a room is for: a bathroom, a kitchen.
  - It is stored as a theme-neutral area tag (`f.bathroom`), so function builders work in any theme.
  - The zone, which is theme data, gives the room its look.
- **Brief** (`AreaBrief`): everything a builder needs to know about the area it works on.
  - Derived from the map and the graph at the start of the step, never stored.
  - Contents: the cells, theme path, degeneration and tags; the nodes and their POIs; the passages the area must honour; its envelope.
- **Envelope:** the faces on an area's outer boundary. They are written before the area is expanded (decision 4).
- **Slot:** a planned child of the area being expanded, before nodes are allotted to it. It has cells, a function, neighbours, and the kinds of passage possible to each neighbour.
- **Allotment:** the assignment of an area's graph nodes to its slots, and of graph edges to pairs of slots.
- **Pinned passage:** a passage, planned by an ancestor, that reaches the area being expanded.
  - The slot holding its end must hold the node at that end.
- **Program:** the spaces a building, storey or unit should contain, with target sizes (`pages/home-program.md`).
- **Kitchenette** (kitchen annex): a kitchen corner open to the living room. It is a leaf of its own (zone `kitchen`, tag `m.kitchenette`), joined to the living room by an `Open` passage.
- **Sealed space:** volume that a building needs in order to look real, but that the graph doesn't use, such as another family's flat.
  - It is a `Reserved` leaf, never reachable. Its doors appear as closed props.
- **Core:** vertical circulation spanning storeys: a stairwell, an elevator shaft, or a mansion's grand hall.
- **Bay:** one step of a facade's rhythm. It marks where windows and balconies may go, and is the same on every storey.
- **Support:** the entity another one stands on (see Stacking, `UNDERTAKING_03a.md`).
- **Standalone start:** generation that begins at a lower level of detail, such as one flat or one room, instead of a whole level.

## Decisions (proposed, for review)

1. **Builders are organised by level and by function, not by theme.**
   - Builder names are lowercase and dotted:
     - `level`, the root, is theme-neutral;
     - `home.*` builders handle a home's building, storey and unit levels;
     - `room.*` and `core.*` are function builders, reusable by every theme.

     A function builder takes its look from the area's path, through selection. It takes its behaviour from the function tag, the subtheme and the size. So one `room.bathroom` builds a studio's 2 × 2 shower room and a mansion's bathroom with a freestanding tub.
   - Public toilets with stalls (school, office) would be a separate function builder (`room.washroom`) that uses the same fixture sub-builders.
   - Folders under `Internal/Generator/Map/Builders/`:
     - `Framework/`: brief, standalone start, allotment, test hooks;
     - `Level/`;
     - `Home/`: home-specific builders;
     - `Rooms/`: function builders;
     - `Parts/`: sub-builders, with `Structure/`, `Layout/` and `Furnishing/` below it.
   - `Placeholder/` and `Test/` stay as they are.
2. **Every builder can start standalone.**
   - A builder's `BuildRoot` creates what its parent would otherwise have given it:
     - a space;
     - the area, sized from `CnfMap.Start.Size` or from its own `Demand` (see Framework);
     - the envelope;
     - an entrance (a closed door, since the outside is void);
     - the theme path, picked as for a style group (04, decision 9).
   - Then the area is expanded as usual.
   - `CnfMap.Start` names the builder to start with; generated configs start at `level` (see Config).
   - A level of detail that can't hold the graph fails the run with `BuildFailed` and a message naming the limit. Example: a room holds one node. Tests and debug runs pair low starts with a one-node or hand-made graph.
3. **Plan, allot, write.** Every expansion runs these stages in order:
   - read the brief;
   - lay out the slots;
   - allot nodes to slots;
   - write: areas, faces, openings, features, entities;
   - change the area's state.
   All search and retrying happens in memory before the first write, so no write is ever undone. Cancellation is checked before the first write, as now.
4. **Write ownership.**
   - **W1:** the builder that splits an area writes every face between two of its new children, and every face between a child and free void.
     - Faces between the area and its siblings make up the area's envelope, which the parent wrote.
   - **W2:** in the same step, it realizes every passage it plans between its children.
     - It cuts the openings and builds the features.
     - It places their clearances on both sides (`Clearances`, 04).
     - It marks the passage realized.
   - **W3:** a face with one playable side and one non-playable side (free void, a sealed leaf) may get openings from any builder of the playable side's subtree. So windows are cut by whoever decides the room behind them (decision 9). The builder that seals an area may also cut windows with closed dressing into that area's facade, although neither side is playable.
   - **W4:** only leaf builders place furniture, props, POIs and lights, and only in their own cells. Splitting builders place only reservations, such as opening clearances.
   - **W5:** the writer picks a shared face's boundary type with `BorderBoundaryType`, from the paths of both sides as they are when it writes. Structural choices, such as a party wall, are its own. It sets `Dominant` where the rule picks the wrong side.
     - **Written before the zones are known** *(2026-12-26)*. A child that will be split has no zone yet when its walls and doors are written, but realization later resolves every face with the final paths, zone ranks included. So the dominant side can change after the wall is written. The boundary type and the opening's asset stay as the writer chose them (both are stored); only looks follow the final paths. Two rules follow: the writer always stores an opening's asset, never leaving it to the default of a path that may still change, and a builder that gives an area its zone doesn't expect that zone's boundary type and opening defaults to apply to the envelope.
   - Consequences:
     - when an area is expanded, its envelope and every opening in it are fixed, and the builder lays its children out around them;
     - this is what 04's theme-border note asks for: areas get their paths when they are created, so the writer knows both sides.
   - This refines D5's "lower-level builders realize them":
     - a passage is planned and realized in one step;
     - lower builders honour it as a pinned passage;
     - MAP-NOTES D5 is updated in H10.
   - Rejected: children realizing the passages their parent planned. Two siblings would both write the shared wall, and the first one expanded would decide the door alone.
5. **The graph enters at every level** *(decided 2026-12-13 with the user: the full contract in 05)*.
   - Every expansion allots the area's nodes to its slots and plans a passage for each edge between slots (see Graph contract).
   - Rooms place their node's POIs first.
   - A one-node graph is the graph-free case, so the placeholder's style of building (no graph) is a special case, not a separate path.
   - 06 adds the validator.
6. **Size comes from the graph, scale from the config.**
   - A node's target volume is `RelSize / smallest RelSize × RoomArea × storey height`, the smallest taken over the whole graph. The ratio is the graph index's `RelScale(node)` (Framework), which zone hints use too (F4), so a node's zone and its volume never disagree:
     - `RoomArea` is the floor area of an ordinary room (`CnfMap.Scale.RoomArea`, default 12 m²), times a factor in the building builder's tuning (block 1, house 1.2, mansion 2; see Framework, Tuning);
     - so a node is roughly "one ordinary room per RelSize step".
   - A building sizes itself to the sum over its nodes, plus circulation and a share of sealed space so its shape looks real, within `MaxStoreys`, `MaxFootprint` and `MaxSealedShare`.
   - Volume is a soft target, as `RelSize` is.
7. **Home's subthemes are building types** *(decided 2026-12-13)*: `block` (an apartment block), `house` (a single-family house) and `mansion`.
   - A unit's kind (studio, one- to three-bedroom flat) is its program, chosen by the volume its nodes need. So one block mixes studios and family flats, as real ones do.
   - Each subtheme names its building builder (feedback F3).
8. **Zones are room functions.** Home has about 30 (see The home theme).
   - A room area carries both its zone (look) and its function tag (behaviour). Area tags come in three namespaces (04, Glossary, Tags; feedback F11): **function** `f.` (`f.kitchen`, `f.bathroom`), the same strings as the asset tags for where a thing belongs, so 04's `AreaTagFactor` favours fitting assets; **modifier** `m.` (`m.salon`, `m.wine`, `m.public`), a variety of a room or unit, also matched against assets (wine racks carry `m.wine`); and **structural** `s.` (`s.storey`, `s.unit`), which builders read and selection ignores.
   - Zone graph hints (`ThmZoneGraph`) weigh which room a node becomes.
   - Higher levels use builder rules instead: corridors, halls and stairwells suit hubs; units, cellars and attics suit dead ends.
9. **Storeys, doors, windows and facades.**
   - Storeys are 3 cells high (mansion ground storeys 4).
   - Slabs and walls are centred on their planes (D1); thicknesses are in `pages/home-assets.md`.
   - Doorways are 1 × 3 faces (double doors 2 × 3), as 04 predicted.
   - Windows sit in rows 1–2 (a 1 × 1 bathroom window in row 2).
   - The building lays out facade bays as a pure function of its area (bounds and seed). Any descendant can recompute them, so no builder stores them.
   - **Windows are cut by the builder that creates the area behind them**, in the same step, into the building's bays (W3) *(decided 2026-12-14, open question 6)*:
     - flats and house storeys, for their rooms;
     - the block storey builder, for public corridors and the lobby;
     - `core.stairs`, for the half landings;
     - the room's needs (`pages/home-program.md`, Windows) decide which of its bays get a window, and which kind;
     - a partition prefers bay boundaries;
     - a bay split by a partition gets no window.
   - **Sealed space gets closed windows.** The builder that seals an area cuts windows into its bays with closed dressing (tag `g.sealed`: a lowered roller shutter on the front, or drawn curtains on the back; see Opening dressing), so facades seen from balconies look lived-in and nothing inside shows.
   - Why not the building cutting every window up front:
     - windows go only where rooms need them, never into a WC or a closet;
     - their clearances land in rooms that already exist;
     - layouts follow the graph and differ between storeys, and they need no fixed points to work around;
     - columns still line up, because bays repeat on every storey; a room without a window leaves a gap, as in real blocks.
   - Balconies are planned by the building: stacked in chosen bays, their cells claimed outside the facade, their slabs and railings written by it (W1). This is how a balcony "extrudes outside".
   - The flat that receives a balcony cuts the balcony door (W2).
10. **Stairs are shaped features; cores span storeys.**
    - `LilFeature.Shape` is new (see Features; built in `UNDERTAKING_03a.md`, R1). Stairwells and elevator shafts are core areas, children of the building, spanning its storeys, with one landing leaf per storey.
    - A mansion's grand hall is a core too, two storeys high *(decided 2026-12-13, open question 4)*. Other double-height spaces come later.
    - An attic is reached by a hatch plus a ladder.
    - Flat roofs only, and only as structure: nobody walks on them (Non-goals).
11. **Rooms are furnished in two stages.**
    - Stage 1:
      - POIs;
      - walking paths between the room's doors, kept clear;
      - fixtures;
      - main furniture with clearances.
    - Stage 2: decor, clutter and lights.
    - A placement planner tries spots in a fixed order (wall runs, corners, under windows, the centre), asks the catalog for candidates that fit (`MaxBox`), and tests each with `FindEntityConflicts`.
12. **No per-area degeneration overrides yet** *(decided 2026-12-13, open question 7)*. Builders leave `LilMapArea.Degeneration` null, so every area inherits the map's value. Overrides, such as a pristine room in a ruined flat, come later.
13. **Stacking** *(decided 2026-12-13: designed in 05; mechanism decided 2026-12-14, open question 8: a field, `LilEntity.Support`, one level)*. Entities may stand on other entities' top surfaces. The design moved to `UNDERTAKING_03a.md` 2026-12-14 and was built there, before 04. Chains of any depth and surfaces per rest face were added there as phase S3 (2026-12-14).
14. **Real catalog files live in `Catalog/` at the repository root** *(decided 2026-12-13, open question 2)*: `_assets.json`, `_degeneration.json` and one file per theme. The library never reads files; tests and the seed sweep load them.
    - **One folder per catalog** *(decided 2026-12-26)*: home's is `Catalog/Home/`, with the catalog id `home`. A catalog has an id since 04, and there can be several.
    - **It is the source of truth.** Tests here depend on it, so it lives beside the code that needs it. The editor app keeps a copy among its own catalogs (`Resources/Game/<folder>/Catalog/`), as the game will; a copy is refreshed by hand when the library is updated there.
15. **Opening dressing is part of the opening** *(decided 2026-12-14, open question 9)*. Curtains, blinds, shutters and number plates are asset keys on the opening, picked by the builder that cuts it. See Opening dressing.

## The builders

![The area tree of an apartment block, with the builder of each area](img/builder-tree.svg)

| Builder | Level | Expands into | Writes (W1–W3) | Steps |
|---|---|---|---|---|
| `level` | level | one building per style group | party walls between neighbouring buildings, the doors and portals between groups | 1 |
| `home.block` | building | storeys (basement, ground, typical, top), stairwell, elevator shaft | slabs between storeys, the roof slab, facades, balconies with slabs and railings, core walls and the core's doors to each storey, the front door | 1 |
| `home.house` | building | storeys (basement, ground, upper, attic), internal stairs, garage | as above, plus the garage door | 1 |
| `home.mansion` | building | storeys, the grand hall (two storeys high), service stairs | as above | 1 |
| `home.storey.block` | storey | public corridor or landing access, flats, common rooms, cellar blocks, sealed flats | party walls (`wall.party`), corridor walls, flat entrance doors, corridor and lobby windows, closed windows of sealed flats | 1 |
| `home.storey.house` | storey | the storey's rooms (house and mansion) | partitions, doors, windows | 1 |
| `home.flat` | unit | the flat's rooms, balcony | partitions, doors, windows, the balcony door | 1 |
| `home.cellars` | unit | a basement corridor and cellar cages | mesh walls (`wall.mesh`), cage doors | 1 |
| `core.stairs` | storey | one landing per storey | stair flights (features), railings, the stairwell holes, the half-landing windows | 1 |
| `core.elevator` | storey | a sealed shaft behind closed doors, or an empty shaft (a vertical link) | the shaft; its forced-open doors when empty | 1 |
| `core.hall` | storey | a mansion's grand hall: the hall, two storeys high, and its gallery on the upper storey | the gallery's slab and railing, the grand staircase (a feature) | 1 |
| `room.*` | room | (leaf) | nothing but its entities | 2 |

**Room builders** (function builders; contents and sizes in `pages/home-program.md`):
- **Rooms of a home:**
  - `room.hall`: entrance hall, foyer; a mansion's grand hall by size;
  - `room.corridor`: an internal corridor, a public one with the tag `m.public`, or a grand hall's gallery with the tag `m.gallery`;
  - `room.living`: living room; a salon with the tag `m.salon`;
  - `room.kitchen`: also a kitchenette (tag `m.kitchenette`), a leaf open to the living room;
  - `room.dining`;
  - `room.bedroom`: tags `m.master`, `m.child`, `m.guest`, `m.servants`;
  - `room.study`: a library with the tag `m.library`;
  - `room.bathroom`, `room.toilet`;
  - `room.storage`: pantry, closet, walk-in wardrobe, box room;
  - `room.utility`: laundry, drying room, or boiler room with the tag `f.boiler`.
- **Rooms elsewhere in a building:**
  - `room.cellar`: a private cellar cage or a house cellar; a wine cellar with the tag `m.wine`;
  - `room.garage`;
  - `room.attic`;
  - `room.balcony`: balcony, loggia: the only outdoor space;
  - `room.lobby`: a block's entrance lobby;
  - `room.landing`: a storey's landing in a stairwell.

  All of these are leaves with two stages.

**Sub-builders** (`Parts/`):
- **Structure:**
  - `ShellWriter`: envelope faces by boundary role;
  - `PartitionWriter`;
  - `OpeningCutter` (fitting rule decided 2026-12-20, F10): it tries the columns whose `OpeningMargins` leave room for the opening first (real flats put doors a little off corners anyway); it uses a default asset only when it fits the slot, otherwise selects a fitting asset by slot (a narrower door); when nothing fits, an open passage or `PassagePlanner`'s fallback, counted in `LilStats`. Common forced slots: a door in a room's corner, at the end of a 1-cell corridor (trimmed on both sides), a flat's door beside a party wall. Then `FitOpening`, `AddOpening` with asset, dressing, front, mirroring, locks, secrecy and direction, then clearances, the passage link and `MarkPassageRealized`. More rules in Framework, Cutting openings;
  - `PassagePlanner`: a passage from an edge;
  - `FacadeBays`;
  - `StairFlight`;
  - `LadderShaft`;
  - `BalconyWriter`.
- **Layout:**
  - `RectSplitter`;
  - `UnitLayout`: a flat's or a house storey's rooms, by constrained growth;
  - `CorridorSpine`: a block storey's access;
  - `NodeAllotment`;
  - `VerticalAllotment`: nodes to storeys.
- **Furnishing:**
  - `PlacementPlanner`;
  - `PathKeeper`: walking paths between doors, as `reserve.path` chains (D11); built in `UNDERTAKING_03a.md` (Walking paths, W1);
  - `PoiPlacer`;
  - `Lighting`;
  - `Radiators`;
  - `BedSet`, `SofaSet`, `DiningSet`, `DeskSet`;
  - `KitchenRun`: straight, L, U or galley;
  - `BathroomFixtures`: toilet, sink, bath or shower, washing machine, mirror;
  - `ShowerSet`: a tray with a screen or curtain, a cabin, or a walk-in shower;
  - `WardrobeWall`, `ShelfWall`: bookshelves, or the soviet wall unit;
  - `Decor`: pictures, clocks, mirrors, rugs, plants;
  - `Clutter`: small props on surfaces and floors; items on a surface are picked to fit its headroom (`FindSurfaceHeadroom`, `UNDERTAKING_03a.md`), so a low, degenerated room gets nothing it can't hold;
  - `DoorDressing`: doormats and nameplates beside flat doors in public corridors (entities); number plates are opening dressing, set by the cutter;
  - `Barricade`: closes a sealed stair flight or doorway with junk.

## Framework

- **Context.** `MapBuildContext` gains:
  - `Graph`, the world's graph, for every builder (feedback F1): a read-only index built once per map generator, with nodes by id and the edges of each node, all returned sorted by id. It is never null but may be empty (hand-made or editor maps, areas without `GraphNodeIds`), and a builder then works without nodes. The index also carries the smallest `RelSize` in the graph and `RelScale(node)` = `RelSize / smallest` (a float), the one relative size used by volume (decision 6) and zone hints (F4);
  - `Themes` *(2026-12-26)*, one `ThemeSelector` with its `ThemeResolver` (`ThemeResolver.ForStyle`, 04), built once per map generator for the config's style. So every builder resolves paths and selects assets with the style's knob values, and resolved paths are shared between steps. Until now no builder selects anything; the placeholder asks for fixed keys.

  The catalog is there already (`MapBuildContext.Catalog`, 04).
- **What exists already** *(2026-12-26)*. 04 and 03a built much of what the sub-builders need. It is reused, and logic that now sits in the placeholder moves to `Parts/`, so there is one copy, used by the placeholder too:

  | Part of 05 | Built on |
  |---|---|
  | graph index (F1) | `GraphIndex` (`Internal/Generator/Graph/Meta/`): visit orders, lookup by id, edges per node |
  | `ShellWriter`, `PartitionWriter` | `ThemeBorders`: dominant side, boundary role, `BorderBoundaryType` |
  | `OpeningCutter` | `OpeningMargins`, `OpeningFit`, `ThemeSelector.FitOpening`, `OpeningParts`, `Clearances`, `CatalogEntries`; and from `PlaceholderRoom` how a door, a joined row of windows (`PickJoins`) and dressings are added |
  | `StairFlight`, `LadderShaft` | `FeatureSizing`, `StairRules` |
  | `Clutter` | `SurfaceHeadroom`, and from `PlaceholderFurnishing` how things are put on surfaces and piled |
  | paths between doors | `PathKeeper` |
- **Cutting openings** *(2026-12-26)*. What `OpeningCutter` does besides fitting (The builders, Sub-builders), so that a cut opening passes 04's catalog checks:
  - **Which asset.** It always names one. The default of the kind and boundary role is right for ordinary doors and windows only, because the role says nothing about what is behind the wall:
    - a flat's entrance lies between two enclosed areas, so its role is `InteriorWall`, and the default would be an interior door;
    - a balcony door lies in an `ExteriorWall`, so the default would be an entrance door;
    - a `Hole` has no default, and without an asset it draws nothing.

    So the builder says what it needs (an entrance, a balcony door, a cage door, a front door, a garage door), and the cutter selects by tag and slot. The column "Picked by" in `pages/home-assets.md` lists which.
  - **What it copies** from the asset: the clear size as the `Inset`, and `FrameProtrusion`. The key is interned with `CatalogEntries.AddAsset`.
  - **`Front`:** a window's looks outside; a flat's door's into the public corridor, a front door's away from the building; a secret door's looks to the side that must be fooled, the one of the node the secret edge starts from; a one-way door's to the side from which it can be passed, so the bolt is where it can be opened. An attic hatch's looks down, a floor hatch's up. Any other door's looks into the room with the higher zone rank, and on a tie to side A.
  - **`Mirrored`:** picks the side of the hinges, so that the leaf opens against the nearer perpendicular wall; with none near, the asset as it is.
  - **Joined windows:** the cutter first decides which neighbours join, since a joined window is another part, with another clear size and inset. A row shares its asset, `Front`, `Mirrored` and dressings, and is linked with `Joined`.
  - **Clearances** are linked to the opening with `Bound`, so they go when it goes.
- **Brief.** `AreaBriefs.Read(context, area)` returns the area's:
  - cells (a mask over its bounds);
  - resolved path, degeneration and tags;
  - nodes, sorted by id, with `RelSize`, POIs, and the edges among them and to the outside;
  - pinned passages (below);
  - envelope: per outer face, what lies beyond (a sibling and its path, free void, sealed space), with its boundary and openings.
- **Pinned passages:** every live passage with an end at this area or at an ancestor whose openings, features or portals touch this area's cells.
  - The slot that holds those cells must hold the node of the passage's edge on this side.
  - A passage without an edge (architectural) pins the same node as the other side, since D5 allows one only within a node.
- **Demand.** `AMapBuilder.Demand(context, request)` is a sizing query:
  - input: nodes, a path and tags;
  - output: the smallest and the preferred box.

  Parents size their slots with it, and `BuildRoot` sizes a standalone start with it. The default is "any box".
- **Standalone start.** `StandaloneStart` is the shared part of every `BuildRoot`:
  - space and area;
  - the envelope through `ShellWriter`;
  - an entrance door shown as a closed prop;
  - the path, picked by the root rule;
  - `GraphNodeIds` = every node of the graph.
- **What the builders need from the catalog** *(decided 2026-12-26, changes F3)*. 04 lets a builder name entries it can't do without (`CatalogNeeds`), and `Start` and `Restore` check those of the root builder only. With builders that hand areas to other builders:
  - `AMapBuilder.FindCatalogProblem` becomes virtual and gets the style too. It stays the only thing `Start` and `Restore` ask, and they ask only the root builder.
  - A builder also names the builders it may hand areas to. The default check covers its own needs and, through them, theirs. So a standalone flat is refused when the catalog lacks something its bathroom needs.
  - `level` overrides it, because the builders of its groups are named by the catalog. For every theme the style can draw, and each of its subthemes, it checks that the named builder is registered, that it can build a group inside a given area, and its needs. It also refuses a style without a drawable theme.
  - Why not `Start` for every root, as F3 said: `home.json` comes in H3 and names `home.block`, `home.house` and `home.mansion`, which are registered only in H8 and H9. Every standalone room and flat in between would be refused because of builders it never uses.
  - Needs stay few: a builder that picks by tags and defaults has none. Those of home's builders are the keys and tags they ask for by name: `wall.party`, `wall.mesh`, `home.elevator.forced`, the graph markers.
- **Registry and root.**
  - `MapBuilderRegistry` registers every builder above.
  - The root builder is `CnfMap.Start.Builder`, or `level` when it is null. Until `level` exists (H10), the default stays `placeholder`.
  - `CnfMapDebug.ForcedBuilder` is replaced by `CnfMap.Start.Builder` (see Config).
- **Tuning** *(decided 2026-12-14, open question 1)*: tuning records in code.
  - Each builder family has an internal immutable record with a `Default` instance:
    - `MapBuilderTuning` (framework: `AllotmentTries`);
    - `HomeBlockTuning`, `HomeHouseTuning`, `HomeMansionTuning`: storey heights, bay width, core sizes, the elevator threshold, the balcony share, the room-size factor;
    - `HomeFlatTuning`: unit types, programs and their growth order, typical room sizes;
    - `RoomTuning`: furnishing settings such as the placement order and retry counts.
  - A builder receives its record through its constructor, when `MapBuilderRegistry` registers it. Tests construct builders with their own records (tiny storeys, one allotment try).
  - Tuning belongs to builders, never to subtheme names. Data says which builder builds a subtheme (F3), so a new subtheme that reuses a builder gets that builder's tuning without code, and code never names a subtheme.
  - Data names that tuning needs, such as the knob values `old` and `soviet` (bedsits) and function tags, appear only in tuning records. H3's catalog test checks that each one exists.
  - Minimum sizes aren't tuned. A room builder computes its minimum from what its fixtures and ensembles need, and reports it through `Demand`. Typical sizes belong to the tuning of the builder that lays the rooms out (the flat's program).
  - Level scale and limits stay in config (`CnfMap.Scale`). A record can later move to config (as a `Cnf*Opt` record, like the graph processors') or to theme data, one record at a time, when a second theme or the editor needs it.
- **Test hooks.**
  - `GraphFixtures`: hand-made graphs — one node; a chain; a hub; with a lock; with a secret node; with a one-way edge.
  - `BuilderInvariants`: checks the graph invariants below, the POI entities, and that no passage is left planned.
  - A helper that runs one builder standalone and returns the world.

## Graph contract

### Allotment

Every expansion that creates children allots its nodes to them. `NodeAllotment` is shared by every splitting builder. Picture: `img/node-allotment.svg`.

![A four-node graph allotted onto a flat: slots coloured by node, an architectural door within a node, a locked door, a secret door, and the pinned entrance](img/node-allotment.svg)

- **Input:**
  - the slots, each with:
    - cells and capacity;
    - function;
    - suitability for each node: zone hints for rooms, builder rules above that;
    - neighbours, with the passage kinds possible to each (door through a shared wall; hatch, hole or stairs through a shared slab);
  - the nodes, with their target volumes;
  - the edges;
  - the pinned passages.
- **Output:**
  - **Slots:** each slot's nodes (`GraphNodeIds`). A leaf slot holds at most one node. A slot that will be expanded may hold several, which its own builder allots later.
  - **Edges:** for each edge whose nodes sit in different slots, the slot pair and the kind of its passage.
  - **Leftovers:** slots without a node are sealed (`Reserved`) or merged into a neighbour of a node.
- **Procedure.** Deterministic: nodes are ordered by id, slots by position, and ties are broken by key.
  1. Seed the slots that pinned passages force.
  2. Grow the nodes in breadth-first order from the pinned ones (or from the node holding `Start`, when nothing is pinned):
     - a node takes a free slot next to a slot of an already placed graph neighbour, so the edge between them can be realized there;
     - it prefers suitable slots that fit its volume;
     - a node keeps taking adjacent slots until it reaches its volume, so a node can span a hall, a living room and a kitchen.
  3. Choose a slot pair for every edge between slots:
     - a chokepoint edge gets exactly one passage;
     - another edge gets one by default.
  4. Give no opening to neighbouring slots of different nodes that share no edge: they are walls.
  5. Score the result (volume error, suitability, number of fallbacks); retry with up to `AllotmentTries` (4, framework tuning) layout variants; keep the best.
- **Fallbacks.** Used only when the best try still leaves an edge without a pair. The run never fails for a merely awkward graph.
  1. A link wherever slots of the two nodes touch: a door in any shared wall, or a hatch with a ladder in any shared slab.
  2. A short corridor taken from a neighbouring slot of one of the two nodes, so the slots touch. It must keep that node's cells connected.
  3. A portal between two doorways in the two nodes' slots: deliberate wrongness, the last resort.

  Fallbacks are counted in `LilStats` (`GraphFallbacks`, `PortalFallbacks`), and the seed sweep reports them as suspicious.

### Across storeys

- `VerticalAllotment` (building level) layers the nodes breadth-first from the entry node:
  - with an inherited entrance, the node at the front door;
  - otherwise the node holding `Start`.
- **Layers to storeys:**
  - Consecutive layers go to consecutive storeys, by volume. A layer may spill into the next storey, and the next layer starts where the previous one ended.
  - So every edge joins nodes on the same or adjacent storeys.
  - Dead ends (degree 1) next to the ground storey may go down to the basement instead; under the roof, to the attic.
- **Core landings:**
  - The landing on each storey belongs to one of that storey's nodes, usually its hub. The landings' nodes must form a walk in the graph: consecutive landings hold the same node or the two ends of an edge.
  - The flight between two landings realizes that edge, or is architectural when both landings hold the same node.
  - Where the walk breaks, the flight is sealed (`Barricade`), and the storeys connect only through other vertical links.
- **Other vertical links.**
  - Every other edge between storeys gets a vertical link that the building places in plan: a hatch with a ladder, a hole (a drop, for a one-way edge), or an empty elevator shaft (with a ladder, or a drop for a one-way edge).
  - Both storeys' builders receive it as a pinned passage. So each puts that edge's node over or under the spot.

### Edges, locks, secrets, POIs

- **Passage kind by situation:**

  | Situation | Passage | Realized by |
  |---|---|---|
  | rooms side by side | `Door` | a doorway; an arch between living and dining |
  | open plan (a kitchenette off a living room) | `Open` | a virtual passage: faces without a boundary, and a seam where the floor changes |
  | across a slab | `Climb` | a hatch with a ladder |
  | down, one-way | `Drop` | a hole or hatch, no ladder |
  | between storeys at a core | `Stairs` | a stair flight between landings |
  | through a vent (degenerated, secret) | `Vent` | a vent opening |
  | no shared face (fallback) | `Portal` | two doorways joined by a portal |

  An `Open` passage has no opening, so it can't carry a lock or be secret. A slot pair joined by open plan offers only `Open`, so an edge with conditions or a secret edge never lands there.

- **Locks.**
  - The edge's conditions are copied onto its opening's `Locks`.
  - One door carries all of an edge's locks. For now it is an ordinary door of the dominant path, marked by the lock dressing (see POIs below).
  - **Lock families** *(deferred 2026-12-14 with open question 5)* pair a solution's look with its door's (home: `key`, `code`, `fuse`, `crowbar`; `pages/home-assets.md`). They come back with the real POI assets. The design kept for then:
    - the door's asset is picked with each condition's lock-family tag, or `g.lock.multi` when no asset has them all (`multi` is reserved, never a family name);
    - the door is cut at a higher level than the room holding the key, so the family of a solution POI is a pure function: a seeded draw from the world seed and the POI's id over the families that the theme's assets support. The door cutter and the room builder compute the same answer independently.
- **Secret edges** get secret openings: an asset tagged `g.secret`, or the dominant path's `SecretOpenings` default (bookcase door, wardrobe back, wall panel, hatch under a rug). A secret node prefers zones whose hint allows secrets: storage, attic, cellar, study.
- **One-way edges:**
  - a door with `PassableFrom` set (a door bolted on one side, asset tagged `g.oneway`);
  - or, between storeys, a drop.
- **POIs.** Each POI gets a `Poi` entity, placed first in stage 1 by the room builder holding its node. For now every graph element is a debug sphere *(decided 2026-12-14, open question 5 deferred)*, easy to tell from the debug boxes and from home's furniture:
  - `Start`: `debug.poi.start`, its box the player's box (beside a bed, in a hall, in a lobby);
  - `Exit`: `debug.poi.exit`, on the floor of a zone that hosts exits;
  - `Goal`: `debug.poi.goal`, on a surface when there is one (stacking, 03a);
  - `Solution`: `debug.poi.solution`, on a surface or on the floor;
  - obstacles: a locked opening's `DressingFront` is `home.marker.lock`, a sphere over the opening (see Opening dressing). A locked secret opening gets no dressing, so it shows no sphere.

  The assets carry the tags `g.poi.start`, `g.poi.exit`, `g.poi.goal`, `g.poi.solution` and `g.marker.lock` (`pages/home-assets.md`), so real assets replace them later through data alone. The editor app draws them as spheres inscribed in their boxes (the box's smallest extent as diameter). It learns that from the catalog, not from the keys, which it doesn't know since 04's T8 *(decided 2026-12-26)*: the markers' materials have the param `shape` = `sphere` besides their `color`.

  Every POI must be reachable: `PathKeeper` reserves a path from the room's entrance to it.
- **Volume:** a node's slots add up to about its target volume (decision 6). Circulation (halls, corridors, landings) counts toward the node it belongs to.

### Invariants

These are checked by `BuilderInvariants` in 05's tests, and by 06's validator later:
1. Every node of an area is in at least one child. A finalized leaf holds at most one node. A leaf without a node is `Reserved`.
2. A node's cells are connected without passing through another node.
3. A crossing between two nodes exists only for an edge of the graph, and every edge has at least one passage. A chokepoint edge has exactly one.
4. Every pinned passage lands in a slot that holds its node.
5. Direction, secrecy and conditions are copied from the edge to its passage and openings.
6. Every POI has its entity, anchored in an area holding the POI's node.

## Features

![Stair shapes on the 1 m grid: a straight flight crossing the slab, stacked U-turn flights in a shaft, and a spiral](img/stairwell.svg)

- **Shapes and their rules** (`LilFeature.Shape`, rise and run, the box per shape, the checks) moved to `UNDERTAKING_03a.md` (Stair shapes, phase R1) on 2026-12-14. What follows is how the builders use each shape. The sizes are for 3 m storeys; a 4 m storey (a mansion's ground storey) needs larger boxes: `Straight` W × 7 × 5, `UTurn` 2W × 5 × 4, and a taller `Spiral`.
- **`Straight`:**
  - box W × 5 × 4 (W = 1 or 2);
  - it crosses the upper slab's plane, so the box itself is the stairwell hole (01, Features);
  - for open stairs in a house's hall, and the grand staircase of a mansion's grand hall (3 or more wide);
  - the arrival cell is beyond the box's far end, on the upper floor.
- **`UTurn`:**
  - box 2W × 4 × 3 per storey: two flights side by side, with the half landing at the far end;
  - boxes of consecutive storeys stack in a shaft;
  - the faces between stacked boxes are empty, so the well stays open and gives headroom;
  - the floor landings lie outside the boxes, at the near end;
  - the stairwell of a block, the service stairs of a mansion.
- **`Spiral`:** box 2 × 2 × 3 per storey, stacked like `UTurn`; compact stairs in a small house, or a tower.
- **Ladders:** a 1 × 1 column with a `Hatch` on its top face (the attic ladder) or into a shaft.
- **The stairwell core** (`core.stairs`):
  - A child area of the building spanning its storeys.
  - Expanded in one step into one landing leaf per storey (`room.landing`, zone `stairwell`):
    - each flight is a feature in the lower landing's cells, linked to the passage between the two landings;
    - railings go on the faces along flights and around holes;
    - the core's doors to each storey were cut by the building (W2).
  - A block's core is 2 × 6 (U-turn) by default.
- **The grand hall** (`core.hall`, mansions only):
  - A child area of the mansion spanning its ground and first storeys.
  - Expanded in one step into two leaves:
    - the hall (`room.hall`, zone `grand_hall`): its floor on the ground storey, open up to the first storey's ceiling except under the gallery;
    - the gallery (`room.corridor`, tag `m.gallery`, zone `grand_hall`): a walkway on the first storey along one or more of the hall's walls.
  - It writes the gallery's slab and the railing along its open edge (W1).
  - It builds the grand staircase (W2): a `Straight` flight in the hall's cells, arriving on the gallery, linked to the passage between the two leaves.
  - The doors to rooms on both storeys were cut by the mansion (W2).
  - The hall and the gallery act as the two landings of a core, so the walk rule of Across storeys applies to them.
- **Elevator shaft** (`core.elevator`):
  - 2 × 2 cells over every storey.
  - No cabin in 05 *(decided 2026-12-13, open question 3)*. Two forms:
    - **Sealed** (the default): a `Reserved` leaf, with closed elevator doors as wall props on each landing.
    - **Empty**, only as a vertical link (see Across storeys): a playable leaf.
      - On the two storeys it links, the landing doors stand forced open: a `Hole` opening dressed as a jammed door. On the other storeys they stay closed props.
      - A maintenance ladder makes it a `Climb` passage. Without one it is a `Drop`, for a one-way edge.
  - Working elevators come later. They need a feature kind (`Lift`), a passage kind, a cabin entity and game behaviour.
- **Feature realization** is built (04, feedback F5). The asset is the default of the path at the feature's base cell, by shape, then kind.
  - **`LilFeature.Asset`** *(decided 2026-12-26, built in H7)*: a builder may name the asset, as for openings (an interned key, 0 = the default). One default per shape isn't enough for home: a house has straight stairs of two widths and a mansion a grand staircase, and a ladder under a hatch differs from one in a shaft. Zones can't tell them apart, since an elevator shaft has none and a hall may hold any stairs.
    - The realizer uses the named asset; one that doesn't fit gives `debug.missing`, as now.
    - The catalog stage checks that a named asset exists, is a `Feature` and fits the kind, the shape and the size.
  - **Sizes:** a flight between walls is drawn narrower than its box, and the rise follows the floors' thickness. So home's stairs stretch along X and Z, and ladders along Z; otherwise they wouldn't fit their space.

## Stacking

Stacking needs no catalog, so its design moved to `UNDERTAKING_03a.md`. It is built:
- the data (`LilEntity.Support`, `LilEntityType.Surfaces`);
- the editor and validator rules;
- the removal cascade;
- realization;
- a placeholder demo.

05's builders use it for tabletop items, POIs on tables, books on shelves, a TV on its stand, and a lamp on a nightstand. The catalog side (`ThmAsset.Surfaces`) is built too (04, feedback F6).

## Opening dressing

Things that belong to an opening without being the opening asset: curtains, blinds, roller shutters, number plates, tape. D10 forbids entities claiming faces cut by an opening, so they are part of the opening instead.

The data, the asset kind, realization and checks are built (04). What is left for 05 is home's dressings, picking them, and their depth.

- **Data:** `LilOpening.DressingFront` and `DressingBack`, interned asset keys (0 = none). Front is the side the opening's `Front` names: the outside of a window, the corridor side of a flat door.
- **Asset kind `Dressing`** (built in 04, feedback F7):
  - `Fits` names the opening kinds it dresses;
  - the realizer fits it to the opening's clear area: stretched (curtains, blinds, shutters, tape), or placed at its `Anchor` in the clear area for a fixed-size item (a number plate at the top centre);
  - variants give colours and wear, such as torn curtains;
  - `Parts` serve joined openings, as for windows.
- **Who picks:** the builder that cuts the opening, at cut time (decision 9 says who). It selects in the context of the area on that side: curtains in bedrooms, blinds in kitchens, none in bathrooms, torn ones when degenerated.
  - **Drawn by the opening** *(2026-12-26)*: the dressing's variant is drawn with the opening's dominant area, on both sides, since a dressing belongs to its opening. So the choice of the asset follows the room, but its colour or wear may follow the neighbour. That matters only where both sides are rooms, and windows, which have most dressings, have one.
- **Depth** *(decided 2026-12-26, built in H3)*. Placement rules know how far a frame stands out, but not how deep a dressing is, so furniture could stand inside heavy drapes. A body keeps 0.1 m from the frame, so today dressings are safe only up to about 0.12 m. So `LilOpening` stores the depth of the dressing on each side (0 without one), set by the builder from the asset's box. `EntityPlacementRules.CheckDrawnOpenings` measures from it or from the frame, whichever stands out more, and `MapCatalogChecks` compares it with the catalog.
- **Look only:** dressing never changes what passes. Movement and sight still come from the boundary and the opening.
- **No dressing on secret openings:** the disguise is the opening asset.
- **Lock marker** *(for now, open question 5 deferred)*: the cutter gives a locked opening the dressing tagged `g.marker.lock` (`home.marker.lock`, a debug sphere over the opening) on its front, in place of any other front dressing. Secret openings stay bare.
- **Joined openings:** every part gets the same dressing.
- **Sealed space:** its windows are normal windows with closed dressing, tagged `g.sealed`: a lowered roller shutter on the front, or drawn curtains on the back (decision 9).
- **Door numbers:** a number plate is dressing. The digits aren't data yet; that waits for a later label field.
- **Why fields:**
  - D10 needs no exemption;
  - the opening's clearance keeps furniture out of the curtain's space where it has one, and the stored depth does everywhere;
  - the dressing goes with its opening when the opening is removed;
  - choice comes through selection, like any other asset;
  - it is small: two keys and two depths, one asset kind, one realizer rule.
- **Rejected:**
  - entities bound to their opening: they would need two D10 exemptions, one for the faces the opening cuts and one for the opening's own clearance;
  - dressed opening assets: 04's variants change materials only, so every window and dressing pair would be an asset of its own.

## The home theme

The catalog data for home (`home.json`), sketched here and written in H3. Lists of assets and materials: `pages/home-assets.md`.

- **Theme:** `home`, `Enclosure` `Enclosed`, `StructuralRank` 10, `Weight` 1, `Builder` `home.block` (each subtheme also names its own, F3).
- **Subthemes:**

  | Subtheme | Rank | Weight | Builder (F3) | Group size (F2) | Context |
  |---|---|---|---|---|---|
  | `block` | 0 | 3 | `home.block` | any | `c.cheap` 2, `c.luxury` 0.3 |
  | `house` | 1 | 2 | `home.house` | up to 12 nodes | neutral |
  | `mansion` | 2 | 1 | `home.mansion` | 6 nodes or more | `c.luxury` 4, `c.cheap` 0.1 |

- **Knobs:**
  - `era`: `modern` (default), `soviet` (prefab flats: brown wallpaper, wall units, lino, terrazzo stairs), `old` (pre-war: panelling, ornaments, iron beds);
  - `wealth`: `poor`, `middle` (default), `rich`. Its `Prefer` multiplies on top of the subtheme's, so a poor mansion is faded grandeur.
- **Zones** (graph hints per 04's `ThmZoneGraph`; `RelSize` relative to the graph's smallest, feedback F4):

  | Zone | Enclosure | Rank | RelSize | Hub | Dead end | POIs | Secret |
  |---|---|---|---|---|---|---|---|
  | `hall` | Enclosed | 0 | 1–2 | 0.8 | 0.1 | Start, Exit | no |
  | `corridor` | Enclosed | 0 | 1 | 0.9 | 0 | – | no |
  | `living` | Enclosed | 1 | 2–4 | 0.6 | 0.3 | all | no |
  | `kitchen` | Enclosed | 1 | 1–2 | 0.3 | 0.6 | Goal, Solution | no |
  | `dining` | Enclosed | 1 | 1–3 | 0.5 | 0.4 | Goal, Solution | no |
  | `bedroom` | Enclosed | 1 | 1–2 | 0.1 | 0.9 | Start, Goal, Solution | no |
  | `study` | Enclosed | 1 | 1–2 | 0.1 | 0.9 | Goal, Solution | yes |
  | `bathroom` | Enclosed | 2 | 1 | 0 | 1 | Solution | no |
  | `toilet` | Enclosed | 2 | 1 | 0 | 1 | Solution | no |
  | `storage` | Enclosed | 1 | 1 | 0 | 1 | Goal, Solution | yes |
  | `utility` | Enclosed | 1 | 1 | 0.1 | 0.9 | Solution | no |
  | `boiler` | Enclosed | 1 | 1 | 0 | 1 | Solution | yes |
  | `cellar` | Enclosed | 1 | 1–2 | 0.1 | 0.9 | Goal, Solution | yes |
  | `garage` | Enclosed | 1 | 2–3 | 0.4 | 0.5 | Exit, Solution | no |
  | `attic` | Enclosed | 1 | 2–4 | 0.2 | 0.8 | Goal | yes |
  | `balcony` | Attached | 1 | 1 | 0 | 1 | Goal | no |
  | `stairwell` | Enclosed | 0 | 1–2 | 1 | 0 | Start, Exit | no |
  | `lobby` | Enclosed | 0 | 1–2 | 0.9 | 0.1 | Start, Exit | no |
  | `hallway` (public corridor) | Enclosed | 0 | 1–4 | 1 | 0 | – | no |
  | `laundry` (common) | Enclosed | 1 | 1–2 | 0.1 | 0.9 | Goal, Solution | no |
  | `salon` | Enclosed | 1 | 3–4 | 0.7 | 0.2 | all | no |
  | `library` | Enclosed | 1 | 2–3 | 0.3 | 0.6 | Goal, Solution | yes |
  | `grand_hall` | Enclosed | 1 | 3–4 | 1 | 0 | Start, Exit | no |
  | `servants` | Enclosed | 0 | 1 | 0.1 | 0.9 | Solution | yes |
  | `wine_cellar` | Enclosed | 1 | 1–2 | 0 | 1 | Goal, Solution | yes |
  | `conservatory` | Enclosed | 1 | 2–3 | 0.3 | 0.7 | Goal | no |

  The subthemes' `Zones` lists keep mansion zones out of blocks, and public zones (`hallway`, `lobby`, `laundry`) out of houses.
- **Defaults:**
  - **Boundary types by role:**
    - `InteriorWall` → `wall.partition` (0.12);
    - `ExteriorWall` → `wall.exterior` (0.3);
    - `FloorSlab` → `slab.floor` (0.25);
    - `RoofSlab` → `slab.roof` (0.3);
    - `Railing` → `railing.metal`.

    Builders pick `wall.party` (0.2) between units, and `wall.mesh` for cellar cages.
  - **Finishes by role:**
    - home: white paint, laminate floor, rendered facade, roofing felt, raw concrete undersides;
    - zones override them: tiles in bathrooms and toilets, oil-painted dado walls and terrazzo floors in a block's stairwell, concrete in cellars and garages;
    - `era = soviet` brings brown wallpaper and lino; `old` brings damask and herringbone parquet; a mansion brings oak parquet and silk wallpaper.
  - **Openings by kind and role:** interior door, entrance door, 1 × 2 window, attic hatch; secret openings: bookcase door, panel door. The builder names every other door (Framework, Cutting openings).
  - **Structure pieces** *(2026-12-26, needed since 04 realizes from the catalog; keys in `pages/home-assets.md`)*. Whatever has no entry is drawn as `debug.missing`:
    - `Panels` for walls, slabs and railings: a two-sided panel, a half panel for faces whose sides look different, and a fill panel around openings. `wall.mesh`, `wall.glass` and `railing.metal` are see-through, so they need a two-sided panel of their own;
    - `Mass`, the bare surface of solid cells, and `Filler`, the notches where walls and slabs meet;
    - `Seams`: floor, wall, ceiling, and the threshold under every door without a lower frame;
    - `Features` by shape and kind: the narrow straight stairs, the U-turn for 3 m storeys, the spiral, the attic ladder. Builders name the others.
- **Includes** (sketch):
  - one broad `{ "tags": ["o.home"], "exclude": ["t.fixture"] }`;
  - zone includes for fixtures: kitchen units only in kitchens, sanitary ware only in bathrooms and toilets, boilers in boiler rooms and utility rooms;
  - degenerated intrusions with ranges, as in 04's example.

## Config

- **`CnfMap.Start`** (`CnfMapStart`):
  - `Builder`: a registered builder to start with; null means `level`;
  - `Size`: the start area in cells; null means the builder's `Demand`;
  - `Subtheme`: null means picked as for a group;
  - `Tags`: the function and modifiers of a room or unit start, e.g. `["f.bathroom"]` or `["m.studio"]`; area tags only (`f.`, `m.`, `s.`).

  `Validate` rejects an unknown builder. It replaces `CnfMapDebug.ForcedBuilder`, which also forces the `test` builder today.
- **`CnfMap.Scale`** (`CnfMapScale`):
  - `RoomArea` (m², default 12);
  - `MaxStoreys` (above ground, default 8);
  - `MaxFootprint` (cells, default 48 × 24);
  - `MaxSealedShare` (default 0.5).

  The map resolver leaves the defaults, and generated configs start at `level`.
- **Builder tuning** is not config: it lives in code, as tuning records (see Framework, Tuning). Of the builders' numbers, config holds only the level's scale and limits (`CnfMap.Scale`).

## Map and data changes

These change the map, world and config formats. That is fine: nothing is released (AGENTS.md). The changes for stacking and stair shapes are `UNDERTAKING_03a.md`'s.

- `LilFeature.Asset` (H7).
- The depth of the dressing on each side of `LilOpening` (H3). The dressings themselves are built (04, F7); 05 only fills them.
- `LilStats.GraphFallbacks`, `PortalFallbacks`.
- `CnfMap.Start`, `CnfMap.Scale`; `CnfMapDebug.ForcedBuilder` removed.
- Internal: `MapBuildContext.Graph` and `Themes`, `AMapBuilder.Demand`, and `FindCatalogProblem` virtual, with the style.

## Feedback for UNDERTAKING_04

Requirements found while designing 05. They were decided for 04 one by one, as questions 9–14 were.

**State 2026-12-26:** 04 built F6, F7, F9, F11 and F12, its side of F2, F3 and F4 (the data), F5 (to be extended in H7), and F8's see-through rule. Left for 05: F1 (H1), the use of F2–F4, and the content of F8 and F10 (H3). F13 needs nothing. F14's lock families wait for open question 5.

- **F1. The graph for every builder.** Decision 7 gives the graph only to 05's root builder; every builder needs it (nodes, POIs, edges). *(Decided 2026-12-20: 04's decision 7 rewritten. The graph is a read-only index sorted by id, never null and possibly empty; it is built in H1.)*
- **F2. Subtheme graph hints.** Decision 9 picks a group's subtheme by the group's size. A subtheme needs data for that: `ThmSubtheme.Graph` with `NodesMin` and `NodesMax`. *(Decided 2026-12-20: `ThmSubthemeGraph` in 04's data model, the rule in its decision 9. Size is the node count; the range filters, then weight draws; when none fits, the nearest range wins and `GraphFallbacks` counts it; an empty graph counts as one node. The picking is built in H10.)*
- **F3. Which builder builds a group.** `ThmSubtheme.Builder` (default `ThmTheme.Builder`) names the registered builder for a group of that path. `Start` rejects an unknown name. Data, so a new subtheme can reuse a builder. *(Decided 2026-12-20: `ThmTheme.Builder` required, `ThmSubtheme.Builder` an optional override, in 04's data model and decision 9. `Start` checks every theme and subtheme in the catalog against the registry; an unknown name in a loaded world fails with `BuildFailed`. No capability flag: a builder that can't hold its group fails as a too-low standalone start does. The check is built in H1, the use in H10.)* *(Changed 2026-12-26: `Start` asks only the root builder, and only `level` checks the names, in H10; see Framework, What the builders need from the catalog. So a flag is needed after all, that a builder can build a group inside a given area: the placeholder can't.)*
- **F4. Relative `RelSize` hints.** `RelSize` values depend on the graph config (`MinSize` 1–4, growth), so `ThmZoneGraph.RelSizeMin` and `RelSizeMax` are read relative to the graph's smallest `RelSize`. *(Decided 2026-12-20: relative to the smallest `RelSize` in the whole graph, not per group and not the config's `MinSize`, since hand-made and loaded graphs have no graph config. The ratio is computed once, as `RelScale` on F1's graph index, and shared with decision 6's volume. The hints are floats, an inclusive range, `RelSizeMin` default 0, `RelSizeMax` null for no limit. How strongly a hint weighs the zone choice stays with the allotment.)*
- **F5. Feature assets.** `Feature` stops being reserved:
  - `Fits` by feature kind, shape and box;
  - `Defaults.Features` by kind and shape;
  - the realizer places stairs and ladders.

  Required in 04 (T5) since 2026-12-14: 03a's R1 realizes the placeholder's stairs before 04, so the catalog realizer must keep realizing them, and T4's `DebugThemeCatalog` carries `debug.feat.stairs.straight` and `debug.feat.ladder` as `Feature` assets; T5 also realizes the ladder's `Hole` opening. *(Details decided 2026-12-20: `Fits` by feature kinds and stair shapes, the box fit derived from the asset's box and `Stretch`; `Defaults.Features` by shape, then kind, used by the realizer without selection; the dressing path of the area at the feature's base cell; `debug.missing` when nothing fits, reported by the catalog check; all three stair shapes and the ladder in the debug catalog. Home's own feature assets come in H7.)* *(Extended 2026-12-26: a builder may name the asset, `LilFeature.Asset`; the default stays for 0. Built in H7; see Features.)*
- **F6. Stacking data.** `ThmAsset.Surfaces` (each with the rest face it holds things on, default `Bottom`, from 03a's S3) and `ThmAsset.RestFaces`, copied by `AddToMap` into `LilEntityType.Surfaces` and `RestFaces` (built in `UNDERTAKING_03a.md`). Carrying is opt-in in the catalog *(decided 2026-12-14)*: an asset that doesn't set its rest faces gets `Bottom` when tagged `t.tabletop` and `None` otherwise, so a wardrobe can't end up on a table. An asset may set its own, such as a book's `Bottom | XMinus` or a crate's faces for crates stacked on crates. The map layer stays permissive (`LilEntityTypeSpec` defaults to `Bottom`): it judges only what fits, and the catalog says what is meant to be carried. Plus a check: surfaces are boxes within the asset's box (a flat one is open above), each for exactly one face, only on assets with `Body` occupancy. Required since stacking moved to 03a (2026-12-14): 03a's placeholder demo puts items on the debug table, so T4's `DebugThemeCatalog` must carry its surface and give the debug items their rest faces (set, or through `t.tabletop`), or they would be `None`. 03a revises D10's "stacking out of scope". *(Details decided 2026-12-20: `RestFaces` is nullable, so unset falls to the `t.tabletop` rule while an explicit `None` stays; `AddToMap` passes the resolved value explicitly; a warning for a surface that can never be offered; variants never change stacking data. Added: `ThmAsset.InnerMin` and `InnerMax`, the clip box 03a's C1 gave entity types, which 04 lacked. In the debug catalog the vase uses `t.tabletop`, the book explicit faces.)*
- **F7. Opening dressing** *(form decided 2026-12-14, open question 9; see Opening dressing)*:
  - a new asset kind `Dressing`: `Fits` by opening kind; stretched to the clear area or placed at its pivot; variants; `Parts` for joined openings;
  - `LilOpening.DressingFront` and `DressingBack` (interned asset keys, 0 = none), with `AddToMap` interning them;
  - the realizer emits dressing pieces with the opening;
  - checks: a dressing key names a `Dressing` asset that fits the opening's kind (catalog stage); no dressing on a secret opening (map stage).

  *(Decided 2026-12-20: 04 builds it, in T1, T2, T4 and T5, since it already changes `LilOpening` and writes the realizer. Stretched axes come from `Stretch` (X, Z); fixed items sit at `Anchor`, fractions of the clear area; the pivot lies on the boundary's surface on its side, the back turned 180°; `Parts` follow the opening's links, `Mirror` serves mirrored openings; the piece's source is the opening. The debug catalog carries `debug.dress.curtain` and `debug.dress.lock`. H6 only picks dressing.)*
- **F8. Boundary types:**
  - `wall.party`;
  - `wall.mesh`: blocks movement, not sight, not mountable;
  - `wall.glass`: conservatory.

  This is content only. *(Decided 2026-12-20: content, in H3's `_assets.json`. One rule changed in 04: a face whose boundary type lacks `BlocksSight` (mesh, glass, railing) is dressed by the dominant path on both sides as one piece, so a cage wall or a glass pane never splits into two looks. How notch fillers behave next to see-through walls is checked with the Pictures tool when cellars are built, H5.)*
- **F9. A top margin for openings.** A 3-row doorway reaches the ceiling slab's plane, so `OpeningSlot` and `FitOpening` need a top margin (half the ceiling slab) as well as the bottom one. 04's 2-row example never reached a slab. *(Decided 2026-12-20, widened to all four edges: perpendicular walls cut into a rect at its sides too. `OpeningSlot.Margins` replaces the bottom margin, computed by a shared `OpeningMargins` helper from 03a's `OpeningTrims` plus a doorway's floor top and threshold; the map check requires trim + frame; wall fill stays inside the margins. 05's cutters use the helper.)*
- **F10. Clear sizes for home's doors and windows,** as listed in `pages/home-assets.md`. They confirm that 3-row doorways fit. *(Decided 2026-12-20: content only, no 04 change. With F9's margins, height fits everywhere, but most 1-cell doors (clear plus frames 0.96–1.0 m) fit only with no perpendicular wall at their sides. Real sizes are kept; `OpeningCutter` places by fit (Framework), and H3 tests home's openings against typical slots.)*
- **F11. Function tags.** Area function tags are asset "where it belongs" tags, so `AreaTagFactor` favours fitting assets. Structural tags (`storey`, `unit`) match no asset and do nothing. No change, only stated. *(Decided 2026-12-20, beyond the proposal (user's decision): one tag vocabulary gave double meanings (`storage` was both what a thing is and where it belongs) and left structural tags silent only by luck. So every tag has an obligatory namespace, one letter and a dot: `t.` type, `c.` character, `f.` function, `m.` modifier, `w.` wear, `g.` game conventions, `o.` origin, `s.` structural (04, Glossary, Tags). Areas carry `f.`, `m.`, `s.`; only `f.` and `m.` weigh selection; theme data never carries `s.`, which a catalog check enforces, so H3 needs no guard test. The map layer enforces area tags already.)*
- **F12. The example.** 04's sketch uses `studio` and `mansion`. It becomes `block`, `house` and `mansion`. *(Decided 2026-12-20: 04's excerpt follows this document's home theme, with `builder` (F3) and `graph` (F2) shown and bathroom rank 2; its heading says 05 and the real `home.json` are authoritative.)*
- **F13. Degeneration overrides.** 05 sets none yet (decision 12); 04's `LilMapArea.Degeneration` stays for later. No change, only stated. *(Decided 2026-12-20: kept in 04, unused by 05. 05 reads degeneration only through selection, where `ResolveDegeneration` gives the map's value; standalone starts take the map's value too.)*
- **F14. Lock families** *(partly deferred 2026-12-14 with open question 5: only the `g.poi.*` convention and the lock dressing's marker tag are needed now)*. The tag conventions `g.poi.*`, `g.solves.<family>` and `g.lock.<family>`, plus a catalog warning when a theme supports a family on only one side (a solution without a matching lock, or the reverse). *(Decided 2026-12-20: the part needed now is in place: `g.poi.*`, and the marker tag, renamed `g.marker.lock` so it doesn't look like the parent of `g.lock.<family>`. Lock families, `g.lock.multi` (`multi` is reserved, so the warning skips it) and the warning come with open question 5; 04 lists them in its Non-goals. Tags stay the mechanism, since door selection is by tag.)*

## Phases

The prerequisites, 04 and 03a's S1–S2, R1 and W1, are done. Stop after each phase. Every phase does its level's graph work. Tests mirror the source folders (without `Internal/`) and use hand-made graphs; there are no full-pipeline regression tests (AGENTS.md).

- **H1. Framework.**
  - **Context and brief:** `MapBuildContext.Graph` (the read-only graph index, empty for maps without a graph) and `MapBuildContext.Themes`, `AreaBrief`, `Demand`.
  - **Structure sub-builders:** `ShellWriter`, `PartitionWriter`, `OpeningCutter`, `PassagePlanner`, built on what exists (Framework). What the placeholder shares with them moves to `Parts/`; its output doesn't change.
  - **Required passages:** the map validator reports a `Required` passage that is still `Planned` in a finished map (a new `EnIssueCode`); during the build, and for optional passages, `Planned` is fine. Until then nothing reads `LilPassage.Required`, so a door that was never built goes unreported.
  - **Layout:** `RectSplitter`, `NodeAllotment`.
  - **Start:** `StandaloneStart`.
  - **Catalog needs:** `FindCatalogProblem` virtual, with the style, and the needs of the builders a builder hands areas to (Framework).
  - **Tuning:** `MapBuilderTuning`, and the pattern of tuning records passed in at registration.
  - **Config:** `CnfMap.Start` and `CnfMap.Scale` (`ForcedBuilder` removed); the registry and folders. Builder names in the catalog are checked by `level`, in H10.
  - **Test hooks:** `GraphFixtures`, `BuilderInvariants`, the standalone runner.
  - Tests:
    - allotment on abstract slot graphs: connected nodes, pinned passages, chokepoints, sealed leftovers, each fallback step, determinism;
    - the opening cutter: clearances on both sides, passage realized, locks, secrecy and direction copied; the asset, `Front` and `Mirrored` for each case of Cutting openings; a joined row; every cut opening passes the catalog stage;
    - catalog needs: a missing entry of a builder that areas are handed to is refused, and an unregistered builder name isn't, for a root other than `level`;
    - the shell writer at a theme border;
    - `Start` validation.
- **H2. Stacking:** moved to `UNDERTAKING_03a.md` (phases S1–S2) on 2026-12-14; nothing is left here. The number is kept, so the later phases keep theirs.
- **H3. Home data:**
  - the files in `Catalog/Home/` (decision 14); AGENTS.md's repository layout gains the folder:
    - `home.json`;
    - `_assets.json`: the catalog id `home`, boundary types, materials and assets, with logical model ids; `Description`s, from which the models are made; and the material params the editor reads (`color`, `pattern`, `patternSize`, and `shape` for the markers);
    - `_degeneration.json`, which the loader requires: `StartDegeneration`, `FullDegeneration`, the decay context (more `w.worn` and `w.broken`), `ComponentMismatch`;
  - the loader, `CatalogFolder`, moves from the seed sweep to `LostInLimbo.LevelGen.Support`, since tests need it as well; the seed sweep loads home with its option `--catalog`;
  - the depth of dressings (Opening dressing), before the first rooms are furnished.
  - Tests:
    - the catalog validates clean;
    - every zone and function tag that a builder uses exists and has includes, and every knob value a tuning record names exists;
    - every default is there: a panel set for each boundary type, mass, filler and seams, so nothing is drawn as `debug.missing` (features follow in H7);
    - the graph markers (`debug.poi.*`, `home.marker.lock`) are included through home's `g.poi.*` and `g.marker.lock` tags;
    - home's openings against a table of typical slots (mid-wall; a corner beside each wall type; both sides trimmed; under floor and roof slabs; mansion's 4 m storey), each in every boundary type it is meant for, since an opening may also be too deep for a thin wall: each fits where `pages/home-assets.md` says it does, so a data change that breaks a common slot fails here, not as fallbacks in the sweep (F10);
    - a body in front of a deep dressing is refused, one beside it isn't, and a depth that differs from the catalog's is reported.
- **H4. Furnishing and first rooms:**
  - `PlacementPlanner`, `PoiPlacer` (the debug spheres), `Lighting`, `Radiators`; rooms keep their paths with `PathKeeper` (03a's W1);
  - the ensembles `BathroomFixtures`, `ShowerSet`, `KitchenRun`, `BedSet`, `SofaSet`;
  - the rooms `room.bathroom`, `room.toilet`, `room.kitchen`, `room.bedroom`, `room.living`, `room.hall`, each standalone.
  - Tests:
    - deterministic output;
    - every POI kind is placed and reachable;
    - paths between doors are kept clear;
    - fixtures fit from the minimum size up;
    - stage 1 leaves a valid map;
    - selection follows subtheme and era.
- **H4a. Editor app** *(added 2026-12-26; sibling repository `lil-level-editor`)*, so that rooms can be looked at as soon as they exist:
  - a copy of home's catalog among the editor's catalogs; choosing one exists already;
  - a form for `CnfMap.Start`: builder, size, subtheme, tags;
  - materials with the param `shape` = `sphere` are drawn as spheres (the graph markers);
  - its README and catalog test follow.
- **H5. The other rooms:** dining, study, storage, utility, cellar, garage, attic, balcony, corridor (incl. public), lobby, landing; the remaining ensembles. Same tests.
- **H6. Flats:** `UnitLayout` (program by volume, constrained growth, partitions on bay boundaries) and `home.flat` (doors, windows, balcony door, allotment, locks, secrets, one-way). Dressing is only picked here; everything else about it is built. Windows side by side in one room are joined where their asset allows.
  - Tests:
    - standalone flats with one, two and four nodes, a locked edge, a secret node and a one-way edge;
    - the invariants;
    - circulation rules (`pages/home-program.md`): no bedroom reached only through another bedroom or a bathroom.
- **H7. Features and cores:**
  - `StairFlight` (sizing boxes with 03a's `StairRules`; `EnFeatureShape` and its checks are 03a's R1), `core.stairs`, `room.landing`, ladders and hatches, `core.elevator`;
  - `LilFeature.Asset`: data, editor, serialization, realizer, catalog check (Features);
  - home's `Feature` assets for its stairs and ladders.
  - Tests:
    - every stair shape and the ladder has a default; a named feature asset is drawn instead of it, and one that doesn't fit is reported;
    - stacked U-turns with an open well;
    - a straight flight crossing a slab;
    - the walk of landing nodes, and a sealed flight where it breaks;
    - a ladder with its hatch.
- **H8. Apartment blocks:**
  - `CorridorSpine`, `home.storey.block` (point and corridor access, basement, ground, typical and top storeys, common rooms, sealed flats), `home.cellars`;
  - `home.block`: footprint, storeys, cores, bays, balconies, entrance, roof slab, `VerticalAllotment`;
  - measured on a big block *(2026-12-26)*: realization time (so far known only for the placeholder's one room), and the size of a saved world, which carries its whole catalog.
  - Tests:
    - standalone storeys and blocks with chain, hub and branching graphs;
    - every edge between storeys is adjacent;
    - balconies stacked, windows on bays, and closed dressing on sealed flats' windows;
    - sealed share within the cap;
    - the invariants.
- **H9. Houses and mansions:**
  - `home.storey.house`, `home.house` (garage, attic, basement, internal stairs);
  - `home.mansion` (service stairs, wings) and `core.hall` (the grand hall over two storeys).
  - Same tests, plus the grand hall: its gallery reached by the grand staircase, and doors on both storeys.
- **H10. Level root and wrap-up:**
  - `level`: group paths (04, decision 9, subthemes by node count, F2), each group built by its path's builder (F3), one group, or a row of buildings with party-wall doors and portal fallbacks;
  - `LilStats` fallback counters;
  - the default root becomes `level`;
  - `level`'s catalog check (Framework, What the builders need from the catalog), in `Start` and, until the map phase is over, in `Restore`:
    - unknown builder names, a style without a drawable theme, and the needs of the groups' builders;
    - the debug catalog *(open since 2026-12-24, decided 2026-12-26)*: its theme names `placeholder`, which builds only a whole level. So `Start` refuses it under `level`, saying that `Start.Builder` must be set. A placeholder that fills a given area was rejected: it would be a second one to keep up, only for this case. Tests, the seed sweep's debug runs and the editor app set `Start.Builder` to `placeholder`;
  - the seed sweep runs home levels at every difficulty, with and without `ManyThemes` (`--catalog`), and reports fallbacks, volume errors, unrealized passages, stand-ins (`debug.missing`) and issues of the catalog stage.
  - Docs: `GENERATOR.md` (builders, graph contract), `MAP.md`, MAP-NOTES D5 (planned and realized in one step), and the undertaking list.

## Done when

- `dotnet build` and `dotnet test` pass.
- A generated config at any difficulty gives a home level, with one group or several, that:
  - passes map validation, including 04's catalog stage;
  - holds 05's graph invariants.
- Each builder starts standalone with a graph its level can hold.
- In the seed sweep no home level has a `debug.missing` piece or an issue of the catalog stage.
- The seed sweep reports how often fallbacks were needed; portals stay rare (a target to set with the first sweep).

## Open questions

1. ~~**Where builder tuning lives.**~~ Decided 2026-12-14: tuning records in code, one internal immutable record per builder family with a `Default` instance, passed into builders at registration (see Framework, Tuning). Level scale and limits stay in config. Records can move to config or theme data later, one at a time.
2. ~~**Catalog file location.**~~ Decided 2026-12-13: a `Catalog/` folder at the repository root with `_assets.json`, `_degeneration.json` and one file per theme; since 2026-12-26 one folder per catalog in it, `Catalog/Home/` (decision 14).
   - Tests and the seed sweep read it (copied to their output).
   - The editor app and the game have their own copies.
3. ~~**Elevators.**~~ Decided 2026-12-13: working elevators come later. In 05 a shaft is either sealed behind closed doors, or empty (no cabin) and used as a vertical link (see Features). A working elevator needs a feature kind (`Lift`), a passage kind, a cabin entity and game behaviour.
4. ~~**Double-height spaces and maisonettes.**~~ Decided 2026-12-13: a mansion's grand hall is two storeys high, a core of the mansion (`core.hall`, see Features). Other double-height spaces and maisonettes (two-storey flats) come later.
5. **The exit in home.** *Deferred 2026-12-14:* for now graph elements (start, exit, goals, solutions, and locks as obstacles) are debug spheres, see Edges, locks, secrets, POIs. Real POI looks and lock families come back with this question. What `poi.exit` should look like:
   - proposed: a door that shouldn't be there, light leaking under it, hung on a wall of a hall, lobby, stairwell or garage;
   - alternatively the building's front door.
6. ~~**Who cuts windows.**~~ Decided 2026-12-14: the builder that creates the area behind a window cuts it, in the same step, into the building's bays; the builder that seals an area cuts windows with closed dressing (a lowered roller shutter, drawn curtains) into its bays (see decision 9 and Opening dressing). The building cutting every window up front was rejected.
7. ~~**Contrast rule tuning.**~~ Decided 2026-12-13: cut. 05 sets no degeneration overrides (decision 12); the pristine room in 04 was only an example of why an area may carry its own degeneration.
8. ~~**Stacking as a field.**~~ Decided 2026-12-14: a field, `LilEntity.Support`, rather than a D12 link; one level of stacking in 05. The design, with the reasons, moved to `UNDERTAKING_03a.md` 2026-12-14; chains of any depth came later, as 03a's phase S3 (2026-12-14). Rejected: a directed link kind, and a geometric relation with no reference.
9. ~~**Opening dressing** (F7).~~ Decided 2026-12-14: `LilOpening.DressingFront` and `DressingBack`, asset keys of a new asset kind `Dressing`, picked by the builder that cuts the opening (see Opening dressing). Sealed space uses closed dressing instead of a closed window asset. Rejected: entities bound to the opening with D10 exemptions, and dressed opening assets.
10. ~~**Sealed space.**~~ Decided 2026-12-13: sealed space is `Reserved` volume, never reachable, with closed-door props where its doors would be. Free void was rejected: it would leave holes in facades seen from balconies.
11. ~~**The lot.**~~ Decided 2026-12-13: no outdoor spaces for now except balconies. There are no lots, yards, gardens or walkable roofs; everything outside the buildings is void.
12. ~~**The kitchenette.**~~ Decided 2026-12-13: the kitchenette (kitchen annex) is a leaf of its own, zone `kitchen` with the tag `kitchenette`. Its passage to the living room is `Open`, a virtual passage: no boundary between the two, and a seam where the kitchen's tiles meet the living room's floor.

## History

- 2026-12-13: first draft. Decided with the user before writing:
  - the full graph contract is in 05;
  - home's subthemes are building types (`block`, `house`, `mansion`);
  - levels with several groups get a simple row layout in 05;
  - stacking is designed in 05.
- 2026-12-13: open question 3 decided: working elevators come later; in 05 a shaft is sealed behind closed doors, or empty as a vertical link.
- 2026-12-13: open question 12 decided: the kitchenette (kitchen annex) is a leaf of its own, joined to the living room by an `Open` passage with a floor seam.
- 2026-12-13: open question 10 decided: sealed space is `Reserved` volume with closed-door props, as proposed.
- 2026-12-13: open question 2 decided: the catalog files live in `Catalog/` at the repository root, as proposed.
- 2026-12-13: open question 4 decided: a mansion's grand hall is two storeys high (`core.hall`); other double-height spaces later.
- 2026-12-13: open question 7 decided: the contrast rule is cut; 05 sets no per-area degeneration overrides (decision 12), and the Degeneration section is removed.
- 2026-12-13: open question 11 decided: nothing outside the buildings except balconies; everything outside is void. Lots, yards, gardens, terraces and walkable roofs removed (`room.yard`, `room.roof`, `Parapet`, zones `garden`, `yard`, `roof`).
- 2026-12-14: open question 1 decided: builder tuning lives in code, as tuning records per builder family; level scale and limits stay in config.
- 2026-12-14: open question 6 decided: windows are cut by the builder that creates the area behind them, into the building's bays; sealed space gets closed windows.
- 2026-12-14: open question 9 decided: opening dressing is two asset keys on the opening (`DressingFront`, `DressingBack`) of a new asset kind `Dressing`, picked by the cutter; sealed space uses closed dressing, and `home.window.closed` is dropped.
- 2026-12-14: open question 8 decided: a carried entity names its support in a field, `LilEntity.Support`; one level of stacking in 05. Stacking refined: surface tests in the support's local frame, surfaces only on `Body` types, supports with lower ids, no face-slot claims in the support's cells, a support index in the editor.
- 2026-12-14: stacking moved to `UNDERTAKING_03a.md`, to be built before 04: the Stacking section became a pointer, H2 moved out (as 03a's S1–S2), and F6 keeps the catalog side only, now required by 04.
- 2026-12-14: F6 follows 03a's surfaces: each is a box, the compartment where things may stand, flat when open above.
- 2026-12-14: F6 adds rest faces (`ThmAsset.RestFaces`), following 03a: how a carried item may rest, so a book may lie or stand.
- 2026-12-14: `Clutter` picks surface items by headroom (`FindSurfaceHeadroom`, 03a's new part B: bodies clear of boundary thickness).
- 2026-12-14: open question 5 deferred. For now graph elements are debug spheres: `debug.poi.start`, `.exit`, `.goal` and `.solution` entities, and the lock dressing `debug.dress.lock` on locked openings (obstacles). Lock families are deferred with it (locked doors are ordinary doors; F14 keeps only `poi.*` and `lock`); the editor app draws the spheres.
- 2026-12-14: F6 follows 03a's new phase S3 (stacks of any depth): each surface names the rest face it holds things on.
- 2026-12-14: F6 makes carrying opt-in in the catalog: an asset without its own rest faces gets `Bottom` when tagged `tabletop`, `None` otherwise; the map layer's default stays `Bottom`.
- 2026-12-14: stair shapes and `PathKeeper` moved to `UNDERTAKING_03a.md` (phases R1 and W1), as standalone parts that need no catalog: Features keeps how builders use each shape, H4 and H7 lose their parts, and the prerequisites add R1 and W1.
- 2026-12-14: F5 is required in 04 (T5), since 03a's R1 now realizes placeholder stairs onto the roof before 04; H7 keeps only home's feature assets.
- 2026-12-14: F5 follows 03a's R1 demo, which adds a ladder with a `Hole` above it: the debug catalog carries `debug.feat.ladder`, and T5 realizes `Hole` openings.
- 2026-12-20: F1 decided: every builder reads the graph through `MapBuildContext.Graph`, a read-only index sorted by id, never null, possibly empty; 04's decision 7 rewritten, the code built in H1.
- 2026-12-20: F2 decided: subthemes carry a node-count range (`ThmSubthemeGraph`); the root builder filters by it, draws by weight, and falls back to the nearest range (counted in `GraphFallbacks`); an empty graph counts as one node.
- 2026-12-20: F3 decided: the theme names a group's builder (required), the subtheme may override it; `Start` checks every name in the catalog; `BuildFailed` for an unknown name in a loaded world; no capability flag.
- 2026-12-20: F4 decided: zone size hints and node volume share one relative size, `RelScale` on the graph index (`RelSize` / the graph's smallest); hints are floats with an inclusive range.
- 2026-12-20: F5's details decided: feature fitting by kind, shape and a box derived from `Stretch`; defaults by shape, then kind; the base cell's path; `debug.missing` when nothing fits.
- 2026-12-20: F6's details decided: nullable `RestFaces`, resolved rest faces passed explicitly, a warning for unreachable surfaces, and the inner box added to `ThmAsset`.
- 2026-12-20: F7 decided: 04 builds opening dressing (data, realization, checks, two debug dressings); H6 only picks it.
- 2026-12-20: F8 decided: the boundary types are content; 04 dresses see-through faces by the dominant path on both sides.
- 2026-12-20: F9 decided, widened: four margins per opening slot from a shared `OpeningMargins` helper (03a's `OpeningTrims` plus the threshold).
- 2026-12-20: F10 decided: content only. Checked against F9's margins: heights fit, but most 1-cell doors don't fit beside a perpendicular wall. Real sizes kept; `OpeningCutter` places by fit (columns with room first, a default only when it fits, slot selection otherwise, a counted fallback); H3 tests openings against typical slots; `pages/home-assets.md` corrected.
- 2026-12-20: F11 decided beyond its proposal: obligatory tag namespaces (`t. c. f. m. w. g. o. s.`), one meaning per tag; decision 8 names function, modifier and structural area tags; tag mentions namespaced (bedroom varieties as `m.` modifiers, `boiler` as a function, graph conventions under `g.`); map area tags enforced in code now.
- 2026-12-20: F12 decided: 04's `home.json` excerpt follows 05's home theme.
- 2026-12-20: F13 decided: `LilMapArea.Degeneration` stays in 04, unused by 05.
- 2026-12-20: F14 decided: lock families wait for open question 5; the lock marker's tag is `g.marker.lock`; `multi` is reserved. All feedback for 04 is decided.
- 2026-12-22: H1 gains the validator check for `Required` passages that were never realized (found in the code review, `BUGS.md` open question 4).
- 2026-12-22: 04's review: boundary roles got enum names (`InteriorWall`, `ExteriorWall`, `FloorSlab`, `RoofSlab`, `Railing`), used in Defaults here and in `pages/home-assets.md`; H1's builder-name check covers `Restore` too, until the map phase is over (04's question 19). 04's question 16, decided the same day, keeps the frame of a stretched opening (`home.arch`) at its width, so home's `Clear` ranges and frames stay as listed.
- 2026-12-22: 04's question 16 changed to fixed sizes (user's decision): opening assets no longer stretch. `home.arch` becomes three arches, `home.arch.1x3`, `.2x3` and `.3x3`, each free to have its own shape. All other home openings already had one size. Dressing (curtains, blinds) still stretches to the clear area.
- 2026-12-24: 04's questions 21–24 decided. Home's openings need `Place`, `Depth` and `Components` before H3 (noted in `pages/home-assets.md`); a wall with relief on both sides needs two half panels.
- 2026-12-24: H10 gains an open point: the debug catalog's theme names `placeholder`, which can't build a group inside `level`. From 04's T7 on, `Start` and `Restore` refuse a catalog without what the root builder needs (04, Config).
- 2026-12-25: the shared catalog files are now `_assets.json` and `_degeneration.json` (user's decision; decision 14, see 04's History).
- 2026-12-26: reviewed against what 04 built. Stale text fixed (prerequisites, stacking, dressing, feedback); the parts that exist are listed under Framework, so that they are reused; structure pieces added to home's defaults; rules added for cutting openings and for zones that are set after walls are written; the skylight removed from the defaults, since there is no asset and no builder for it. Decided with it (user's approval):
  - F3 changed: only the root builder checks the catalog, and only `level` checks builder names and drawable themes. Otherwise H3's `home.json` would block every standalone start until H9.
  - The debug catalog is refused under `level` unless `Start.Builder` is set, which closes H10's open point.
  - F5 extended: `LilFeature.Asset`, so that builders can choose between several stairs or ladders (H7).
  - Decision 14 kept and refined: `Catalog/Home/` in this repository is the source of truth; the editor app has a copy.
  - Phase H4a added: choosing the start and drawing the markers in the editor app. The style form stays out.
  - Graph markers are drawn as spheres by a material param, not by key. The lock marker is `home.marker.lock`, since `debug.dress.lock` became a padlock in the debug catalog.
  - The depth of dressings is stored on the opening and respected by placement (H3).
